package com.irontreads.tankwarfare.audio

import android.media.AudioAttributes
import android.media.AudioFormat
import android.media.AudioTrack
import com.irontreads.tankwarfare.core.ShellKind
import com.irontreads.tankwarfare.core.Vec2
import com.irontreads.tankwarfare.game.BattlefieldAudioListener
import kotlin.math.PI
import kotlin.math.exp
import kotlin.math.sin
import kotlin.random.Random

/**
 * Zero-dependency real-time PCM war audio mixer running on a dedicated AudioTrack.
 * - Continuously loops a pitch- and volume-modulated diesel engine rumble.
 * - Mixes up to 10 simultaneous battlefield SFX (AP/HE cannon fire, metallic ricochet clanks,
 *   cover crumbles, and single-pole low-pass filtered muffled distant explosions).
 */
class WarAudioEngine : BattlefieldAudioListener {

    private class Voice {
        @Volatile var active = false
        var clip: FloatArray = FloatArray(0)
        var cursor = 0f
        var pitch = 1f
        var volume = 1f
        var lpfAlpha = 1f // 1.0 = crisp close sound, ~0.12 = muffled distant boom
        var lpfPrev = 0f
    }

    private val sampleRate = 22050
    private val engineClip: FloatArray = synthClip(2.0f) { i, sr ->
        val t = i.toFloat() / sr
        val base = sin(2.0 * PI * 46.0 * t).toFloat() * 0.45f
        val harm = sin(2.0 * PI * 92.0 * t).toFloat() * 0.28f
        val chug = sin(2.0 * PI * 11.5 * t).toFloat() * 0.22f + 0.78f
        val rattle = detNoise(i) * 0.07f
        (base + harm + rattle) * chug * 0.42f
    }
    private val cannonApClip: FloatArray = synthClip(0.45f) { i, sr ->
        val t = i.toFloat() / sr
        val env = exp(-t * 14f)
        val punch = sin(2.0 * PI * (170.0 * exp(-t * 9.0) + 42.0) * t).toFloat() * 0.65f
        val crack = detNoise(i) * exp(-t * 28f) * 0.75f
        (punch + crack) * env
    }
    private val cannonHeClip: FloatArray = synthClip(0.70f) { i, sr ->
        val t = i.toFloat() / sr
        val env = exp(-t * 7.5f)
        val boom = sin(2.0 * PI * (115.0 * exp(-t * 5.0) + 32.0) * t).toFloat() * 0.78f
        val blast = detNoise(i) * exp(-t * 11f) * 0.62f
        (boom + blast) * env
    }
    private val ricochetClip: FloatArray = synthClip(0.42f) { i, sr ->
        val t = i.toFloat() / sr
        val env = exp(-t * 8.5f)
        val freq = 2400.0 * exp(-t * 5.2) + 520.0
        val ring = sin(2.0 * PI * freq * t).toFloat() * 0.58f +
            sin(2.0 * PI * freq * 1.48 * t).toFloat() * 0.28f
        val clank = detNoise(i) * exp(-t * 55f) * 0.48f
        (ring + clank) * env
    }
    private val explosionClip: FloatArray = synthClip(1.0f) { i, sr ->
        val t = i.toFloat() / sr
        val env = exp(-t * 4.2f)
        val sub = sin(2.0 * PI * (75.0 * exp(-t * 3.5) + 26.0) * t).toFloat() * 0.65f
        val roar = (detNoise(i) + detNoise(i + 1)) * 0.44f
        (sub + roar) * env
    }
    private val crumbleClip: FloatArray = synthClip(0.55f) { i, sr ->
        val t = i.toFloat() / sr
        val env = exp(-t * 8.0f)
        val grains = kotlin.math.abs(sin(2.0 * PI * 22.0 * t).toFloat()) * detNoise(i) * 0.85f
        val thud = sin(2.0 * PI * 95.0 * t).toFloat() * exp(-t * 18f) * 0.45f
        (grains + thud) * env
    }

    private val voices = Array(10) { Voice() }
    private var nextVoiceIdx = 0

    @Volatile private var running = false
    @Volatile private var engineEnabled = false
    @Volatile private var engineTargetPitch = 0.82f
    @Volatile private var engineTargetVolume = 0.22f
    @Volatile private var listenerX = 0f
    @Volatile private var listenerY = 0f

    private var mixerThread: Thread? = null
    private var audioTrack: AudioTrack? = null

    fun start() {
        if (running) return
        running = true
        try {
            val minBuf = AudioTrack.getMinBufferSize(
                sampleRate,
                AudioFormat.CHANNEL_OUT_MONO,
                AudioFormat.ENCODING_PCM_16BIT
            ).coerceAtLeast(2048)

            val track = AudioTrack.Builder()
                .setAudioAttributes(
                    AudioAttributes.Builder()
                        .setUsage(AudioAttributes.USAGE_GAME)
                        .setContentType(AudioAttributes.CONTENT_TYPE_SONIFICATION)
                        .build()
                )
                .setAudioFormat(
                    AudioFormat.Builder()
                        .setEncoding(AudioFormat.ENCODING_PCM_16BIT)
                        .setSampleRate(sampleRate)
                        .setChannelMask(AudioFormat.CHANNEL_OUT_MONO)
                        .build()
                )
                .setBufferSizeInBytes(minBuf * 2)
                .setTransferMode(AudioTrack.MODE_STREAM)
                .build()

            audioTrack = track
            track.play()

            val thread = Thread({ runMixerLoop(track) }, "IronTreadsAudioMixer")
            thread.priority = Thread.MAX_PRIORITY
            thread.start()
            mixerThread = thread
        } catch (_: Throwable) {
            running = false
        }
    }

