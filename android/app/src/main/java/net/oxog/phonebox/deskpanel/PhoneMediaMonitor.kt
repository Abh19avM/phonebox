package net.oxog.phonebox.deskpanel

import android.content.ComponentName
import android.content.Context
import android.content.Intent
import android.graphics.Bitmap
import android.media.AudioManager
import android.media.MediaMetadata
import android.media.browse.MediaBrowser
import android.media.session.MediaController
import android.media.session.MediaSession
import android.media.session.MediaSessionManager
import android.media.session.PlaybackState
import android.os.Build
import android.os.Handler
import android.os.Looper
import android.os.SystemClock
import android.util.Base64
import android.view.KeyEvent
import java.io.ByteArrayOutputStream
import java.util.concurrent.ConcurrentHashMap
import java.util.concurrent.Executors

/**
 * Reads what the phone itself is playing (Spotify, YouTube Music, a browser...) from Android's media sessions, so the panel's
 * Now playing widget can show it and its buttons can drive it when the computer plays nothing. Reading sessions needs the
 * PhoneBox notification listener to be allowed (Android's rule), which is why it runs inside [PhoneNotificationListener].
 * Nothing here leaves the phone: the song goes to the panel's page in this app, never to the computer. It is off until the
 * "Show the phone's music" switch is on.
 *
 * It is cheap by design, because the session callbacks run on the main thread (a player may update its state every second):
 * nothing is done while the panel is not on screen ([onChange] is null then), what the callbacks hand over is kept (no IPC
 * to read a session again), and the cover picture is scaled and compressed on a background thread, once per song.
 */
object PhoneMediaMonitor {
    private val main = Handler(Looper.getMainLooper())
    private val encoder = Executors.newSingleThreadExecutor()

    /** One active session with what Android last told us about it (from the callbacks, so it is never asked again). */
    private class Held(val controller: MediaController) {
        @Volatile var state: PlaybackState? = null
        @Volatile var metadata: MediaMetadata? = null
        @Volatile var queue: List<QueueEntry> = emptyList() // the app's play queue, turned into plain entries once per change
        @Volatile var queueTitle = ""
        lateinit var callback: MediaController.Callback
    }

    // all of these change on the main thread only (onMain); the volatile ones are also read from the page's JavaScript thread
    private var context: Context? = null
    private var manager: MediaSessionManager? = null
    private var sessionsListener: MediaSessionManager.OnActiveSessionsChangedListener? = null
    @Volatile private var held: List<Held> = emptyList()
    private class Reading(val track: PhoneTrack?, val at: Long)
    @Volatile private var reading = Reading(null, 0)
    private val labels = ConcurrentHashMap<String, String>()
    private var artKey = ""
    private var artHadBitmap = false
    private var artSeq = 0
    private var coverGen = 0
    @Volatile private var artData: String? = null
    @Volatile private var chosen: MediaController? = null
    @Volatile private var artId = 0

    /** The shown session's queue for the Phone queue widget, with its controller so a tap goes to the queue it saw. */
    private class QueueReading(val controller: MediaController, val entries: List<QueueEntry>, val title: String, val activeId: Long)
    @Volatile private var queueReading: QueueReading? = null

    // player discovery cache, background resume sequence, and auto-return watch after launching a player
    private const val PLAYERS_CACHE_MS = 60_000L
    private const val FALLBACK_LAUNCH_MS = 2_000L
    private const val PLAY_RETURN_WINDOW_MS = 25_000L
    private const val BROWSE_RETURN_WINDOW_MS = 180_000L
    private val playerCacheGate = Any()
    @Volatile private var cachedPlayerPkgs: List<String> = emptyList()
    @Volatile private var playersCachedAt = 0L
    private var playerOrderGen = 0L
    private var playSeq = 0
    private var activeBrowser: MediaBrowser? = null
    private var pendingReturn: Runnable? = null

    private class ReturnWatch(
        val pkg: String,
        val mode: String,
        val baselineKey: String,
        val expiresAt: Long,
        var sentPlayAfterLaunch: Boolean = false,
    )
    private var returnWatch: ReturnWatch? = null

    /**
     * Called on the main thread with the song as JSON ("null" for none) whenever the panel should update. Set only while the
     * panel is on screen: setting it reads the sessions once, to catch up with what happened meanwhile.
     */
    @Volatile var onChange: ((String) -> Unit)? = null
        set(value) {
            field = value
            if (value != null) onMain { refresh() }
        }

