package net.oxog.phonebox.deskpanel

import net.oxog.phonebox.deskpanel.SafeGraphics.ExitRecord
import net.oxog.phonebox.deskpanel.SafeGraphics.Mode
import net.oxog.phonebox.deskpanel.SafeGraphics.State
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

/** The rule that puts the panel into safe graphics after the phone's GPU driver has crashed the app (SafeGraphics.kt). */
class SafeGraphicsTest {
    private val app = "net.oxog.phonebox.deskpanel"
    private val now = 10_000_000_000L
    private val minute = 60_000L

    private fun nativeCrash(minutesAgo: Long, process: String? = app) =
        ExitRecord(now - minutesAgo * minute, SafeGraphics.REASON_CRASH_NATIVE, process, "crash")

    private fun other(reason: Int, minutesAgo: Long) = ExitRecord(now - minutesAgo * minute, reason, app, null)

    @Test
    fun theReasonIsTheSystemsNativeCrash() {
        assertEquals(android.app.ApplicationExitInfo.REASON_CRASH_NATIVE, SafeGraphics.REASON_CRASH_NATIVE)
    }

    @Test
    fun twoNativeCrashesWithinFifteenMinutesSwitchAutomaticToSafe() {
        val d = SafeGraphics.decide(State(), listOf(nativeCrash(1), nativeCrash(2)), now, app)
        assertTrue(d.safe)
        assertTrue(d.tellUser)
        assertTrue(d.state.tripped)
        assertEquals(Mode.AUTO, d.state.mode)
    }

    @Test
    fun theCrashLoopFromTheReportSwitches() {
        // four crashes within two minutes, 17 to 47 seconds after each launch
        val exits = listOf(nativeCrash(0), nativeCrash(0), nativeCrash(1), nativeCrash(2))
        assertTrue(SafeGraphics.decide(State(), exits, now, app).safe)
    }

    @Test
    fun oneCrashDoesNothing() {
        val d = SafeGraphics.decide(State(), listOf(nativeCrash(1)), now, app)
        assertFalse(d.safe)
        assertFalse(d.tellUser)
        assertFalse(d.state.tripped)
    }

    @Test
    fun crashesFurtherApartThanFifteenMinutesDoNotAddUp() {
        assertFalse(SafeGraphics.decide(State(), listOf(nativeCrash(1), nativeCrash(16)), now, app).safe)
        assertFalse(SafeGraphics.decide(State(), listOf(nativeCrash(30), nativeCrash(60)), now, app).safe)
        // the window is inclusive at exactly fifteen minutes
        assertTrue(SafeGraphics.decide(State(), listOf(nativeCrash(1), nativeCrash(15)), now, app).safe)
    }

    @Test
    fun otherEndsOfTheProcessAreNotNativeCrashes() {
        val exits = listOf(other(4 /* REASON_CRASH: a Java exception */, 1), other(10 /* user requested */, 1),
            other(13 /* other */, 2), other(3 /* ANR */, 2), other(2 /* signaled */, 3))
        assertFalse(SafeGraphics.decide(State(), exits, now, app).safe)
    }

    @Test
    fun aNativeCrashOfAnotherProcessIsNotCounted() {
        // a sandboxed renderer, or the process of another app of the same package name space
        val exits = listOf(nativeCrash(1, "$app:renderer"), nativeCrash(2, null), nativeCrash(2, "com.other.app"))
        assertEquals(0, SafeGraphics.nativeCrashes(exits, now, app))
        assertFalse(SafeGraphics.decide(State(), exits, now, app).safe)
    }

    @Test
    fun aRecordFromTheFutureIsNotCounted() {
        // the clock was set back: such an exit cannot be "within the last 15 minutes"
        assertEquals(0, SafeGraphics.nativeCrashes(listOf(nativeCrash(-5), nativeCrash(-6)), now, app))
    }

    @Test
    fun hardwareNeverSwitches() {
        val d = SafeGraphics.decide(State(Mode.HARDWARE), List(6) { nativeCrash(1) }, now, app)
        assertFalse(d.safe)
        assertFalse(d.tellUser)
        assertEquals(State(Mode.HARDWARE), d.state)
    }

    @Test
    fun safeIsAlwaysSafeAndSaysNothing() {
        val d = SafeGraphics.decide(State(Mode.SAFE), emptyList(), now, app)
        assertTrue(d.safe)
        assertFalse(d.tellUser)
    }

    @Test
    fun onceSwitchedAutomaticStaysSafeWithoutNewCrashesAndTellsOnlyOnce() {
        val first = SafeGraphics.decide(State(), listOf(nativeCrash(1), nativeCrash(2)), now, app)
        assertTrue(first.tellUser)
        // a day later, no crash in sight: still safe, no second message
        val later = SafeGraphics.decide(first.state, emptyList(), now + 24 * 60 * minute, app)
        assertTrue(later.safe)
        assertFalse(later.tellUser)
        assertEquals(first.state, later.state)
    }

    @Test
    fun choosingAModeForgetsTheSwitchAndEarlierCrashes() {
        val tripped = SafeGraphics.decide(State(), listOf(nativeCrash(1), nativeCrash(2)), now, app).state
        assertTrue(SafeGraphics.isSafe(tripped))
        val chosen = SafeGraphics.choose(Mode.AUTO, now)
        assertFalse(chosen.tripped)
        assertFalse(SafeGraphics.isSafe(chosen))
        // the same two crashes, from before the choice, do not switch it again...
        assertFalse(SafeGraphics.decide(chosen, listOf(nativeCrash(1), nativeCrash(2)), now + minute, app).safe)
        // ...but two new ones do
        val newer = listOf(ExitRecord(now + 2 * minute, SafeGraphics.REASON_CRASH_NATIVE, app), ExitRecord(now + 3 * minute, SafeGraphics.REASON_CRASH_NATIVE, app))
        assertTrue(SafeGraphics.decide(chosen, newer, now + 4 * minute, app).safe)
    }

    @Test
    fun isSafeFollowsTheModeAndTheSwitch() {
        assertFalse(SafeGraphics.isSafe(State()))
        assertTrue(SafeGraphics.isSafe(State(Mode.AUTO, tripped = true)))
        assertFalse(SafeGraphics.isSafe(State(Mode.HARDWARE, tripped = true)))
        assertTrue(SafeGraphics.isSafe(State(Mode.SAFE)))
    }

    @Test
    fun theExitHistoryIsOnlyReadWhenAutomaticCouldStillSwitch() {
        assertTrue(SafeGraphics.needsHistory(State()))
        assertFalse(SafeGraphics.needsHistory(State(Mode.AUTO, tripped = true)))
        assertFalse(SafeGraphics.needsHistory(State(Mode.HARDWARE)))
        assertFalse(SafeGraphics.needsHistory(State(Mode.SAFE)))
    }

    @Test
    fun anUnknownSavedModeIsAutomatic() {
        assertEquals(Mode.AUTO, Mode.parse(null))
        assertEquals(Mode.AUTO, Mode.parse("fast"))
        assertEquals(Mode.SAFE, Mode.parse("safe"))
        assertEquals(Mode.HARDWARE, Mode.parse("hardware"))
    }

    @Test
    fun thePageReadsTheStateAsJson() {
        assertEquals("""{"mode":"auto","safe":false,"tripped":false}""", SafeGraphics.json(State(), false))
        assertEquals("""{"mode":"auto","safe":true,"tripped":true}""", SafeGraphics.json(State(Mode.AUTO, true), true))
        assertEquals("""{"mode":"hardware","safe":false,"tripped":false}""", SafeGraphics.json(State(Mode.HARDWARE), false))
    }
}
