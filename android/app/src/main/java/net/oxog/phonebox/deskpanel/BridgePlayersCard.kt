package net.oxog.phonebox.deskpanel

import android.app.Activity
import android.graphics.Bitmap
import android.graphics.Canvas
import android.graphics.Typeface
import android.graphics.drawable.BitmapDrawable
import android.graphics.drawable.Drawable
import android.view.Gravity
import android.view.View
import android.view.ViewGroup
import android.widget.Button
import android.widget.ImageView
import android.widget.LinearLayout
import android.widget.TextView

/**
 * The discovered phone media players, on the Phone music / Phone bridge screen, with up/down controls and a reset action
 * so the owner can choose the order of the player icons shown in the Now playing widget (shared with the panel's hold-and-drag
 * reorder gesture through [BridgePrefs.phoneMediaPlayerOrder]).
 */
class BridgePlayersCard(private val activity: Activity, private val theme: BridgeTheme) {
    private data class Item(val pkg: String, val label: String, val icon: Drawable?)

    val view = LinearLayout(activity).apply {
        orientation = LinearLayout.VERTICAL
        background = theme.roundRect(theme.card, 16, theme.cardStroke)
        setPadding(theme.dp(16), theme.dp(10), theme.dp(16), theme.dp(12))
    }

    private val list = LinearLayout(activity).apply { orientation = LinearLayout.VERTICAL }
    private val empty = TextView(activity).apply {
        text = activity.getString(R.string.bridge_players_empty)
        textSize = 14f
        setTextColor(theme.muted)
        setPadding(0, theme.dp(8), 0, theme.dp(4))
        visibility = View.GONE
    }
    private val resetButton = Button(activity).apply {
        text = activity.getString(R.string.bridge_players_reset)
        isAllCaps = false
        textSize = 14f
        setTextColor(theme.accentText)
        background = theme.pressable(theme.roundRect(theme.page, 10, theme.cardStroke))
        minimumHeight = theme.dp(44)
        setPadding(theme.dp(14), theme.dp(6), theme.dp(14), theme.dp(6))
        visibility = View.GONE
        setOnClickListener {
            PhoneMediaMonitor.resetPlayerOrder(activity)
            load()
        }
    }

    private val items = ArrayList<Item>()
    private var loadSeq = 0

    init {
        view.addView(TextView(activity).apply {
            text = activity.getString(R.string.bridge_players_title)
            textSize = 17f
            setTextColor(theme.text)
            typeface = Typeface.DEFAULT_BOLD
            minimumHeight = theme.dp(40)
            gravity = Gravity.CENTER_VERTICAL
        })
        view.addView(TextView(activity).apply {
            text = activity.getString(R.string.bridge_players_help)
            textSize = 13f
            setTextColor(theme.muted)
            setPadding(0, 0, 0, theme.dp(8))
        })
        view.addView(empty)
        view.addView(list)
        view.addView(resetButton, LinearLayout.LayoutParams(ViewGroup.LayoutParams.WRAP_CONTENT, ViewGroup.LayoutParams.WRAP_CONTENT).apply {
            topMargin = theme.dp(8)
        })
    }

    /** Discovers installed media players and loads their icons off the main thread, then fills the card. */
    fun load() {
        val seq = ++loadSeq
        Thread {
            val pm = activity.packageManager
            val discovered = PhoneMediaMonitor.discoveredPlayers(activity).map { (pkg, label) ->
                val icon = try { small(pm.getApplicationIcon(pkg)) } catch (_: Exception) { null }
                Item(pkg, label, icon)
            }
            val hasCustom = BridgePrefs.phoneMediaPlayerOrder(activity).isNotEmpty()
            activity.runOnUiThread {
                if (activity.isDestroyed || seq != loadSeq) return@runOnUiThread
                items.clear()
                items.addAll(discovered)
                render(hasCustom)
            }
        }.start()
    }

    private fun move(index: Int, delta: Int) {
        val next = index + delta
        if (index !in items.indices || next !in items.indices) return
        // Invalidate any in-flight onResume load so a stale snapshot cannot overwrite this move.
        ++loadSeq
        val item = items.removeAt(index)
        items.add(next, item)
        PhoneMediaMonitor.setPlayerOrder(activity, items.map { it.pkg })
        render(hasCustomOrder = true)
    }

    private fun render(hasCustomOrder: Boolean) {
        list.removeAllViews()
        empty.visibility = if (items.isEmpty()) View.VISIBLE else View.GONE
        resetButton.visibility = if (hasCustomOrder) View.VISIBLE else View.GONE
        val canReorder = items.size > 1
        items.forEachIndexed { index, item ->
            list.addView(buildRow(index, item, canReorder))
        }
    }

    private fun buildRow(index: Int, item: Item, canReorder: Boolean): View = LinearLayout(activity).apply {
        orientation = LinearLayout.HORIZONTAL
        gravity = Gravity.CENTER_VERTICAL
        setPadding(0, theme.dp(6), 0, theme.dp(6))
        addView(ImageView(activity).apply {
            if (item.icon != null) setImageDrawable(item.icon)
            importantForAccessibility = View.IMPORTANT_FOR_ACCESSIBILITY_NO
        }, LinearLayout.LayoutParams(theme.dp(36), theme.dp(36)))
        addView(TextView(activity).apply {
            text = item.label
            textSize = 16f
            setTextColor(theme.text)
            setPaddingRelative(theme.dp(14), 0, theme.dp(8), 0)
        }, LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1f))
        if (canReorder) {
            addView(arrowButton("▲", activity.getString(R.string.bridge_players_up, item.label), index > 0) {
                move(index, -1)
            }, LinearLayout.LayoutParams(theme.dp(44), theme.dp(44)).apply { marginEnd = theme.dp(6) })
            addView(arrowButton("▼", activity.getString(R.string.bridge_players_down, item.label), index < items.lastIndex) {
                move(index, 1)
            }, LinearLayout.LayoutParams(theme.dp(44), theme.dp(44)))
        }
    }

    private fun arrowButton(symbol: String, description: String, enabled: Boolean, onClick: () -> Unit): Button = Button(activity).apply {
        text = symbol
        contentDescription = description
        textSize = 14f
        setTextColor(theme.text)
        background = theme.pressable(theme.roundRect(theme.page, 10, theme.cardStroke))
        setPadding(0, 0, 0, 0)
        minWidth = 0
        minHeight = 0
        isEnabled = enabled
        alpha = if (enabled) 1f else 0.3f
        setOnClickListener { onClick() }
    }

    private fun small(icon: Drawable): Drawable = try {
        val size = theme.dp(36)
        val bitmap = Bitmap.createBitmap(size, size, Bitmap.Config.ARGB_8888)
        icon.setBounds(0, 0, size, size)
        icon.draw(Canvas(bitmap))
        BitmapDrawable(activity.resources, bitmap)
    } catch (_: Exception) { icon } catch (_: OutOfMemoryError) { icon }
}