    /** The song now, as the panel's media object, or "null". */
    fun current(): String {
        val r = reading // once: the track and the moment it was read belong together
        return PhoneMediaModel.json(PhoneMediaModel.advance(r.track, r.at, SystemClock.elapsedRealtime())) // its position as of now, not as of the last event
    }

    /** The cover picture of song [id] as a data URL, or "" (it is gone or never existed). */
    fun art(id: Int): String = if (id != 0 && id == artId) artData.orEmpty() else ""

    private fun onMain(block: () -> Unit) { if (Looper.myLooper() == main.looper) block() else main.post(block) }

    /** Starts or stops to match the phone's switch and whether Android has bound the notification listener. Safe to call often. */
    fun sync(app: Context) {
        val wanted = BridgePrefs.phoneMediaEnabled(app) && PhoneNotificationListener.connected
        val component = ComponentName(app, PhoneNotificationListener::class.java)
        onMain { if (wanted) start(app.applicationContext, component) else stop() }
    }

    private fun start(app: Context, component: ComponentName) {
        if (context != null && sessionsListener != null) return // already running
        stop()
        try {
            val m = app.getSystemService(Context.MEDIA_SESSION_SERVICE) as? MediaSessionManager ?: return
            val listener = MediaSessionManager.OnActiveSessionsChangedListener { adopt(it.orEmpty()) }
            m.addOnActiveSessionsChangedListener(listener, component, main)
            context = app
            manager = m
            sessionsListener = listener
            adopt(m.getActiveSessions(component))
        } catch (_: SecurityException) {
            stop() // notification access is not allowed (yet)
        } catch (_: Exception) {
            stop()
        }
    }

    fun stop() = onMain {
        try { sessionsListener?.let { manager?.removeOnActiveSessionsChangedListener(it) } } catch (_: Exception) {}
        sessionsListener = null
        manager = null
        context = null
        release()
        disconnectBrowser()
        playSeq++
        cancelReturnWatchLocked()
        chosen = null
        queueReading = null
        val hadSong = reading.track != null
        reading = Reading(null, 0)
        coverGen++ // a cover still being encoded is dropped
        artKey = ""; artHadBitmap = false; artData = null; artId = 0
        if (hadSong) publish("null") // the page is told only when it had a song to forget
    }

    /** Clears any pending automatic return to the panel (called when the panel resumes on screen). */
    fun clearReturnWatch() = onMain { cancelReturnWatchLocked() }

    private fun cancelReturnWatchLocked() {
        returnWatch = null
        pendingReturn?.let { main.removeCallbacks(it) }
        pendingReturn = null
    }

    private fun release() {
        for (h in held) try { h.controller.unregisterCallback(h.callback) } catch (_: Exception) {}
        held = emptyList()
    }

    private fun adopt(controllers: List<MediaController>) {
        release()
        held = controllers.map { c ->
            val h = Held(c)
            // read once now; from here on the callbacks carry what changed
            try { h.state = c.playbackState; h.metadata = c.metadata } catch (_: Exception) {}
            try { h.queue = entries(c.queue); h.queueTitle = PhoneMediaModel.cut(c.queueTitle?.toString()) } catch (_: Exception) {}
            h.callback = object : MediaController.Callback() {
                override fun onPlaybackStateChanged(state: PlaybackState?) { h.state = state; refresh() }
                override fun onMetadataChanged(metadata: MediaMetadata?) { h.metadata = metadata; refresh() }
                override fun onQueueChanged(queue: List<MediaSession.QueueItem>?) { h.queue = entries(queue); refresh() }
                override fun onQueueTitleChanged(title: CharSequence?) { h.queueTitle = PhoneMediaModel.cut(title?.toString()); refresh() }
                override fun onSessionDestroyed() { h.state = null; h.metadata = null; h.queue = emptyList(); refresh() }
            }
            try { c.registerCallback(h.callback, main) } catch (_: Exception) {}
            h
        }
        refresh()
    }

    /** A queue as plain entries: its id, title and subtitle (the artist, in the apps that fill it). */
    private fun entries(queue: List<MediaSession.QueueItem>?): List<QueueEntry> = queue.orEmpty().map { q ->
        val d = q.description
        QueueEntry(q.queueId, PhoneMediaModel.cut(d?.title?.toString()), PhoneMediaModel.cut(d?.subtitle?.toString()))
    }

