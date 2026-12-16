package net.oxog.phonebox.deskpanel

/**
 * The rules behind showing the phone's own music in the panel's Now playing widget, kept free of Android types so they run
 * on a plain JVM (tools/test-bridge-checks.py). [PhoneMediaMonitor] feeds them from Android's media sessions.
 */

/** The facts about one active media session that decide which one the widget shows. */
data class SessionFacts(
    val pkg: String, val playing: Boolean, val paused: Boolean, val hasTitle: Boolean,
    val stopped: Boolean = false,
)

/** What the Now playing widget shows for the phone's song. The panel counts the position on by itself between updates. */
data class PhoneTrack(
    val pkg: String, val app: String, val title: String, val artist: String, val album: String,
    val playing: Boolean, val posMs: Long, val durMs: Long, val canSeek: Boolean, val rate: Double,
    val artId: Int, val idle: Boolean = false,
)

/** One media player installed on the phone that the user can pick in the Now playing widget. */
data class PhonePlayer(
    val pkg: String, val name: String, val playing: Boolean, val paused: Boolean, val selected: Boolean,
    val pinned: Boolean = false,
)

/** One track of the play queue a media app publishes on its session (android.media.session.MediaSession.QueueItem). */
data class QueueEntry(val id: Long, val title: String, val artist: String)

object PhoneMediaModel {
    // android.media.session.PlaybackState values, copied so this file needs no Android classes
    const val STATE_STOPPED = 1
    const val STATE_PAUSED = 2
    const val STATE_PLAYING = 3
    const val STATE_BUFFERING = 6
    const val STATE_CONNECTING = 8

    /** Ids of the phone's cover pictures start here, so they never equal the ids the computer's agent hands out. */
    const val ART_ID_BASE = 1_000_000

    /** Longest title, artist or album kept: a stream's "title" can be a whole paragraph. */
    private const val MAX_TEXT = 300

    fun isPlaying(state: Int) = state == STATE_PLAYING
    fun isPaused(state: Int) = state == STATE_PAUSED || state == STATE_BUFFERING
    fun isStopped(state: Int) = state == STATE_STOPPED
    fun isConnecting(state: Int) = state == STATE_CONNECTING
    fun isPendingPlayback(state: Int) = state == STATE_PLAYING || state == STATE_BUFFERING || state == STATE_CONNECTING

    /**
     * The index of the session to show, or -1. When [pinnedPkg] is set (the user chose a player), only that player's
     * session is considered so playback never jumps automatically to another app when the chosen player pauses or ends.
     * Otherwise Android lists sessions with the most recently active first: the first playing one wins, else the first
     * paused one with a title. PhoneBox's own session and sessions without a title are never shown.
     */
    fun pick(own: String, sessions: List<SessionFacts>, pinnedPkg: String = ""): Int {
        if (pinnedPkg.isNotEmpty()) {
            val matching = sessions.indices.filter { sessions[it].pkg == pinnedPkg && sessions[it].pkg != own && sessions[it].hasTitle }
            return matching.firstOrNull { sessions[it].playing }
                ?: matching.firstOrNull { sessions[it].paused }
                ?: matching.firstOrNull { sessions[it].stopped }
                ?: -1
        }
        val usable = sessions.indices.filter { sessions[it].pkg != own && sessions[it].hasTitle }
        return usable.firstOrNull { sessions[it].playing } ?: usable.firstOrNull { sessions[it].paused } ?: -1
    }

    /** Standby entry kept for a user-pinned player whose Android MediaSession has expired or stopped without metadata. */
    fun standbyTrack(pkg: String, app: String): PhoneTrack =
        PhoneTrack(pkg, app, "", "", "", playing = false, posMs = 0, durMs = 0, canSeek = false, rate = 1.0, artId = 0, idle = true)

    private val VIDEO_LAST_PACKAGES = setOf(
        "com.google.android.youtube",
        "com.netflix.mediaclient",
        "com.amazon.avod.thirdpartyclient",
        "com.disney.disneyplus",
        "tv.twitch.android.app",
    )

    private const val MAX_PLAYER_ORDER = 50

