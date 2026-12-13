package net.oxog.phonebox.deskpanel

/**
 * Small decisions of the power standby, kept free of Android types so they run on a plain JVM
 * (tools/test-bridge-checks.py). [MainActivity] applies them.
 */
object StandbyPolicy {
    /**
     * Whether an answer from the computer should post an immediate standby tick instead of waiting for the next
     * periodic one. Only data standby keys off the answers, and only when the screen was released. While the computer
     * is locked the verdict stays "absent" however often it answers, so an immediate tick would probe again at once
     * and the probes would repeat back to back without the standbyPollMs pause; the unlock edge posts its own tick.
     */
    fun tickOnHostAnswer(mode: String, hostAlive: Boolean, hostLocked: Boolean): Boolean =
        mode == "data" && !hostAlive && !hostLocked
}