    private fun titleOf(md: MediaMetadata?): String =
        PhoneMediaModel.cut(md?.getString(MediaMetadata.METADATA_KEY_TITLE) ?: md?.getString(MediaMetadata.METADATA_KEY_DISPLAY_TITLE))

    private fun artistOf(md: MediaMetadata?): String =
        PhoneMediaModel.cut(md?.getString(MediaMetadata.METADATA_KEY_ARTIST) ?: md?.getString(MediaMetadata.METADATA_KEY_ALBUM_ARTIST)
            ?: md?.getString(MediaMetadata.METADATA_KEY_DISPLAY_SUBTITLE))

    private fun albumOf(md: MediaMetadata?): String =
        PhoneMediaModel.cut(md?.getString(MediaMetadata.METADATA_KEY_ALBUM))

    private fun trackKeyOf(pkg: String, md: MediaMetadata?): String {
        val title = titleOf(md)
        if (title.isEmpty()) return ""
        return "$pkg|$title|${artistOf(md)}|${albumOf(md)}"
    }

    private fun refresh() {
        val app = context ?: return
        // Check auto-return even while the panel is paused (onChange == null) so PhoneBox can return once the player starts.
        checkReturnWatch(app)
        if (onChange == null) return // the panel is not on screen: nothing is worked out (it catches up when it comes back)
        val pinned = BridgePrefs.phoneMediaPlayer(app)
        val facts = held.map { h ->
            val state = h.state?.state ?: 0
            SessionFacts(
                h.controller.packageName,
                PhoneMediaModel.isPlaying(state),
                PhoneMediaModel.isPaused(state),
                titleOf(h.metadata).isNotEmpty(),
                PhoneMediaModel.isStopped(state),
            )
        }
        val at = PhoneMediaModel.pick(app.packageName, facts, pinned)
        val picked = if (at < 0) null else held[at]
        chosen = picked?.controller
        // kept before the check below: a new active track arrives with a playback state that may say nothing new otherwise
        queueReading = picked?.let { QueueReading(it.controller, it.queue, it.queueTitle,
            it.state?.activeQueueItemId ?: MediaSession.QueueItem.UNKNOWN_ID.toLong()) }
        val track = picked?.let { try { build(app, it) } catch (_: Exception) { null } }
            ?: standbyForPinned(app, pinned)
        val now = SystemClock.elapsedRealtime()
        val before = reading
        if (!PhoneMediaModel.worthSending(before.track, before.at, track, now)) return
        reading = Reading(track, now)
        publish(PhoneMediaModel.json(track))
    }

    private fun standbyForPinned(app: Context, pinned: String): PhoneTrack? {
        if (pinned.isEmpty() || !PhoneAppRules.isPackageName(pinned) || pinned == app.packageName) return null
        val launchable = try { app.packageManager.getLaunchIntentForPackage(pinned) != null } catch (_: Exception) { false }
        if (!launchable) {
            BridgePrefs.setPhoneMediaPlayer(app, "")
            return null
        }
        return PhoneMediaModel.standbyTrack(pinned, label(app, pinned))
    }

    private fun checkReturnWatch(app: Context) {
        val watch = returnWatch ?: return
        if (SystemClock.elapsedRealtime() > watch.expiresAt) {
            returnWatch = null
            return
        }
        val h = preferredHeld(app, watch.pkg, null)
        val state = h?.state?.state ?: 0
        val playing = PhoneMediaModel.isPlaying(state)
        // If we launched the app as a play fallback and its session appeared paused/stopped, poke play once automatically.
        if (PhoneMediaModel.shouldPokePlayAfterLaunch(watch.mode, h != null, state, watch.sentPlayAfterLaunch)) {
            watch.sentPlayAfterLaunch = true
            try { h!!.controller.transportControls.play() } catch (_: Exception) {}
        }
        val trackKey = if (h != null) trackKeyOf(watch.pkg, h.metadata) else ""
        if (PhoneMediaModel.shouldReturnToPanel(watch.mode, watch.baselineKey, playing, trackKey)) {
            cancelReturnWatchLocked()
            val task = Runnable {
                pendingReturn = null
                bringPanelToFront(app)
            }
            pendingReturn = task
            main.postDelayed(task, 350L)
        }
    }