    /** Parses and sanitizes a comma-separated list of package names saved from the panel's player bar reorder gesture. */
    fun parsePlayerOrder(csv: String?, ownPkg: String, validPkg: (String) -> Boolean): List<String> =
        csv.orEmpty()
            .split(',')
            .map { it.trim() }
            .filter { it.isNotEmpty() && it != ownPkg && validPkg(it) }
            .distinct()
            .take(MAX_PLAYER_ORDER)

    /**
     * Orders discovered phone media players: explicitly prioritized packages come first in their given order, followed
     * by music/audio players alphabetically by label, with general video apps (such as YouTube) grouped after music apps.
     */
    fun sortPackages(packages: Collection<String>, labels: Map<String, String>, preferredOrder: List<String> = emptyList()): List<String> {
        val rank = HashMap<String, Int>(preferredOrder.size)
        preferredOrder.forEachIndexed { i, pkg -> if (pkg !in rank) rank[pkg] = i }
        return packages.distinct().sortedWith { a, b ->
            val ra = rank[a] ?: Int.MAX_VALUE
            val rb = rank[b] ?: Int.MAX_VALUE
            if (ra != rb) return@sortedWith ra.compareTo(rb)
            val va = if (a in VIDEO_LAST_PACKAGES) 1 else 0
            val vb = if (b in VIDEO_LAST_PACKAGES) 1 else 0
            if (va != vb) return@sortedWith va.compareTo(vb)
            (labels[a] ?: a).compareTo(labels[b] ?: b, ignoreCase = true)
        }
    }

    /**
     * Aggregates playback state per package across all active sessions, so a secondary paused or stopped session
     * from the same app never hides an actively playing session.
     */
    fun aggregatePlayerStates(sessions: List<Pair<String, Int>>): Map<String, Pair<Boolean, Boolean>> {
        val playingPkgs = HashSet<String>()
        val pausedPkgs = HashSet<String>()
        for ((pkg, state) in sessions) {
            if (isPlaying(state)) playingPkgs.add(pkg)
            else if (isPaused(state)) pausedPkgs.add(pkg)
        }
        val allPkgs = LinkedHashSet<String>(playingPkgs.size + pausedPkgs.size)
        allPkgs.addAll(playingPkgs)
        allPkgs.addAll(pausedPkgs)
        return allPkgs.associateWith { pkg ->
            val playing = pkg in playingPkgs
            playing to (!playing && pkg in pausedPkgs)
        }
    }

    /**
     * Toggles the pinned phone player when an icon is tapped: tapping another player pins it; tapping the
     * already-pinned player clears the pin and returns to Auto mode.
     */
    fun nextPinnedPlayer(currentPinned: String, tappedPkg: String): String =
        if (tappedPkg.isEmpty() || currentPinned == tappedPkg) "" else tappedPkg

    /**
     * Whether the 2 s fallback app launch should run after trying to start playback in the background.
     * Only allowed when no session existed for the player or the user explicitly picked a player from the bar,
     * and never while playback is already playing, buffering, or connecting.
     */
    fun shouldFallbackLaunch(hasExistingSession: Boolean, explicitPick: Boolean, playbackState: Int): Boolean =
        (!hasExistingSession || explicitPick) && !isPendingPlayback(playbackState)

    /**
     * Whether an active auto-return watch should send a one-shot play command after launching the player as a fallback.
     */
    fun shouldPokePlayAfterLaunch(mode: String, hasSession: Boolean, playbackState: Int, alreadySent: Boolean): Boolean =
        mode == "on_playing" && hasSession && !isPendingPlayback(playbackState) && !alreadySent

    /**
     * Decides when an automatic return to the PhoneBox panel should trigger after launching a player:
     * - "on_playing": fallback launch after tapping play; returns as soon as the player enters PLAYING.
     * - "on_new_track": launched by tapping album art to pick a playlist; returns once a different track starts PLAYING.
     */
    fun shouldReturnToPanel(mode: String, baselineKey: String, playing: Boolean, trackKey: String): Boolean = when (mode) {
        "on_playing" -> playing
        "on_new_track" -> playing && trackKey.isNotEmpty() && trackKey != baselineKey
        else -> false
    }