    fun stop() {
        running = false
        engineEnabled = false
        try {
            mixerThread?.join(250)
        } catch (_: InterruptedException) {
        }
        mixerThread = null
        try {
            audioTrack?.pause()
            audioTrack?.flush()
            audioTrack?.release()
        } catch (_: Throwable) {
        }
        audioTrack = null
    }

    fun updateListenerAndEngine(cameraPos: Vec2, activeInBattle: Boolean, speedNorm: Float, turnNorm: Float) {
        listenerX = cameraPos.x
        listenerY = cameraPos.y
        engineEnabled = activeInBattle
        val load = kotlin.math.max(speedNorm, turnNorm * 0.55f).coerceIn(0f, 1f)
        engineTargetPitch = 0.80f + 0.72f * load
        engineTargetVolume = 0.22f + 0.34f * load
    }

    override fun onCannonFired(shellKind: ShellKind, worldPos: Vec2, isPlayer: Boolean) {
        val clip = if (shellKind == ShellKind.HIGH_EXPLOSIVE) cannonHeClip else cannonApClip
        val vol = if (isPlayer) 0.78f else 0.58f
        triggerVoice(clip, worldPos, vol, 0.94f + Random.nextFloat() * 0.12f, applyMuffle = true)
    }

    override fun onRicochet(worldPos: Vec2) {
        triggerVoice(ricochetClip, worldPos, 0.75f, 0.88f + Random.nextFloat() * 0.32f, applyMuffle = false)
    }

    override fun onExplosion(worldPos: Vec2, isMajor: Boolean) {
        val vol = if (isMajor) 0.88f else 0.48f
        val pitch = if (isMajor) 0.84f + Random.nextFloat() * 0.14f else 1.02f + Random.nextFloat() * 0.14f
        triggerVoice(explosionClip, worldPos, vol, pitch, applyMuffle = true)
    }

    override fun onCoverCrumble(worldPos: Vec2, destroyed: Boolean) {
        triggerVoice(crumbleClip, worldPos, if (destroyed) 0.72f else 0.44f, 0.90f + Random.nextFloat() * 0.22f, applyMuffle = true)
    }

    private fun triggerVoice(clip: FloatArray, worldPos: Vec2, baseVol: Float, pitch: Float, applyMuffle: Boolean) {
        val dx = worldPos.x - listenerX
        val dy = worldPos.y - listenerY
        val dist = kotlin.math.sqrt(dx * dx + dy * dy)
        val distT = ((dist - 10f) / 36f).coerceIn(0f, 1f)
        val attenVol = baseVol * (1f - 0.76f * distT)
        if (attenVol < 0.03f) return

        // Low-pass filter alpha drops at long distance so faraway explosions sound authentically muffled
        val lpfAlpha = if (applyMuffle) (1.0f - 0.86f * distT).coerceIn(0.12f, 1.0f) else 1.0f

        synchronized(voices) {
            val v = voices[nextVoiceIdx]
            nextVoiceIdx = (nextVoiceIdx + 1) % voices.size
            v.clip = clip
            v.cursor = 0f
            v.pitch = pitch
            v.volume = attenVol
            v.lpfAlpha = lpfAlpha
            v.lpfPrev = 0f
            v.active = true
        }
    }

    private fun runMixerLoop(track: AudioTrack) {
        val chunkFrames = 512
        val pcmBuffer = ShortArray(chunkFrames)
        var engineCursor = 0f
        var smoothPitch = 0.82f
        var smoothVol = 0f

        while (running) {
            val engLen = engineClip.size.toFloat()
            val targetVol = if (engineEnabled) engineTargetVolume else 0f
            val targetPitch = engineTargetPitch

            for (s in 0 until chunkFrames) {
                smoothPitch += (targetPitch - smoothPitch) * 0.002f
                smoothVol += (targetVol - smoothVol) * 0.002f

                var mix = 0f
                if (smoothVol > 0.002f) {
                    val idx = engineCursor.toInt() % engineClip.size
                    mix += engineClip[idx] * smoothVol
                    engineCursor += smoothPitch
                    if (engineCursor >= engLen) engineCursor -= engLen
                }

                for (v in voices) {
                    if (!v.active) continue
                    val idx = v.cursor.toInt()
                    if (idx >= v.clip.size) {
                        v.active = false
                        continue
                    }
                    val raw = v.clip[idx]
                    val filtered = v.lpfPrev + v.lpfAlpha * (raw - v.lpfPrev)
                    v.lpfPrev = filtered
                    mix += filtered * v.volume
                    v.cursor += v.pitch
                }

                // Soft-clip limiter prevents distortion during intense firefights
                val limited = (mix / (1f + kotlin.math.abs(mix) * 0.35f)).coerceIn(-0.98f, 0.98f)
                pcmBuffer[s] = (limited * Short.MAX_VALUE).toInt().toShort()
            }

            try {
                track.write(pcmBuffer, 0, chunkFrames)
            } catch (_: Throwable) {
                break
            }
        }
    }

    private fun synthClip(durationSec: Float, gen: (Int, Int) -> Float): FloatArray {
        val count = (sampleRate * durationSec).toInt().coerceAtLeast(256)
        return FloatArray(count) { i -> gen(i, sampleRate).coerceIn(-1f, 1f) }
    }

    private fun detNoise(seed: Int): Float {
        val n = (seed * 1103515245 + 12345) and 0x7fffffff
        return (n.toFloat() / 0x3fffffff.toFloat()) - 1f
    }
}
