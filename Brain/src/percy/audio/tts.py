"""Text-to-speech (spec 13): Piper (British voice, models/piper/<voice>.onnx), fallback macOS `say`, or off.

Output: mono float32 + sample rate, passed through the robot voice effect and sent to the robot as WAV (PCM16).
Sentences are synthesised one at a time so the first audio starts early (sentence streaming).
"""

from __future__ import annotations

import asyncio
import io
import re
import shutil
import subprocess
import tempfile
import wave
from pathlib import Path
from typing import Any

import numpy as np
import structlog

from percy.audio.voicefx import robot_voice

_log = structlog.get_logger("tts")
_SENT = re.compile(r"(?<=[.!?])\s+")


def split_sentences(text: str, max_len: int = 220) -> list[str]:
    parts = [p.strip() for p in _SENT.split(text.strip()) if p.strip()]
    out: list[str] = []
    for p in parts:
        while len(p) > max_len:
            cut = p.rfind(",", 0, max_len)
            cut = cut if cut > 40 else max_len
            out.append(p[: cut + 1].strip())
            p = p[cut + 1 :].strip()
        if p:
            out.append(p)
    return out


def to_wav(audio: np.ndarray, rate: int) -> bytes:
    pcm = (np.clip(audio, -1.0, 1.0) * 32767).astype("<i2").tobytes()
    buf = io.BytesIO()
    with wave.open(buf, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(rate)
        w.writeframes(pcm)
    return buf.getvalue()


def from_wav(data: bytes) -> tuple[np.ndarray, int]:
    with wave.open(io.BytesIO(data), "rb") as w:
        rate, n, ch, width = w.getframerate(), w.getnframes(), w.getnchannels(), w.getsampwidth()
        raw = w.readframes(n)
    if width != 2:
        raise ValueError("16-bit WAV only")
    a = np.frombuffer(raw, "<i2").astype(np.float32) / 32768.0
    return (a.reshape(-1, ch).mean(axis=1) if ch > 1 else a), rate


class Tts:
    def __init__(self, backend: str = "auto", voice: str = "en_GB-alba-medium", models_dir: Path | None = None,
                 fx: bool = True) -> None:
        self.voice_name, self.fx = voice, fx
        self.backend = "off"
        self._voice: Any = None
        order = ["piper", "say"] if backend == "auto" else [backend]
        for b in order:
            try:
                if b == "piper":
                    from piper import PiperVoice

                    model = (models_dir or Path("models")) / "piper" / f"{voice}.onnx"
                    if not model.exists():
                        raise FileNotFoundError(f"{model} (run `percy models`)")
                    self._voice = PiperVoice.load(model)
                elif b == "say":
                    if shutil.which("say") is None:
                        raise FileNotFoundError("say")
                else:
                    continue
                self.backend = b
                break
            except Exception as e:
                _log.info("tts.backend_unavailable", backend=b, error=str(e)[:120])

    @property
    def available(self) -> bool:
        return self.backend != "off"

    def _synth(self, text: str) -> tuple[np.ndarray, int]:
        if self.backend == "piper":
            chunks = list(self._voice.synthesize(text))
            rate = chunks[0].sample_rate if chunks else 22050
            audio = np.concatenate([c.audio_float_array for c in chunks]) if chunks else np.zeros(0, np.float32)
        else:
            with tempfile.TemporaryDirectory() as d:  # transient TTS output, deleted at once (not user audio)
                out = Path(d) / "s.wav"
                subprocess.run(["say", "-v", "Daniel", "-o", str(out), "--data-format=LEI16@22050", text],
                               check=True, capture_output=True, timeout=30)
                audio, rate = from_wav(out.read_bytes())
        if self.fx:
            audio = robot_voice(audio, rate)
        return audio.astype(np.float32), rate

    async def synth(self, text: str) -> tuple[np.ndarray, int]:
        return await asyncio.to_thread(self._synth, text)
