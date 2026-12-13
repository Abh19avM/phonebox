package net.oxog.phonebox.deskpanel

// JVM checks for the power standby's small decisions: StandbyPolicy.kt. Run with: python3 tools/test-bridge-checks.py

private var passed = 0
private fun check(name: String, ok: Boolean) {
    if (!ok) throw AssertionError("FAIL: $name")
    passed++
    println("PASS: $name")
}

fun main() {
    check("data standby, screen released, computer unlocked: an answer posts an immediate tick",
        StandbyPolicy.tickOnHostAnswer("data", hostAlive = false, hostLocked = false))
    check("a locked computer's answer posts no immediate tick (no back-to-back probes)",
        !StandbyPolicy.tickOnHostAnswer("data", hostAlive = false, hostLocked = true))
    check("an answer while the hold is already taken posts no tick",
        !StandbyPolicy.tickOnHostAnswer("data", hostAlive = true, hostLocked = false))
    check("power standby never reacts to an answer", !StandbyPolicy.tickOnHostAnswer("power", hostAlive = false, hostLocked = false))
    check("standby off never reacts to an answer", !StandbyPolicy.tickOnHostAnswer("off", hostAlive = false, hostLocked = false))
    println("$passed standby policy checks passed")
}