    private fun bringPanelToFront(app: Context) {
        try {
            val intent = Intent(app, MainActivity::class.java).apply {
                addFlags(Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_REORDER_TO_FRONT or Intent.FLAG_ACTIVITY_SINGLE_TOP)
            }
            app.startActivity(intent)
        } catch (_: Exception) {}
    }

    private fun publish(next: String) {
        onChange?.invoke(next)
    }

    private fun build(app: Context, h: Held): PhoneTrack {
        val md = h.metadata
        val st = h.state
        val title = titleOf(md)
        val artist = artistOf(md)
        val album = albumOf(md)
        val state = st?.state ?: 0
        val playing = PhoneMediaModel.isPlaying(state)
        val dur = PhoneMediaModel.duration(md?.getLong(MediaMetadata.METADATA_KEY_DURATION) ?: 0)
        val known = st != null && st.position >= 0
        val pos = PhoneMediaModel.position(st?.position ?: -1, st?.lastPositionUpdateTime ?: 0, SystemClock.elapsedRealtime(),
            st?.playbackSpeed ?: 1f, playing, dur)
        val canSeek = dur > 0 && known && (st!!.actions and PlaybackState.ACTION_SEEK_TO) != 0L
        val pkg = h.controller.packageName
        return PhoneTrack(pkg, label(app, pkg), title, artist, album, playing, pos, dur, canSeek,
            PhoneMediaModel.rate(st?.playbackSpeed ?: 1f), coverFor(pkg, title, artist, album, md))
    }

    /**
     * The id of the cover picture for this song (0 while there is none). The picture is scaled and compressed on a background
     * thread, once per song (and again only if it arrives after the first metadata); when it is ready the song is worked out
     * again, which tells the page the new id.
     */
    private fun coverFor(pkg: String, title: String, artist: String, album: String, md: MediaMetadata?): Int {
        val key = "$pkg|$title|$artist|$album"
        val bitmap = try {
            md?.getBitmap(MediaMetadata.METADATA_KEY_ART) ?: md?.getBitmap(MediaMetadata.METADATA_KEY_ALBUM_ART)
                ?: md?.getBitmap(MediaMetadata.METADATA_KEY_DISPLAY_ICON)
        } catch (_: Exception) { null }
        if (key == artKey && (artHadBitmap || bitmap == null)) return artId // this song's cover is done, pending, or there is none
        coverGen++
        val gen = coverGen
        artKey = key
        artHadBitmap = bitmap != null
        artData = null
        artId = 0
        if (bitmap == null) return 0
        encoder.execute {
            val data = encode(bitmap)
            main.post {
                if (gen != coverGen || key != artKey) return@post // another song since
                artData = data
                artId = if (data == null) 0 else PhoneMediaModel.ART_ID_BASE + ++artSeq
                if (artId != 0) refresh()
            }
        }
        return 0
    }

    /** A small JPEG (at most 256 px) as a data URL: the panel shows it in a card a few centimetres wide. Runs off the main thread.
     * Null (no cover) when the bitmap cannot be encoded: compress() reports some failures by returning false with nothing written. */
    private fun encode(src: Bitmap): String? {
        if (src.isRecycled || src.width <= 0 || src.height <= 0) return null
        val made = ArrayList<Bitmap>(2) // bitmaps made here; src belongs to the media session
        return try {
            var bmp = src
            // A hardware bitmap cannot be drawn into a software canvas (scaling it fails before Android 9): copy it first.
            if (Build.VERSION.SDK_INT >= 26 && bmp.config == Bitmap.Config.HARDWARE)
                bmp = bmp.copy(Bitmap.Config.ARGB_8888, false)?.also { made += it } ?: return null
            val side = maxOf(bmp.width, bmp.height)
            if (side > 256) {
                val scaled = Bitmap.createScaledBitmap(bmp, maxOf(1, bmp.width * 256 / side), maxOf(1, bmp.height * 256 / side), true)
                if (scaled !== bmp && scaled !== src) made += scaled
                bmp = scaled
            }
            val out = ByteArrayOutputStream()
            if (!bmp.compress(Bitmap.CompressFormat.JPEG, 80, out) || out.size() == 0) null
            else "data:image/jpeg;base64," + Base64.encodeToString(out.toByteArray(), Base64.NO_WRAP)
        } catch (_: Exception) { null } finally { made.forEach { it.recycle() } }
    }

