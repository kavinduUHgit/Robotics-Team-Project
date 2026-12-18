"""VoiceModule (spec 13): mic → wake word / push-to-talk → VAD → STT → dialogue → TTS → robot speaker.

States: idle (wake word armed) → listening (gate open, LED purple breathe, `listen_start`, look toward the DoA)
→ thinking (STT) → speaking (half-duplex gate) → follow-up (5 s, LED dim purple, no wake word needed) → idle.
Mute stops capture entirely (LED red, MUTED caption). Whisper mode (22:00–07:00 or "speak quietly"): volume 40 %,
shorter replies. Raw audio stays in memory; nothing is stored unless `debug.record_audio`.
"""

from __future__ import annotations

import asyncio
import contextlib
import secrets
import time
import wave
from datetime import datetime
from typing import TYPE_CHECKING, Any

import numpy as np
import structlog

from percy.audio.aec import HalfDuplexGate
from percy.audio.mic import RATE, MicSource, RingBuffer, level_db
from percy.audio.stt import Stt
from percy.audio.tts import Tts, split_sentences, to_wav
from percy.audio.vad import Segmenter, make_vad
from percy.metrics.latency import Trace
from percy.protocol import models as m

if TYPE_CHECKING:
    from percy.app import Percy

_log = structlog.get_logger("voice")
PURPLE, DIM_PURPLE, RED = "#9b4dff", "#4a2580", "#ff2020"


