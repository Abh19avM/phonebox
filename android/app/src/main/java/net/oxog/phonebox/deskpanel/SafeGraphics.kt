package net.oxog.phonebox.deskpanel

import android.content.SharedPreferences

/**
 * Safe graphics: a way to keep the panel alive on phones whose GPU driver crashes inside the WebView.
 *
 * Seen on an Android 11 phone with a Mali GPU: the WebView's in-process GPU thread ("Chrome_InProcGp") dies with a null
 * dereference in the vendor's libGLES_mali.so, called from glCopyTexSubImage2D. The thread lives in the app's own process,
 * so the whole app goes down with a native crash (SIGSEGV), nothing can be caught, and the app crashed again 17 to 47
 * seconds after every launch. The trigger is something the panel draws, and a release build cannot say which rule, so safe
 * graphics keeps the panel away from the paths that copy framebuffers into textures: the WebView is drawn in software
 * (LAYER_TYPE_SOFTWARE) and `html.safe-gfx` (safe-gfx.css) turns off filters, backdrop filters, blend modes and will-change.
 *
 * Three modes, chosen in the page overview (Graphics), kept in this phone's own preferences (never in the agent's config:
 * a driver bug belongs to one phone, and the choice has to be known before the WebView exists):
 *  - [Mode.AUTO] (default): safe graphics switch on by themselves after [CRASHES_TO_TRIP] native crashes of this app within
 *    [WINDOW_MS] (read from ApplicationExitInfo, Android 11 and later; older phones never switch by themselves).
 *  - [Mode.HARDWARE]: never switch, whatever the crashes.
 *  - [Mode.SAFE]: always safe.
 *
 * The one rule for leaving safe graphics: once Automatic has switched, it stays on until the owner chooses a mode again
 * (choosing Automatic again forgets the switch and tries hardware drawing; crashes from before that choice do not count).
 * No timer: the bug is in the driver, so trying again by itself would only cost two more crashes a day, and a phone
 * running without effects is fine as a desk panel.
 *
 * Every native crash of the app's own process counts, not only those that mention the GPU: on Android 11 the record of a
 * native crash has no readable trace, a generic description, and this app has no native code of its own, so a native
 * crash is the WebView's (its in-process GPU thread, here).
 */
object SafeGraphics {
    /** ApplicationExitInfo.REASON_CRASH_NATIVE; a constant here so that nothing of API 30 is loaded on older phones. */
    const val REASON_CRASH_NATIVE = 5
    const val WINDOW_MS = 15 * 60 * 1000L
    const val CRASHES_TO_TRIP = 2

    enum class Mode(val value: String) {
        AUTO("auto"), HARDWARE("hardware"), SAFE("safe");

        companion object {
            fun parse(value: String?): Mode = values().firstOrNull { it.value == value } ?: AUTO
        }
    }

    /** One entry of ApplicationExitInfo, reduced to what the rule reads. */
    data class ExitRecord(val timestampMs: Long, val reason: Int, val processName: String?, val description: String? = null)

    /**
     * What is kept between launches. [tripped]: Automatic has switched to safe graphics. [modeSetAtMs]: when the owner last
     * chose a mode (0: never); crashes before it are history.
     */
    data class State(val mode: Mode = Mode.AUTO, val tripped: Boolean = false, val modeSetAtMs: Long = 0L)

    /** [safe]: draw this run in safe graphics. [state]: to be kept. [tellUser]: Automatic has just switched (say so once). */
    data class Decision(val safe: Boolean, val state: State, val tellUser: Boolean)

    /** Native crashes of [packageName]'s own process (not a sandboxed renderer or another app) in the [WINDOW_MS] before [nowMs] and not before [sinceMs]. */
    fun nativeCrashes(exits: List<ExitRecord>, nowMs: Long, packageName: String, sinceMs: Long = 0L): Int =
        exits.count {
            it.reason == REASON_CRASH_NATIVE && it.processName == packageName &&
                it.timestampMs > sinceMs && it.timestampMs <= nowMs && nowMs - it.timestampMs <= WINDOW_MS
        }

    /** Whether [decide] reads the exit history at all, so the caller can skip the system call. */
    fun needsHistory(state: State): Boolean = state.mode == Mode.AUTO && !state.tripped

    fun decide(state: State, exits: List<ExitRecord>, nowMs: Long, packageName: String): Decision = when (state.mode) {
        Mode.SAFE -> Decision(true, state, false)
        Mode.HARDWARE -> Decision(false, state, false)
        Mode.AUTO -> when {
            state.tripped -> Decision(true, state, false)
            nativeCrashes(exits, nowMs, packageName, state.modeSetAtMs) >= CRASHES_TO_TRIP -> Decision(true, state.copy(tripped = true), true)
            else -> Decision(false, state, false)
        }
    }

    /** The owner chose [mode]: whatever Automatic had learned is forgotten, and earlier crashes no longer count. */
    fun choose(mode: Mode, nowMs: Long): State = State(mode, false, nowMs)

    /** Whether the current state draws safe graphics without looking at crashes (the state after [choose], or a kept one). */
    fun isSafe(state: State): Boolean = state.mode == Mode.SAFE || (state.mode == Mode.AUTO && state.tripped)

    /** What the panel's page reads (window.Android.graphics): the mode and whether safe graphics are on now. */
    fun json(state: State, safe: Boolean): String =
        """{"mode":"${state.mode.value}","safe":$safe,"tripped":${state.tripped}}"""

    private const val MODE_KEY = "gfx-mode"
    private const val TRIPPED_KEY = "gfx-tripped"
    private const val CHOSEN_AT_KEY = "gfx-chosen-at"

    fun load(prefs: SharedPreferences): State = State(
        Mode.parse(prefs.getString(MODE_KEY, null)),
        prefs.getBoolean(TRIPPED_KEY, false),
        prefs.getLong(CHOSEN_AT_KEY, 0L),
    )

    fun save(prefs: SharedPreferences, state: State) {
        prefs.edit().putString(MODE_KEY, state.mode.value).putBoolean(TRIPPED_KEY, state.tripped)
            .putLong(CHOSEN_AT_KEY, state.modeSetAtMs).apply()
    }
}