    /** The app's name, asked of the package manager once per app. */
    private fun label(app: Context, pkg: String): String {
        labels[pkg]?.let { return it }
        val name = try { app.packageManager.getApplicationLabel(app.packageManager.getApplicationInfo(pkg, 0)).toString() } catch (_: Exception) { pkg }
        return labels.putIfAbsent(pkg, name) ?: name
    }

    private fun audio(app: Context) = app.getSystemService(Context.AUDIO_SERVICE) as AudioManager

    /** The phone's media volume and mute, in the shape of the agent's audio state: what the widget shows while the phone's song is shown. */
    fun audioJson(app: Context): String = try {
        val am = audio(app)
        val volume = am.getStreamVolume(AudioManager.STREAM_MUSIC)
        val muted = if (Build.VERSION.SDK_INT >= 23) am.isStreamMute(AudioManager.STREAM_MUSIC) else volume == 0
        PhoneMediaModel.audioJson(volume, am.getStreamMaxVolume(AudioManager.STREAM_MUSIC), muted)
    } catch (_: Exception) { "null" }

    /** Sets the phone's media volume to [percent] (0-100), without the system's volume panel. */
    fun setVolume(app: Context, percent: Int): Boolean = try {
        val am = audio(app)
        am.setStreamVolume(AudioManager.STREAM_MUSIC, PhoneMediaModel.volumeStep(percent, am.getStreamMaxVolume(AudioManager.STREAM_MUSIC)), 0)
        true
    } catch (_: Exception) { false }

    /** Mutes or unmutes the phone's media (Android 6 and later; older systems have no such call that works for an app). */
    fun toggleMute(app: Context): Boolean = try {
        if (Build.VERSION.SDK_INT < 23) false
        else { audio(app).adjustStreamVolume(AudioManager.STREAM_MUSIC, AudioManager.ADJUST_TOGGLE_MUTE, 0); true }
    } catch (_: Exception) { false }

    /** The shown song's play queue for the Phone queue widget, as JSON ({"none":true} while no song is shown). */
    fun queue(): String {
        val q = queueReading
        val track = reading.track
        return if (q == null || track == null) PhoneMediaModel.queueJson(null, null, 0, emptyList())
        else PhoneMediaModel.queueJson(track, q.title, q.activeId, q.entries)
    }

    /**
     * Plays track [id] of the shown song's queue. Only an id that is in that queue now is sent to the app, so
     * the page cannot make the app skip to anything else. False when nothing is there or the app refuses.
     */
    fun playQueued(id: Long): Boolean {
        val q = queueReading ?: return false
        if (q.entries.none { it.id == id }) return false
        return try { q.controller.transportControls.skipToQueueItem(id); true } catch (_: Exception) { false }
    }

    /** Installed media players discovered dynamically (MediaBrowserService + ACTION_MEDIA_BUTTON + active sessions). */
    fun playersJson(app: Context): String {
        val ctx = app.applicationContext
        val pkgs = discoverPackages(ctx)
        val pinned = BridgePrefs.phoneMediaPlayer(ctx)
        val currentPkg = reading.track?.pkg.orEmpty()
        val sessionStates = PhoneMediaModel.aggregatePlayerStates(held.map { it.controller.packageName to (it.state?.state ?: 0) })
        val players = pkgs.map { pkg ->
            val (playing, paused) = sessionStates[pkg] ?: (false to false)
            val isPinned = pinned.isNotEmpty() && pkg == pinned
            val selected = if (pinned.isNotEmpty()) isPinned else pkg == currentPkg
            PhonePlayer(
                pkg = pkg,
                name = label(ctx, pkg),
                playing = playing,
                paused = paused,
                selected = selected,
                pinned = isPinned,
            )
        }
        return PhoneMediaModel.playersJson(players)
    }

    /** Launcher icon for one discovered media player package as a PNG data URL, or "". */
    fun playerIcon(app: Context, pkg: String): String {
        val ctx = app.applicationContext
        if (!PhoneAppRules.isPackageName(pkg) || pkg !in discoverPackages(ctx)) return ""
        val b64 = AppIcons.base64(ctx, pkg) ?: return ""
        return "data:image/png;base64,$b64"
    }

