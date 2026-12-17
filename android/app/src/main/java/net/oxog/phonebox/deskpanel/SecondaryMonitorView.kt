package net.oxog.phonebox.deskpanel

import android.annotation.SuppressLint
import android.content.Context
import android.graphics.Color
import android.graphics.drawable.GradientDrawable
import android.media.MediaCodec
import android.media.MediaFormat
import android.os.Handler
import android.os.Looper
import android.util.Base64
import android.util.Log
import android.view.Gravity
import android.view.MotionEvent
import android.view.Surface
import android.view.SurfaceHolder
import android.view.SurfaceView
import android.view.View
import android.widget.FrameLayout
import android.widget.TextView
import org.json.JSONObject
import java.io.BufferedInputStream
import java.io.BufferedOutputStream
import java.io.EOFException
import java.io.InputStream
import java.io.OutputStream
import java.security.SecureRandom
import java.util.concurrent.LinkedBlockingQueue
import java.util.concurrent.TimeUnit
import java.util.concurrent.atomic.AtomicBoolean
import javax.net.ssl.SSLSocket

/**
 * Full-screen hardware-accelerated H.264 extended monitor view.
 * Connects over USB or Wi-Fi via [AgentLink.openMonitorSocket] to /api/monitor/stream,
 * decodes Annex-B NAL units into a [SurfaceView] via [MediaCodec], and forwards touch events.
 */