    /**
     * Where the song is right now. A playback state is a position and the moment it was written (on the elapsed-realtime
     * clock); while playing, the time since then, at the playback speed, is added. Unknown positions (Android's -1) give 0.
     */
    fun position(positionMs: Long, updatedAtMs: Long, nowMs: Long, speed: Float, playing: Boolean, durMs: Long): Long {
        if (positionMs < 0) return 0
        val rate = rate(speed)
        val since = if (playing && updatedAtMs > 0 && nowMs > updatedAtMs) (nowMs - updatedAtMs) * rate else 0.0
        val pos = positionMs + since.toLong()
        return if (durMs > 0) minOf(durMs, maxOf(0L, pos)) else maxOf(0L, pos)
    }

    /** The track as it is [nowMs] - [atMs] after it was read: a playing song has moved on at its speed (never past its length). */
    fun advance(t: PhoneTrack?, atMs: Long, nowMs: Long): PhoneTrack? {
        if (t == null || !t.playing || nowMs <= atMs) return t
        val pos = t.posMs + ((nowMs - atMs) * rate(t.rate.toFloat())).toLong()
        return t.copy(posMs = if (t.durMs > 0) minOf(t.durMs, pos) else pos)
    }

    /** A session's playback speed as the song moves on at it: a speed of 0, below 0 or not a number counts as normal speed. */
    fun rate(speed: Float): Double = if (speed > 0f && speed.isFinite()) speed.toDouble() else 1.0

    /** Where a seek goes: not before the start, and not past the end when the length is known. */
    fun seekTarget(ms: Long, durMs: Long): Long = if (durMs > 0) ms.coerceIn(0L, durMs) else maxOf(0L, ms)

    /** A length of 0 or less means unknown (a live stream); the panel then shows no seek bar. */
    fun duration(durMs: Long): Long = if (durMs > 0) durMs else 0

    fun cut(text: String?): String {
        val t = text?.trim().orEmpty()
        return if (t.length <= MAX_TEXT) t else t.substring(0, MAX_TEXT)
    }

    /** The song as the panel's media object (the same fields the agent sends), or "null" for nothing playing. */
    fun json(t: PhoneTrack?): String {
        if (t == null) return "null"
        return StringBuilder(288).append("{\"phone\":true,\"pkg\":").append(quote(t.pkg))
            .append(",\"app\":").append(quote(t.app))
            .append(",\"title\":").append(quote(t.title))
            .append(",\"artist\":").append(quote(t.artist))
            .append(",\"album\":").append(quote(t.album))
            .append(",\"playing\":").append(t.playing)
            .append(",\"posMs\":").append(t.posMs)
            .append(",\"durMs\":").append(t.durMs)
            .append(",\"artId\":").append(t.artId)
            .append(",\"canSeek\":").append(t.canSeek)
            .append(",\"playbackRate\":").append(rate(t.rate))
            .append(",\"ageMs\":0")
            .append(if (t.idle) ",\"idle\":true" else "")
            .append('}').toString()
    }

    /** Discovered phone media players serialized as a JSON array for the Now playing player switcher. */
    fun playersJson(players: List<PhonePlayer>): String {
        val sb = StringBuilder(players.size * 96 + 2).append('[')
        for (i in players.indices) {
            if (i > 0) sb.append(',')
            val p = players[i]
            sb.append("{\"pkg\":").append(quote(p.pkg))
                .append(",\"name\":").append(quote(p.name))
                .append(",\"playing\":").append(p.playing)
                .append(",\"paused\":").append(p.paused)
                .append(",\"selected\":").append(p.selected)
                .append(",\"pinned\":").append(p.pinned)
                .append('}')
        }
        return sb.append(']').toString()
    }

    /**
     * Whether a new reading is worth telling the panel. Android repeats playback states (some apps write one every second);
     * the panel counts the position on by itself, so a reading that only says what it already counts is dropped. Anything else
     * (another song, play or pause, a new length, a seek of more than 1.5 s) goes through.
     */
    fun worthSending(prev: PhoneTrack?, prevAtMs: Long, next: PhoneTrack?, nowMs: Long): Boolean {
        if (prev == null || next == null) return prev != next
        if (prev.copy(posMs = 0) != next.copy(posMs = 0)) return true
        val counted = prev.posMs + if (prev.playing) ((nowMs - prevAtMs).coerceAtLeast(0) * prev.rate).toLong() else 0L
        return kotlin.math.abs(counted - next.posMs) > 1500
    }

    private fun rate(r: Double) = if (r > 0 && r.isFinite()) r.toString() else "1.0"