    /**
     * Toggles pinning [pkg] from the player bar. Tapping an unpinned player pins it, pauses any other playing phone
     * app, and starts playback in background (launching only if needed). Tapping the already-pinned player unpins it
     * and returns to Auto mode. Only players listed by the bar (or the currently pinned player, to unpin) are accepted.
     */
    fun selectPlayer(app: Context, pkg: String): Boolean {
        val ctx = app.applicationContext
        val currentPinned = BridgePrefs.phoneMediaPlayer(ctx)
        if (pkg.isEmpty() || (pkg != currentPinned && pkg !in discoverPackages(ctx))) return false
        onMain {
            playSeq++
            disconnectBrowser()
            cancelReturnWatchLocked()
            val nextPinned = PhoneMediaModel.nextPinnedPlayer(BridgePrefs.phoneMediaPlayer(ctx), pkg)
            BridgePrefs.setPhoneMediaPlayer(ctx, nextPinned)
            if (nextPinned.isEmpty()) {
                refresh()
                return@onMain
            }
            for (h in held) {
                if (h.controller.packageName != nextPinned && PhoneMediaModel.isPlaying(h.state?.state ?: 0)) {
                    try { h.controller.transportControls.pause() } catch (_: Exception) {}
                }
            }
            refresh()
            startPlayback(ctx, nextPinned, explicitPick = true)
        }
        return true
    }

    /** Discovered media players on this phone in their current display order as `(packageName, label)` pairs. */
    fun discoveredPlayers(app: Context): List<Pair<String, String>> {
        val ctx = app.applicationContext
        return discoverPackages(ctx).map { pkg -> pkg to label(ctx, pkg) }
    }

    /** Saves a user-defined player icon order (comma-separated package names) restricted to discovered players. */
    fun setPlayerOrder(app: Context, csv: String): Boolean {
        val ctx = app.applicationContext
        val allowed = discoverPackages(ctx).toHashSet()
        val pkgs = PhoneMediaModel.parsePlayerOrder(csv, ctx.packageName) { PhoneAppRules.isPackageName(it) && it in allowed }
        return setPlayerOrder(ctx, pkgs)
    }

    /** Saves a user-defined player icon order and refreshes the player list cache. */
    fun setPlayerOrder(app: Context, pkgs: List<String>): Boolean {
        val ctx = app.applicationContext
        val clean = pkgs.filter { PhoneAppRules.isPackageName(it) && it != ctx.packageName }.distinct()
        if (clean.isEmpty()) return false
        synchronized(playerCacheGate) {
            BridgePrefs.setPhoneMediaPlayerOrder(ctx, clean)
            playerOrderGen++
            playersCachedAt = 0L
            cachedPlayerPkgs = emptyList()
        }
        return true
    }

    /** Restores the default automatic player order (music apps alphabetically, video apps last). */
    fun resetPlayerOrder(app: Context) {
        val ctx = app.applicationContext
        synchronized(playerCacheGate) {
            BridgePrefs.setPhoneMediaPlayerOrder(ctx, emptyList())
            playerOrderGen++
            playersCachedAt = 0L
            cachedPlayerPkgs = emptyList()
        }
    }

    /** Opens [pkg] (or the currently selected phone player) so the user can pick a playlist, returning to PhoneBox once a new track starts playing. */
    fun openPlayer(app: Context, pkg: String): Boolean {
        val ctx = app.applicationContext
        val target = pkg.ifEmpty { reading.track?.pkg ?: BridgePrefs.phoneMediaPlayer(ctx) }
        if (target.isEmpty() || target !in discoverPackages(ctx)) return false
        onMain {
            playSeq++
            disconnectBrowser()
            cancelReturnWatchLocked()
            val h = preferredHeld(ctx, target)
            val baseline = if (h != null) trackKeyOf(target, h.metadata) else ""
            returnWatch = ReturnWatch(
                pkg = target,
                mode = "on_new_track",
                baselineKey = baseline,
                expiresAt = SystemClock.elapsedRealtime() + BROWSE_RETURN_WINDOW_MS,
                sentPlayAfterLaunch = true,
            )
            launchPackage(ctx, target)
        }
        return true
    }

    private fun isLaunchablePlayer(app: Context, pkg: String): Boolean {
        if (!PhoneAppRules.isPackageName(pkg) || pkg == app.packageName) return false
        return try { app.packageManager.getLaunchIntentForPackage(pkg) != null } catch (_: Exception) { false }
    }

