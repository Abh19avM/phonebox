package net.oxog.phonebox.deskpanel

import org.junit.Assert.assertEquals
import org.junit.Test

class PreferredWifiHostsTest {
    @Test
    fun nextRequestTriesTheWorkingFallbackFirst() {
        val preferred = AgentLink.PreferredWifiHosts()
        val hosts = listOf("first", "fallback")
        assertEquals(hosts, preferred.order("A", hosts))

        preferred.remember("A", hosts, "fallback")
        assertEquals(listOf("fallback", "first"), preferred.order("A", hosts))
        assertEquals(listOf("manual", "fallback"), preferred.order("A", listOf("manual", "fallback")))
    }

    @Test
    fun lateReplyForOneComputerKeepsTheOtherComputersPreference() {
        val preferred = AgentLink.PreferredWifiHosts()
        val hosts = listOf("first", "fallback")
        preferred.remember("B", hosts, "fallback")
        preferred.remember("A", hosts, "first")

        assertEquals(listOf("fallback", "first"), preferred.order("B", hosts))
        assertEquals(hosts, preferred.order("A", hosts))

        preferred.forget("B")
        assertEquals(hosts, preferred.order("B", hosts))
    }
}