@SuppressLint("ViewConstructor")
class SecondaryMonitorView(
    context: Context,
    private val link: AgentLink,
    private val onExitToPanel: () -> Unit,
) : FrameLayout(context), SurfaceHolder.Callback {

    private val main = Handler(Looper.getMainLooper())
    private val surfaceView = SurfaceView(context)
    private val statusBadge = TextView(context)
    private val exitBtn = TextView(context)

    private val running = AtomicBoolean(false)
    private val sendQueue = LinkedBlockingQueue<String>(64)
    private val rng = SecureRandom()

    @Volatile private var surfaceReady: Surface? = null
    @Volatile private var streamWidth = 1920
    @Volatile private var streamHeight = 1080
    @Volatile private var activeSocket: SSLSocket? = null
    private var workerThread: Thread? = null
    private var codec: MediaCodec? = null
    private var codecConfiguredFor: Pair<Int, Int>? = null

    init {
        setBackgroundColor(Color.BLACK)

        val surfaceParams = LayoutParams(LayoutParams.MATCH_PARENT, LayoutParams.MATCH_PARENT, Gravity.CENTER)
        surfaceView.holder.addCallback(this)
        addView(surfaceView, surfaceParams)

        statusBadge.apply {
            text = "Connecting…"
            setTextColor(Color.WHITE)
            textSize = 12f
            setPadding(24, 10, 24, 10)
            background = GradientDrawable().apply {
                setColor(0x99000000.toInt())
                cornerRadius = 32f
            }
        }
        addView(statusBadge, LayoutParams(LayoutParams.WRAP_CONTENT, LayoutParams.WRAP_CONTENT, Gravity.TOP or Gravity.START).apply {
            topMargin = 24
            leftMargin = 24
        })

        exitBtn.apply {
            text = "Panel"
            setTextColor(Color.WHITE)
            textSize = 12f
            setPadding(28, 12, 28, 12)
            background = GradientDrawable().apply {
                setColor(0xAA1E293B.toInt())
                cornerRadius = 32f
            }
            setOnClickListener { onExitToPanel() }
        }
        addView(exitBtn, LayoutParams(LayoutParams.WRAP_CONTENT, LayoutParams.WRAP_CONTENT, Gravity.TOP or Gravity.END).apply {
            topMargin = 24
            rightMargin = 24
        })

        surfaceView.setOnTouchListener { v, ev ->
            if (v.width <= 0 || v.height <= 0) return@setOnTouchListener false
            val nx = (ev.x / v.width.toFloat()).coerceIn(0f, 1f).toDouble()
            val ny = (ev.y / v.height.toFloat()).coerceIn(0f, 1f).toDouble()
            val type = when (ev.actionMasked) {
                MotionEvent.ACTION_DOWN -> "down"
                MotionEvent.ACTION_MOVE -> "move"
                MotionEvent.ACTION_UP, MotionEvent.ACTION_CANCEL -> "up"
                else -> return@setOnTouchListener false
            }
            val msg = JSONObject()
                .put("type", type)
                .put("x", nx)
                .put("y", ny)
                .put("button", 1)
                .toString()
            sendQueue.offer(msg)
            true
        }
    }

    fun start(width: Int, height: Int) {
        if (width > 0 && height > 0) {
            streamWidth = width
            streamHeight = height
        }
        if (running.getAndSet(true)) return
        visibility = View.VISIBLE
        workerThread = Thread({ runLoop() }, "secondary-monitor").apply {
            isDaemon = true
            start()
        }
    }

    fun stop() {
        if (!running.getAndSet(false)) return
        try { activeSocket?.close() } catch (_: Exception) {}
        activeSocket = null
        workerThread?.interrupt()
        workerThread = null
        releaseCodec()
        sendQueue.clear()
        main.post { visibility = View.GONE }
    }

    override fun surfaceCreated(holder: SurfaceHolder) {
        surfaceReady = holder.surface
    }

    override fun surfaceChanged(holder: SurfaceHolder, format: Int, width: Int, height: Int) {
        surfaceReady = holder.surface
    }

    override fun surfaceDestroyed(holder: SurfaceHolder) {
        surfaceReady = null
        releaseCodec()
    }

    private fun setStatus(text: String, hideAfterMs: Long = 0) {
        main.post {
            statusBadge.text = text
            statusBadge.visibility = View.VISIBLE
            if (hideAfterMs > 0) {
                main.postDelayed({
                    if (running.get() && statusBadge.text == text) {
                        statusBadge.visibility = View.GONE
                    }
                }, hideAfterMs)
            }
        }
    }

    private fun runLoop() {
        while (running.get()) {
            var socket: SSLSocket? = null
            try {
                setStatus("Connecting…")
                val target = link.openMonitorSocket()
                if (target == null) {
                    setStatus("Waiting for PC…")
                    Thread.sleep(1500)
                    continue
                }
                socket = target.socket
                activeSocket = socket

                val input = BufferedInputStream(socket.inputStream, 65536)
                val output = BufferedOutputStream(socket.outputStream, 16384)
                performWebSocketHandshake(input, output, target)

                setStatus(if (target.viaUsb) "USB Extended Display" else "Wi-Fi Extended Display", hideAfterMs = 2500)
                sendQueue.clear()

                val writer = Thread({
                    try {
                        while (running.get() && !socket.isClosed) {
                            val msg = sendQueue.poll(250, TimeUnit.MILLISECONDS) ?: continue
                            writeWebSocketFrame(output, 0x1, msg.toByteArray(Charsets.UTF_8))
                            output.flush()
                        }
                    } catch (_: Exception) {}
                }, "monitor-input-tx").apply {
                    isDaemon = true
                    start()
                }

                readWebSocketLoop(input, output)
                writer.interrupt()
            } catch (_: InterruptedException) {
                break
            } catch (e: Exception) {
                Log.d("PhoneBox", "Monitor stream ended: ${e.message}")
                if (running.get()) {
                    try { Thread.sleep(1000) } catch (_: InterruptedException) { break }
                }
            } finally {
                try { socket?.close() } catch (_: Exception) {}
                activeSocket = null
                releaseCodec()
            }
        }
    }

    private fun performWebSocketHandshake(input: InputStream, output: OutputStream, target: AgentLink.MonitorSocket) {
        val keyBytes = ByteArray(16).also { rng.nextBytes(it) }
        val wsKey = Base64.encodeToString(keyBytes, Base64.NO_WRAP)
        val req = buildString {
            append("GET /api/monitor/stream HTTP/1.1\r\n")
            append("Host: ").append(target.hostHeader).append("\r\n")
            append("Upgrade: websocket\r\n")
            append("Connection: Upgrade\r\n")
            append("Sec-WebSocket-Key: ").append(wsKey).append("\r\n")
            append("Sec-WebSocket-Version: 13\r\n")
            append("Authorization: Bearer ").append(target.token).append("\r\n")
            append("X-PhoneBox-Device: ").append(target.deviceId).append("\r\n\r\n")
        }
        output.write(req.toByteArray(Charsets.US_ASCII))
        output.flush()

        val statusLine = readAsciiLine(input)
        if (!statusLine.contains("101")) {
            throw java.io.IOException("WebSocket upgrade failed: $statusLine")
        }
        while (true) {
            val line = readAsciiLine(input)
            if (line.isEmpty()) break
        }
    }

    private fun readWebSocketLoop(input: InputStream, output: OutputStream) {
        while (running.get()) {
            val b0 = input.read()
            if (b0 < 0) break
            val b1 = input.read()
            if (b1 < 0) break

            val opcode = b0 and 0x0F
            val masked = (b1 and 0x80) != 0
            var len = (b1 and 0x7F).toLong()
            if (len == 126L) {
                len = ((readByte(input) shl 8) or readByte(input)).toLong()
            } else if (len == 127L) {
                len = 0L
                for (i in 0 until 8) len = (len shl 8) or readByte(input).toLong()
            }
            if (len < 0 || len > 16 * 1024 * 1024) throw java.io.IOException("Frame too large: $len")

            val mask = if (masked) ByteArray(4).also { readFully(input, it) } else null
            val payload = ByteArray(len.toInt())
            readFully(input, payload)
            if (mask != null) {
                for (i in payload.indices) payload[i] = (payload[i].toInt() xor mask[i % 4].toInt()).toByte()
            }

            when (opcode) {
                0x1 -> handleTextFrame(String(payload, Charsets.UTF_8))
                0x2 -> handleNalUnit(payload)
                0x8 -> break
                0x9 -> {
                    writeWebSocketFrame(output, 0xA, payload)
                    output.flush()
                }
            }
        }
    }

    private fun handleTextFrame(text: String) {
        try {
            val json = JSONObject(text)
            if (json.optString("type") == "config") {
                val w = json.optInt("width", streamWidth)
                val h = json.optInt("height", streamHeight)
                if (w > 0 && h > 0) {
                    streamWidth = w
                    streamHeight = h
                }
            }
        } catch (_: Exception) {}
    }

    @Synchronized
    private fun handleNalUnit(nal: ByteArray) {
        val surface = surfaceReady ?: return
        val size = streamWidth to streamHeight
        if (codec == null || codecConfiguredFor != size) {
            releaseCodec()
            try {
                val format = MediaFormat.createVideoFormat(MediaFormat.MIMETYPE_VIDEO_AVC, streamWidth, streamHeight).apply {
                    if (android.os.Build.VERSION.SDK_INT >= 30) {
                        setInteger(MediaFormat.KEY_LOW_LATENCY, 1)
                    }
                }
                val mc = MediaCodec.createDecoderByType(MediaFormat.MIMETYPE_VIDEO_AVC)
                mc.configure(format, surface, null, 0)
                mc.start()
                codec = mc
                codecConfiguredFor = size
            } catch (e: Exception) {
                Log.e("PhoneBox", "MediaCodec init failed", e)
                return
            }
        }

        val mc = codec ?: return
        try {
            val info = MediaCodec.BufferInfo()
            var outIdx = mc.dequeueOutputBuffer(info, 0)
            while (outIdx >= 0) {
                mc.releaseOutputBuffer(outIdx, true)
                outIdx = mc.dequeueOutputBuffer(info, 0)
            }

            val inIdx = mc.dequeueInputBuffer(50_000)
            if (inIdx >= 0) {
                val buf = mc.getInputBuffer(inIdx)
                buf?.clear()
                buf?.put(nal)
                val isConfig = nal.size > 4 && ((nal[4].toInt() and 0x1F) == 7 || (nal[4].toInt() and 0x1F) == 8)
                val flags = if (isConfig) MediaCodec.BUFFER_FLAG_CODEC_CONFIG else 0
                mc.queueInputBuffer(inIdx, 0, nal.size, System.nanoTime() / 1000L, flags)
            }
            outIdx = mc.dequeueOutputBuffer(info, 0)
            while (outIdx >= 0) {
                mc.releaseOutputBuffer(outIdx, true)
                outIdx = mc.dequeueOutputBuffer(info, 0)
            }
        } catch (e: Exception) {
            Log.w("PhoneBox", "MediaCodec decode error: ${e.message}")
            releaseCodec()
        }
    }

    @Synchronized
    private fun releaseCodec() {
        try { codec?.stop() } catch (_: Exception) {}
        try { codec?.release() } catch (_: Exception) {}
        codec = null
        codecConfiguredFor = null
    }

    private fun writeWebSocketFrame(output: OutputStream, opcode: Int, payload: ByteArray) {
        output.write(0x80 or (opcode and 0x0F))
        val len = payload.size
        when {
            len <= 125 -> output.write(0x80 or len)
            len <= 65535 -> {
                output.write(0x80 or 126)
                output.write((len ushr 8) and 0xFF)
                output.write(len and 0xFF)
            }
            else -> {
                output.write(0x80 or 127)
                for (shift in 56 downTo 0 step 8) output.write(((len.toLong() ushr shift) and 0xFF).toInt())
            }
        }
        val mask = ByteArray(4).also { rng.nextBytes(it) }
        output.write(mask)
        val masked = ByteArray(payload.size)
        for (i in payload.indices) masked[i] = (payload[i].toInt() xor mask[i % 4].toInt()).toByte()
        output.write(masked)
    }

    private fun readAsciiLine(input: InputStream): String {
        val sb = StringBuilder()
        while (true) {
            val b = input.read()
            if (b < 0) throw EOFException()
            if (b == '\n'.code) break
            if (b != '\r'.code) sb.append(b.toChar())
        }
        return sb.toString()
    }

    private fun readByte(input: InputStream): Int {
        val b = input.read()
        if (b < 0) throw EOFException()
        return b
    }

    private fun readFully(input: InputStream, buf: ByteArray) {
        var off = 0
        while (off < buf.size) {
            val n = input.read(buf, off, buf.size - off)
            if (n < 0) throw EOFException()
            off += n
        }
    }
}