    @Suppress("DEPRECATION")
    private fun discoverPackages(app: Context): List<String> {
        val now = SystemClock.elapsedRealtime()
        val sessionPkgs = held.map { it.controller.packageName }.filter { isLaunchablePlayer(app, it) }
        val pinned = BridgePrefs.phoneMediaPlayer(app).takeIf { isLaunchablePlayer(app, it) }
        val (gen, cached) = synchronized(playerCacheGate) {
            val needsRefresh = cachedPlayerPkgs.isEmpty() || now - playersCachedAt > PLAYERS_CACHE_MS ||
                sessionPkgs.any { it !in cachedPlayerPkgs } || (pinned != null && pinned !in cachedPlayerPkgs)
            playerOrderGen to if (needsRefresh) null else cachedPlayerPkgs
        }
        if (cached != null) return cached
        val pm = app.packageManager
        val found = LinkedHashSet<String>()
        try {
            pm.queryIntentServices(Intent("android.media.browse.MediaBrowserService"), 0)
                .mapNotNull { it.serviceInfo?.packageName }
                .forEach { if (isLaunchablePlayer(app, it)) found.add(it) }
        } catch (_: Exception) {}
        try {
            pm.queryBroadcastReceivers(Intent(Intent.ACTION_MEDIA_BUTTON), 0)
                .mapNotNull { it.activityInfo?.packageName }
                .forEach { if (isLaunchablePlayer(app, it)) found.add(it) }
        } catch (_: Exception) {}
        found.addAll(sessionPkgs)
        if (pinned != null) found.add(pinned)
        val labelMap = found.associateWith { label(app, it) }
        val sorted = PhoneMediaModel.sortPackages(found, labelMap, BridgePrefs.phoneMediaPlayerOrder(app))
        synchronized(playerCacheGate) {
            // Only publish into the cache if no order change invalidated this generation while discovering.
            if (gen == playerOrderGen) {
                cachedPlayerPkgs = sorted
                playersCachedAt = now
            }
        }
        return sorted
    }

    /** Picks the controller for [pkg] matching the displayed track first, avoiding unrelated secondary sessions of the same package. */
    private fun preferredHeld(app: Context, pkg: String, target: MediaController? = chosen): Held? {
        if (target != null && target.packageName == pkg) {
            held.firstOrNull { it.controller === target }?.let { return it }
        }
        val facts = held.map { h ->
            val st = h.state?.state ?: 0
            SessionFacts(
                h.controller.packageName,
                PhoneMediaModel.isPlaying(st),
                PhoneMediaModel.isPaused(st),
                titleOf(h.metadata).isNotEmpty(),
                PhoneMediaModel.isStopped(st),
            )
        }
        val idx = PhoneMediaModel.pick(app.packageName, facts, pkg)
        if (idx in held.indices) return held[idx]
        return held.firstOrNull { it.controller.packageName == pkg }
    }

    private fun startPlayback(app: Context, pkg: String, preferred: MediaController? = chosen, explicitPick: Boolean = false) {
        val seq = ++playSeq
        disconnectBrowser()
        cancelReturnWatchLocked()
        val existing = preferredHeld(app, pkg, preferred)
        val hasExisting = existing != null
        if (existing != null) {
            if (PhoneMediaModel.isPendingPlayback(existing.state?.state ?: 0)) return
            try { existing.controller.transportControls.play() } catch (_: Exception) {}
        } else {
            // Session was destroyed (e.g. after long pause or playlist end): try waking it in background first.
            sendMediaButtonPlay(app, pkg)
            resumeViaMediaBrowser(app, pkg, seq)
        }
        if (hasExisting && !explicitPick) return
        // Only open the player app if background playback did not start within FALLBACK_LAUNCH_MS.
        main.postDelayed({
            if (seq != playSeq) return@postDelayed
            disconnectBrowser()
            val cur = preferredHeld(app, pkg, preferred)
            val st = cur?.state?.state ?: 0
            if (!PhoneMediaModel.shouldFallbackLaunch(hasExisting, explicitPick, st)) return@postDelayed
            returnWatch = ReturnWatch(
                pkg = pkg,
                mode = "on_playing",
                baselineKey = "",
                expiresAt = SystemClock.elapsedRealtime() + PLAY_RETURN_WINDOW_MS,
                sentPlayAfterLaunch = false,
            )
            launchPackage(app, pkg)
        }, FALLBACK_LAUNCH_MS)
    }