class VoiceModule:
    name = "voice"

    def __init__(self) -> None:
        self.percy: Percy | None = None
        self.state = "idle"
        self.muted = False
        self.whisper_forced = False
        self.followup_until = 0.0
        self.ptt = False
        self.level_db = 0.0
        self._ptt_frames: list[np.ndarray] = []
        self._tasks: list[asyncio.Task[None]] = []
        self._speak_q: asyncio.Queue[dict[str, Any]] = asyncio.Queue()
        self._speak_done: asyncio.Event = asyncio.Event()
        self._utt: str | None = None
        self._trace: Trace | None = None
        self.mic: MicSource | None = None
        self.wake: Any = None
        self.stt: Stt | None = None
        self.tts: Tts | None = None

    # ------------------------------------------------------------------ lifecycle
    async def start(self, percy: Percy) -> None:
        self.percy = percy
        percy.voice = self
        cfg = percy.cfg
        pi = cfg.profile == "pi_realistic" or bool(getattr(cfg.audio, "pi_realistic", False))
        self.stt = Stt(cfg.audio.stt, cfg.audio.stt_model, cfg.models_dir, pi_realistic=pi) if cfg.audio.stt != "off" else None
        percy.modules.set("stt", "available" if self.stt and self.stt.available else "off", self.stt.backend if self.stt else "disabled")
        self.tts = Tts(cfg.audio.tts, cfg.audio.tts_voice, cfg.models_dir) if cfg.audio.tts != "off" else None
        tts_state = "off" if not (self.tts and self.tts.available) else "available" if self.tts.backend == "piper" else "degraded"
        percy.modules.set("tts", tts_state, self.tts.backend if self.tts else "disabled")
        self.vad = make_vad(cfg.models_dir)
        self.seg = Segmenter()
        self.ring = RingBuffer(10.0)
        self.gate = HalfDuplexGate()
        if cfg.privacy.mic and self.stt is not None:
            try:
                from percy.audio.wakeword import WakeWord

                self.wake = WakeWord(cfg.models_dir, cfg.audio.wakeword, cfg.audio.wake_threshold)
                percy.modules.set("wakeword", "available" if self.wake.label != "hey_jarvis" else "degraded", self.wake.label)
            except Exception as e:
                percy.modules.set("wakeword", "off", f"push-to-talk only ({str(e)[:80]})")
            try:
                self.mic = MicSource(cfg.audio.input_device)
                self.mic.start()
                percy.modules.set("mic", "available", f"vad={self.vad.name}")
            except Exception as e:
                self.mic = None
                percy.modules.set("mic", "off", f"no microphone: {str(e)[:80]} (type to percy instead)")
        else:
            percy.modules.set("mic", "off", "privacy or STT off")
        bus = percy.bus
        bus.on("dialogue.reply", self.on_reply)
        bus.on("dialogue.done", lambda d: self._finish_trace())
        bus.on("ui.input", self.on_ui_input)
        bus.on("voice.control", self.on_control)
        bus.on("robot.speak_state", self.on_speak_state)
        if self.mic is not None:
            self._tasks.append(asyncio.create_task(self._audio_loop()))
        self._tasks.append(asyncio.create_task(self._speak_loop()))

    async def stop(self) -> None:
        for t in self._tasks:
            t.cancel()
        if self.mic:
            self.mic.stop()

    # ------------------------------------------------------------------ inputs
    async def on_ui_input(self, u: m.UiInput) -> None:
        if u.panel != "voice":
            return
        if u.value == "ptt_down" and not self.muted:
            self.ptt, self._ptt_frames = True, []
            await self._begin_listening(Trace(kind="ptt"))
        elif u.value == "ptt_up" and self.ptt:
            self.ptt = False
            audio = np.concatenate(self._ptt_frames) if self._ptt_frames else np.zeros(0, np.float32)
            self._ptt_frames = []
            await self._utterance(audio)
        elif u.value in ("mute", "unmute"):
            await self.on_control(u.value)

    async def web_utterance(self, audio: np.ndarray) -> dict[str, Any]:
        """Push-to-talk from the web panel (a laptop or phone browser): the same path as the robot mic from STT on.

        The audio is transcribed locally and dropped (written only with `debug.record_audio: true`, like the robot mic).
        """
        assert self.percy is not None
        if self.stt is None or not self.stt.available:
            return {"error": "speech recognition is off on this brain: type instead"}
        if self.muted or not self.percy.cfg.privacy.mic:
            return {"error": "the microphone is off (privacy)"}
        await self._begin_listening(Trace(kind="web"))
        text = await self._utterance(audio)
        return {"text": text or ""}

    async def robot_ptt(self, down: bool) -> None:
        """Push-to-talk on the robot's own microphone, held from the web panel (phones without browser mic access)."""
        await self.on_ui_input(m.UiInput(kind="button", panel="voice", value="ptt_down" if down else "ptt_up"))

    async def on_control(self, c: str) -> None:
        assert self.percy is not None
        hal = self.percy.hal
        if c == "mute":
            self.muted = True
            if self.mic:
                self.mic.muted = True
            self.ring.clear()
            self.seg.reset()
            self.state = "idle"
            await hal.led("solid", RED, brightness=0.25)
            await hal.face("overlay", name="mic_off", seconds=3.0)
            await hal.face("caption", text="MUTED", seconds=3.0)
            self.percy.modules.set("mic", "off", "muted")
        elif c == "unmute":
            self.muted = False
            if self.mic:
                self.mic.muted = False
                self.percy.modules.set("mic", "available", f"vad={self.vad.name}")
            await hal.led("off")
        elif c == "whisper_on":
            self.whisper_forced = True
            await hal.send("config.set", m.ConfigSet(key="volume", value=0.4))
        elif c == "whisper_off":
            self.whisper_forced = False
            await hal.send("config.set", m.ConfigSet(key="volume", value=1.0))
        elif c == "cancel":
            await self._stop_speaking()

    @property
    def whisper_mode(self) -> bool:
        h = datetime.now().hour
        return self.whisper_forced or h >= 22 or h < 7

    # ------------------------------------------------------------------ audio loop
    async def _audio_loop(self) -> None:
        assert self.mic is not None
        while True:
            frame = await self.mic.queue.get()
            self.ring.push(frame)
            self.level_db = level_db(frame)
            if self.muted:
                continue
            if self.ptt:
                self._ptt_frames.append(frame)
                continue
            if self.gate.closed:
                # Robot is talking: only an energy-normalised wake word may interrupt (half duplex).
                if self.wake is not None and await asyncio.to_thread(self.wake.push, self.gate.wake_channel(frame)):
                    await self._stop_speaking()
                    await self._begin_listening(Trace(kind="barge_in"))
                continue
            now = time.monotonic()
            listening = self.state == "listening" or now < self.followup_until
            if not listening:
                if self.wake is not None and await asyncio.to_thread(self.wake.push, frame):
                    tr = Trace(kind="voice")
                    tr.mark("wake")
                    await self._begin_listening(tr)
                continue
            if self.state != "listening":
                await self._begin_listening(Trace(kind="followup"))
            utt = self.seg.push(frame, self.vad.prob(frame), now)
            if utt is not None:
                if self._trace:
                    self._trace.mark("vad_end")
                await self._utterance(utt.audio)

    async def _begin_listening(self, trace: Trace) -> None:
        assert self.percy is not None
        self.state = "listening"
        self._trace = trace
        self.seg.reset()
        hal = self.percy.hal
        await hal.face("clip", name="listen_start")
        await hal.led("breathe", PURPLE, speed=1.5)
        t = hal.telemetry
        if t is not None and t.user.doa:
            best = max(t.user.doa, key=lambda d: d.conf)
            await hal.request_action("look_at", {"pan_deg": best.az, "tilt_deg": 8.0, "seconds": 4.0}, priority=60, source="voice")
        await self.percy.bus.publish("voice.state", "listening")

    async def _utterance(self, audio: np.ndarray) -> str | None:
        assert self.percy is not None and self.stt is not None
        hal = self.percy.hal
        self.state = "thinking"
        self.followup_until = 0.0
        await hal.face("clip", name="listen_end")
        await hal.led("breathe", DIM_PURPLE, speed=0.8)
        if len(audio) < RATE * 0.25:
            self.state = "idle"
            await hal.led("off")
            return None
        self._record(audio)
        await hal.face("clip", name="think_loop")
        tr = await self.stt.transcribe(audio)
        if self._trace:
            self._trace.mark("stt")
            self._trace.info.update(text=tr.text, stt_backend=tr.backend, stt_ms=round(tr.latency_ms), speech_s=round(tr.duration_s, 2))
        _log.info("stt", text=tr.text, conf=round(tr.confidence, 2), ms=round(tr.latency_ms))
        await self.percy.bus.publish("audio.transcript_meta", {"text": tr.text, "confidence": tr.confidence, "ms": tr.latency_ms})
        if not tr.text or tr.confidence < 0.2:
            self.state = "idle"
            await hal.face("clip", name="confused_repeat")
            await hal.led("off")
            self._finish_trace()
            return None
        await self.percy.bus.publish(
            "audio.transcript", {"text": tr.text, "source": "voice", "trace": self._trace, "whisper": self.whisper_mode}
        )
        return tr.text

    def _record(self, audio: np.ndarray) -> None:
        """Debug only (`debug.record_audio: true`): keep the utterance in data/recordings/."""
        assert self.percy is not None
        if not self.percy.cfg.debug.record_audio:
            return
        d = self.percy.cfg.data_dir / "recordings"
        d.mkdir(parents=True, exist_ok=True)
        with wave.open(str(d / f"{time.strftime('%Y%m%d-%H%M%S')}.wav"), "wb") as w:
            w.setnchannels(1)
            w.setsampwidth(2)
            w.setframerate(RATE)
            w.writeframes((np.clip(audio, -1, 1) * 32767).astype("<i2").tobytes())

    # ------------------------------------------------------------------ speaking
    async def on_reply(self, r: dict[str, Any]) -> None:
        await self._speak_q.put(r)

    async def on_speak_state(self, s: m.SpeakState) -> None:
        if s.utterance_id != self._utt:
            return
        if s.state == "started" and self._trace is not None:
            self._trace.mark("unity_playback")
        if s.state in ("finished", "interrupted"):
            self._speak_done.set()

    async def _speak_loop(self) -> None:
        while True:
            r = await self._speak_q.get()
            with contextlib.suppress(Exception):
                await self._speak(r)

    async def _speak(self, r: dict[str, Any]) -> None:
        assert self.percy is not None
        hal = self.percy.hal
        text, emotion = str(r.get("text", "")), str(r.get("emotion", "neutral"))
        trace: Trace | None = r.get("trace") or self._trace
        self._trace = trace
        await self.percy.bus.publish("voice.say", {"text": text})
        if self.tts is None or not self.tts.available or not hal.connected:
            await hal.face("caption", text=text[:60], seconds=min(8.0, 1.0 + len(text) / 12))
            self._after_speaking()
            return
        self.state = "speaking"
        self.gate.robot_speaking(True)
        await hal.led("off")
        sentences = split_sentences(text)
        nxt: asyncio.Task[tuple[np.ndarray, int]] | None = asyncio.create_task(self.tts.synth(sentences[0])) if sentences else None
        for i, _ in enumerate(sentences):
            assert nxt is not None
            audio, rate = await nxt
            nxt = asyncio.create_task(self.tts.synth(sentences[i + 1])) if i + 1 < len(sentences) else None
            if trace is not None and i == 0:
                trace.mark("tts_first_audio")
            if i == 0 and r.get("gesture"):
                # Body language timed with the start of this sentence (F4: nod/shake on yes/no).
                await hal.request_action("play_clip", {"name": r["gesture"]}, priority=60, source="llm")
            self._utt = "utt-" + secrets.token_hex(3)
            self._speak_done.clear()
            await hal.speak(self._utt, sentences[i], to_wav(audio, rate), emotion=emotion if i == 0 else "neutral", sample_rate=rate)
            with contextlib.suppress(TimeoutError):
                await asyncio.wait_for(self._speak_done.wait(), timeout=len(audio) / rate + 3.0)
            if self.state != "speaking":  # interrupted
                if nxt:
                    nxt.cancel()
                break
        self.gate.robot_speaking(False)
        self._after_speaking()

    def _after_speaking(self) -> None:
        self.state = "idle"
        self.followup_until = time.monotonic() + 5.0
        if self.percy is not None and not self.muted:
            asyncio.create_task(self.percy.hal.led("breathe", DIM_PURPLE, speed=0.6, seconds=5.0))
        self._finish_trace()

    async def _stop_speaking(self) -> None:
        if self.state == "speaking" and self.percy is not None:
            self.state = "idle"
            await self.percy.hal.send("speak.stop", m.SpeakStop(utterance_id=self._utt))
            self._speak_done.set()
            self.gate.robot_speaking(False)

    def _finish_trace(self) -> None:
        if self._trace is not None and self.percy is not None:
            d = self.percy.latency.finish(self._trace)
            self.percy.bus.publish_nowait("metrics.trace", d)
            self._trace = None