    /** A JSON string literal: quotes, backslashes and control characters escaped, so any title is safe to hand to the page. */
    fun quote(s: String): String {
        val sb = StringBuilder(s.length + 2).append('"')
        for (c in s) when {
            c == '"' -> sb.append("\\\"")
            c == '\\' -> sb.append("\\\\")
            c == '\n' -> sb.append("\\n")
            c == '\r' -> sb.append("\\r")
            c == '\t' -> sb.append("\\t")
            c < ' ' || c == '\u2028' || c == '\u2029' -> sb.append("\\u").append(String.format("%04x", c.code))
            else -> sb.append(c)
        }
        return sb.append('"').toString()
    }

    /** The phone's media volume as the widget's 0-100 (the system has a few steps, usually 15). */
    fun volumePercent(volume: Int, max: Int): Int = if (max <= 0) 0 else Math.round(volume.coerceIn(0, max) * 100f / max)

    /** The system step nearest to a 0-100 level. */
    fun volumeStep(percent: Int, max: Int): Int = if (max <= 0) 0 else Math.round(percent.coerceIn(0, 100) * max / 100f).coerceIn(0, max)

    /** The same fields the agent's audio state has, so the widget's volume row can show the phone's instead. */
    fun audioJson(volume: Int, max: Int, muted: Boolean): String =
        "{\"volume\":${volumePercent(volume, max)},\"muted\":$muted,\"canControl\":true,\"phone\":true}"

    /** Most queue tracks handed to the page: a play queue can hold a whole library, and the widget shows a short list. */
    const val MAX_QUEUE = 100

    /** Tracks kept before the playing one when the queue is cut, so the last few played stay in reach. */
    private const val QUEUE_BEFORE = 10

    /**
     * The part of a queue of [size] tracks that the page gets: all of it when it fits, else [MAX_QUEUE] tracks that start a
     * few before the playing one ([active], -1 when the app marks none), so the playing track is never the one cut off.
     */
    fun queueWindow(size: Int, active: Int): IntRange {
        if (size <= MAX_QUEUE) return 0 until size
        val start = if (active < 0) 0 else (active - QUEUE_BEFORE).coerceIn(0, size - MAX_QUEUE)
        return start until start + MAX_QUEUE
    }

    /**
     * The Phone queue widget's reading. With no song shown on the phone it is {"none":true}; otherwise the app, the song,
     * whether it plays, the queue's title, the active track's id and the tracks (cut by [queueWindow]). Ids go to the page
     * as strings: a queue id is a Long, which a JavaScript number cannot always hold exactly. Nothing that moves on its own
     * (the position) is in it, so two readings of the same queue are the same text and the page can skip redrawing.
     */
    fun queueJson(t: PhoneTrack?, queueTitle: String?, activeId: Long, items: List<QueueEntry>): String {
        if (t == null) return "{\"none\":true}"
        val active = items.indexOfFirst { it.id == activeId }
        val sb = StringBuilder(256 + 96 * minOf(items.size, MAX_QUEUE))
            .append("{\"app\":").append(quote(t.app))
            .append(",\"title\":").append(quote(t.title))
            .append(",\"artist\":").append(quote(t.artist))
            .append(",\"playing\":").append(t.playing)
            .append(",\"queueTitle\":").append(quote(cut(queueTitle)))
            .append(",\"active\":").append(if (active < 0) "null" else quote(activeId.toString()))
            .append(",\"total\":").append(items.size)
            .append(",\"items\":[")
        var first = true
        for (i in queueWindow(items.size, active)) {
            val e = items[i]
            if (!first) sb.append(',')
            first = false
            sb.append("{\"id\":").append(quote(e.id.toString()))
                .append(",\"title\":").append(quote(cut(e.title)))
                .append(",\"artist\":").append(quote(cut(e.artist))).append('}')
        }
        return sb.append("]}").toString()
    }

    /** A queue id as the page sends it back (a string of digits), or null for anything else. */
    fun queueId(text: String?): Long? {
        val s = text?.trim().orEmpty()
        if (s.isEmpty() || s.length > 20 || !s.all { it.isDigit() || it == '-' }) return null
        return s.toLongOrNull()
    }

    /** The buttons the page may press; anything else is ignored. */
    fun validAction(action: String) = action == "playpause" || action == "next" || action == "prev" || action == "seek"
}