    @Suppress("DEPRECATION")
    private fun sendMediaButtonPlay(app: Context, pkg: String) {
        try {
            val receivers = app.packageManager.queryBroadcastReceivers(Intent(Intent.ACTION_MEDIA_BUTTON).setPackage(pkg), 0)
            val comp = receivers.firstOrNull()?.activityInfo?.let { ComponentName(it.packageName, it.name) } ?: return
            val down = Intent(Intent.ACTION_MEDIA_BUTTON).setComponent(comp)
                .putExtra(Intent.EXTRA_KEY_EVENT, KeyEvent(KeyEvent.ACTION_DOWN, KeyEvent.KEYCODE_MEDIA_PLAY))
            val up = Intent(Intent.ACTION_MEDIA_BUTTON).setComponent(comp)
                .putExtra(Intent.EXTRA_KEY_EVENT, KeyEvent(KeyEvent.ACTION_UP, KeyEvent.KEYCODE_MEDIA_PLAY))
            app.sendBroadcast(down)
            app.sendBroadcast(up)
        } catch (_: Exception) {}
    }

    @Suppress("DEPRECATION")
    private fun resumeViaMediaBrowser(app: Context, pkg: String, seq: Int) {
        try {
            val services = app.packageManager.queryIntentServices(Intent("android.media.browse.MediaBrowserService").setPackage(pkg), 0)
            val comp = services.firstOrNull()?.serviceInfo?.let { ComponentName(it.packageName, it.name) } ?: return
            var browser: MediaBrowser? = null
            val cb = object : MediaBrowser.ConnectionCallback() {
                override fun onConnected() {
                    if (seq != playSeq) { try { browser?.disconnect() } catch (_: Exception) {}; return }
                    try {
                        val token = browser?.sessionToken ?: return
                        MediaController(app, token).transportControls.play()
                    } catch (_: Exception) {}
                    main.postDelayed({ if (activeBrowser === browser) disconnectBrowser() }, 600L)
                }
                override fun onConnectionFailed() { if (activeBrowser === browser) disconnectBrowser() }
                override fun onConnectionSuspended() { if (activeBrowser === browser) disconnectBrowser() }
            }
            browser = MediaBrowser(app, comp, cb, null)
            activeBrowser = browser
            browser.connect()
        } catch (_: Exception) {}
    }

    private fun disconnectBrowser() {
        try { activeBrowser?.disconnect() } catch (_: Exception) {}
        activeBrowser = null
    }

    private fun launchPackage(app: Context, pkg: String): Boolean = try {
        val intent = app.packageManager.getLaunchIntentForPackage(pkg)?.apply {
            addFlags(Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_RESET_TASK_IF_NEEDED)
        }
        if (intent != null) { app.startActivity(intent); true } else false
    } catch (_: Exception) { false }

    /** A button of the Now playing widget pressed while the phone's song is shown. False when nothing is there to control. */
    fun control(app: Context, action: String, ms: Long): Boolean {
        if (!PhoneMediaModel.validAction(action)) return false
        val ctx = app.applicationContext
        val c = chosen
        if (c == null) {
            if (action != "playpause") return false
            val pinned = BridgePrefs.phoneMediaPlayer(ctx)
            if (pinned.isEmpty() || !isLaunchablePlayer(ctx, pinned)) return false
            onMain { startPlayback(ctx, pinned, preferred = null, explicitPick = false) }
            return true
        }
        return try {
            val t = c.transportControls
            when (action) {
                "playpause" -> {
                    if (PhoneMediaModel.isPlaying(c.playbackState?.state ?: 0)) {
                        // Cancel any pending fallback launch / return watch so pausing right after Play cannot relaunch the player.
                        onMain {
                            playSeq++
                            disconnectBrowser()
                            cancelReturnWatchLocked()
                            try { c.transportControls.pause() } catch (_: Exception) {}
                        }
                    } else {
                        onMain { startPlayback(ctx, c.packageName, c, explicitPick = false) }
                    }
                }
                "next" -> t.skipToNext()
                "prev" -> t.skipToPrevious()
                "seek" -> t.seekTo(PhoneMediaModel.seekTarget(ms, reading.track?.durMs ?: 0))
            }
            true
        } catch (_: Exception) { false }
    }
}
