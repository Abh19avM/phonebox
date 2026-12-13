package net.oxog.phonebox.deskpanel

import android.net.Uri

/**
 * Pairing without a camera (#988): the pairing link copied on the computer (Settings › Wi-Fi & Tailscale › Pair a
 * phone over Wi-Fi › Copy the pairing link) and pasted in the app. The text goes through the very same parser as the QR
 * code ([AgentLink.PairLink.parse]), so every check on the QR path applies here too; this only adds that the clipboard
 * must hold the link and nothing else. The result is then shown in the usual confirmation (computer, addresses, check
 * code) before anything is claimed. The link carries a one-time code, so nothing here logs or stores it.
 */
object PairingClipboard {
    /** A real link is about 400 characters; this bounds what is parsed when the clipboard holds a large text. */
    const val MAX_LENGTH = 2048

    sealed interface Result {
        /** A complete, valid pairing link: still to be confirmed by the user. */
        class Link(val link: AgentLink.PairLink) : Result
        /** Nothing readable on the clipboard. */
        data object Empty : Result
        /** Text, but not one complete PhoneBox pairing link. */
        data object NotALink : Result
    }

    /**
     * Judges clipboard text. Surrounding whitespace (a trailing newline from a copy) is ignored; text before or after
     * the link, a second link, or whitespace inside the link refuse the whole text.
     */
    fun accept(text: CharSequence?): Result {
        if (text == null) return Result.Empty
        if (text.length > MAX_LENGTH + 64) return Result.NotALink // check before trimming: never copy a huge text
        val trimmed = text.toString().trim()
        if (trimmed.isEmpty()) return Result.Empty
        if (trimmed.length > MAX_LENGTH || trimmed.any { it.isWhitespace() || it.isISOControl() }) return Result.NotALink
        if (!isOneLink(trimmed)) return Result.NotALink
        val link = AgentLink.PairLink.parse(Uri.parse(trimmed)) ?: return Result.NotALink
        return Result.Link(link)
    }

    /**
     * The parser ignores what it does not know and lets a later field win, so two links joined with `&` would show only
     * the second computer. Exactly one `://` and no field name twice, checked on the very component the parser reads
     * (the fragment of the https link, the query of the phonebox link), keeps the text to the one link it looks like.
     */
    private fun isOneLink(text: String): Boolean {
        if (text.indexOf("://") != text.lastIndexOf("://")) return false
        val uri = Uri.parse(text)
        val raw = when (uri.scheme) {
            "https" -> uri.encodedFragment
            "phonebox" -> uri.encodedQuery
            else -> null
        } ?: return false
        val names = raw.split('&').mapNotNull { part -> part.substringBefore('=', "").takeIf { it.isNotEmpty() } }
        return names.size == names.toSet().size
    }
}
