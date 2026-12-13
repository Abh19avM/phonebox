package net.oxog.phonebox.deskpanel

import org.junit.Assert.assertEquals
import org.junit.Assert.assertSame
import org.junit.Assert.assertTrue
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

/** "Paste a pairing link" (#988): the clipboard is accepted only when it holds one complete, valid pairing link. */
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34])
class PairingClipboardTest {
    private val fingerprint = "ab12cd34" + "ef".repeat(28)
    private val code = "A1b2C3d4E5f6G7h8"

    /** What the computer copies (PairingCodes.Link in the agent): the QR code's link. */
    private fun link(
        host: String = "ersinkoc.github.io/phonebox/pair/",
        scheme: String = "https",
        version: String = "1",
        fp: String = fingerprint,
        port: String = "8766",
        hosts: String = "192.168.0.222,100.101.102.103",
        c: String? = code,
        pc: String = "Desk%20PC",
    ) = "$scheme://$host#v=$version&pc=$pc&fp=$fp&port=$port&h=$hosts" + (if (c == null) "" else "&c=$c")

    private fun asLink(text: CharSequence?): AgentLink.PairLink {
        val result = PairingClipboard.accept(text)
        assertTrue("expected a link, got $result", result is PairingClipboard.Result.Link)
        return (result as PairingClipboard.Result.Link).link
    }

    @Test
    fun theCopiedLinkIsAccepted() {
        val l = asLink(link())
        assertEquals("Desk PC", l.pc)
        assertEquals(fingerprint, l.fingerprint)
        assertEquals(8766, l.port)
        assertEquals(listOf("192.168.0.222", "100.101.102.103"), l.hosts)
        assertEquals(code, l.code)
        // the check code of the confirmation is the one the computer shows next to its QR code
        assertEquals("AB12 CD34", l.check)
    }

    @Test
    fun theOpenInPhoneBoxFormIsAcceptedToo() {
        val l = asLink("phonebox://pair?v=1&pc=Desk&fp=$fingerprint&port=8766&h=192.168.0.222&c=$code")
        assertEquals(code, l.code)
    }

    @Test
    fun twoLinksJoinedWithAnAmpersandAreRefused() {
        val joined = link() + "&" + link(hosts = "10.0.0.9").substringAfter("://")
        assertTrue(PairingClipboard.accept(joined) is PairingClipboard.Result.NotALink)
        assertTrue(PairingClipboard.accept(link() + "&v=1&c=other") is PairingClipboard.Result.NotALink)
        // a repeated field in the query of the phonebox form, with a fragment that would hide it from a naive check
        val phonebox = "phonebox://pair?v=1&pc=Desk&fp=$fingerprint&port=8766&h=192.168.0.222&c=$code"
        assertTrue(PairingClipboard.accept("$phonebox&c=other#x=1") is PairingClipboard.Result.NotALink)
    }

    @Test
    fun whitespaceAroundTheLinkIsIgnored() {
        asLink("  \n" + link() + "\r\n ")
    }

    @Test
    fun nothingOnTheClipboardIsEmpty() {
        assertSame(PairingClipboard.Result.Empty, PairingClipboard.accept(null))
        assertSame(PairingClipboard.Result.Empty, PairingClipboard.accept(""))
        assertSame(PairingClipboard.Result.Empty, PairingClipboard.accept(" \n\t "))
    }

    @Test
    fun otherTextIsNotALink() {
        for (text in listOf(
            "hello", "https://example.com/", "192.168.0.222", "A1b2C3d4E5f6G7h8", // a typed code cannot carry the fingerprint
            "phonebox://pair", "https://ersinkoc.github.io/phonebox/pair/",
        )) assertSame(text, PairingClipboard.Result.NotALink, PairingClipboard.accept(text))
    }

    @Test
    fun textAroundTheLinkOrTwoLinksAreRefused() {
        assertSame(PairingClipboard.Result.NotALink, PairingClipboard.accept("Pair here: " + link()))
        assertSame(PairingClipboard.Result.NotALink, PairingClipboard.accept(link() + " thanks"))
        assertSame(PairingClipboard.Result.NotALink, PairingClipboard.accept(link() + "\n" + link()))
        assertSame(PairingClipboard.Result.NotALink, PairingClipboard.accept(link().replace("&port", " &port")))
    }

    @Test
    fun anIncompleteOrChangedLinkIsRefused() {
        val refused = listOf(
            link(c = null), // the one-time code is missing: a cut-off copy
            link(c = "short"),
            link(fp = fingerprint.take(40)), // the fingerprint is cut
            link(fp = "z".repeat(64)),
            link(port = "0"), link(port = "70000"), link(port = "x"),
            link(hosts = ""), link(hosts = "8.8.8.8"), link(hosts = "evil.example.com"), // only private and Tailscale addresses
            link(version = "2"),
            link(scheme = "http"), // not the QR code's https link
            link(host = "evil.example.com/phonebox/pair/"), // a look-alike page
            link(host = "ersinkoc.github.io/other/"),
            link(scheme = "https").substringBefore('#'), // without its data
            link().replace('#', '?'), // the data is in the fragment only
        )
        for (text in refused) assertSame(text, PairingClipboard.Result.NotALink, PairingClipboard.accept(text))
    }

    @Test
    fun aHugeClipboardIsRefusedWithoutBeingParsed() {
        assertSame(PairingClipboard.Result.NotALink, PairingClipboard.accept("x".repeat(1_000_000)))
        assertSame(PairingClipboard.Result.NotALink, PairingClipboard.accept(link(pc = "A".repeat(PairingClipboard.MAX_LENGTH))))
    }

    @Test
    fun controlCharactersAreRefused() {
        assertSame(PairingClipboard.Result.NotALink, PairingClipboard.accept(link().replace("&port", "\u0000&port")))
    }
}
