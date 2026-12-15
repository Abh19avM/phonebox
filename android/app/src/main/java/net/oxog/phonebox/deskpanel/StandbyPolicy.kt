package net.oxog.phonebox.deskpanel

/**
 * Small decisions of the power standby, kept free of Android types so they run on a plain JVM
 * (tools/test-bridge-checks.py). [MainActivity] applies them.
 */
object StandbyPolicy {
    const val WIFI_DATA = "wifi-data"

    fun modeForConnection(
        configuredMode: String, optedIn: Boolean, lastRoute: AgentLink.Route, hasPairedPc: Boolean,
    ): String = if (configuredMode == "off" && optedIn && lastRoute != AgentLink.Route.USB && hasPairedPc) {
        WIFI_DATA
    } else {
        configuredMode
    }

    fun graceElapsed(nowMs: Long, lostSinceMs: Long, graceMs: Long): Boolean =
        lostSinceMs != 0L && nowMs - lostSinceMs >= graceMs

    /**
     * Whether an answer from the computer should post an immediate standby tick instead of waiting for the next
     * periodic one. Both data standby modes react when the screen hold was released. While the computer
     * is locked, ADB data standby still considers it absent, so an immediate tick would probe again at once
     * and the probes would repeat back to back without the standbyPollMs pause; the unlock edge posts its own tick.
     */
    fun tickOnHostAnswer(mode: String, hostAlive: Boolean, hostLocked: Boolean): Boolean =
        !hostAlive && (mode == WIFI_DATA || (mode == "data" && !hostLocked))
}
