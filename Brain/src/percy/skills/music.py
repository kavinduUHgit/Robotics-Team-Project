"""Music (F37) and dancing to it (F36).

Plays WAV files from `music.dir` on the brain's speaker (on the real robot the brain runs on the Pi, so that is the
robot's speaker). Beats come from a small numpy beat tracker (spectral-flux onsets → autocorrelation tempo → beat
phase); each beat triggers a dance step on the robot. (librosa would add numba/llvmlite; this keeps installs light.)
"""

from __future__ import annotations

import asyncio
import random
import time
import wave
from pathlib import Path
from typing import Any, Literal

import numpy as np
from pydantic import BaseModel, Field

from percy.skills.base import Skill, Tool

DANCE = ["dance_step_a", "dance_step_b", "dance_step_c", "dance_step_d"]


def load_wav(path: Path) -> tuple[np.ndarray, int]:
    with wave.open(str(path), "rb") as w:
        rate, ch, width, n = w.getframerate(), w.getnchannels(), w.getsampwidth(), w.getnframes()
        raw = w.readframes(n)
    if width != 2:
        raise ValueError("16-bit WAV only")
    a = np.frombuffer(raw, "<i2").astype(np.float32) / 32768.0
    return (a.reshape(-1, ch).mean(axis=1) if ch > 1 else a), rate


def beats(x: np.ndarray, rate: int, bpm_range: tuple[float, float] = (70.0, 180.0)) -> tuple[float, np.ndarray]:
    """Tempo (BPM) and beat times (s)."""
    hop, n = 512, 2048
    if len(x) < n * 4:
        return 0.0, np.zeros(0)
    frames = np.lib.stride_tricks.sliding_window_view(x, n)[::hop] * np.hanning(n)
    mag = np.log1p(np.abs(np.fft.rfft(frames, axis=1)))
    flux = np.maximum(0.0, np.diff(mag, axis=0)).sum(axis=1)
    flux = (flux - flux.mean()) / (flux.std() + 1e-9)
    fps = rate / hop
    ac = np.correlate(flux, flux, mode="full")[len(flux) - 1 :]
    lags = np.arange(len(ac))
    lo, hi = int(fps * 60 / bpm_range[1]), int(fps * 60 / bpm_range[0])
    weight = np.exp(-0.5 * (np.log2((60 * fps / np.maximum(lags[lo:hi], 1)) / 120.0) / 0.9) ** 2)  # prefer ~120 BPM
    period = lo + int(np.argmax(ac[lo:hi] * weight))
    phase = int(np.argmax([flux[p::period].sum() for p in range(period)]))
    t = (np.arange(phase, len(flux), period) + 1) / fps
    return 60.0 * fps / period, t


class PlayMusic(BaseModel):
    query: str = Field("", description="song name or mood; empty = anything")
    dance: bool = Field(False, description="also dance to the beat")


class MusicControl(BaseModel):
    action: Literal["pause", "resume", "stop", "volume_up", "volume_down"]


class MusicSkill(Skill):
    name = "music"

    def __init__(self) -> None:
        super().__init__()
        self.volume = 0.7
        self.playing: str | None = None
        self._audio: np.ndarray | None = None
        self._rate = 0
        self._pos = 0
        self._stream: Any = None
        self._paused = False
        self._dance_task: asyncio.Task[None] | None = None
        self._beats: np.ndarray = np.zeros(0)
        self._t0 = 0.0

    def tools(self) -> list[Tool]:
        return [
            Tool(
                "play_music",
                "Play music from the music folder (optionally dance)",
                PlayMusic,
                self.play,
                ["play some music", "play something relaxing", "dance to a song"],
            ),
            Tool(
                "music_control",
                "Pause, resume, stop or change music volume",
                MusicControl,
                self.control,
                ["pause the music", "turn it up", "stop the song"],
            ),
        ]

    def library(self) -> list[Path]:
        d = Path(self.p.cfg.music.dir)
        d = d if d.is_absolute() else self.p.cfg.data_dir.parent / d
        return sorted(d.glob("*.wav")) if d.exists() else []

    async def play(self, a: PlayMusic) -> str:
        songs = self.library()
        if not songs:
            return "error: no WAV files in the music folder (Brain/data/music)"
        q = a.query.lower().strip()
        pick = next((s for s in songs if q and q in s.stem.lower()), random.choice(songs))
        audio, rate = await asyncio.to_thread(load_wav, pick)
        await self.control(MusicControl(action="stop"))
        self._audio, self._rate, self._pos, self._paused, self.playing = audio, rate, 0, False, pick.stem
        try:
            import sounddevice as sd

            self._stream = sd.OutputStream(samplerate=rate, channels=1, dtype="float32", callback=self._cb)
            self._stream.start()
        except Exception as e:
            return f"error: no audio output ({e})"
        self._t0 = time.monotonic()
        if a.dance:
            bpm, self._beats = await asyncio.to_thread(beats, audio, rate)
            self._dance_task = asyncio.create_task(self._dance())
            return f"ok: playing {pick.stem} and dancing at {bpm:.0f} BPM"
        return f"ok: playing {pick.stem}"

    def _cb(self, out: np.ndarray, frames: int, t: Any, status: Any) -> None:
        if self._audio is None or self._paused:
            out[:] = 0
            return
        chunk = self._audio[self._pos : self._pos + frames] * self.volume
        out[: len(chunk), 0] = chunk
        out[len(chunk) :, 0] = 0
        self._pos += frames

    async def _dance(self) -> None:
        i = 0
        for bt in self._beats:
            wait = self._t0 + bt - time.monotonic()
            if wait > 0:
                await asyncio.sleep(wait)
            if self._audio is None:
                return
            if self._paused:
                continue
            if i % 2 == 0:  # every other beat: steps are ~0.5 s long
                await self.p.hal.request_action("play_clip", {"name": DANCE[(i // 2) % 4]}, priority=55, source="skill")
            i += 1

    async def control(self, a: MusicControl) -> str:
        if a.action == "stop":
            if self._stream is not None:
                self._stream.stop()
                self._stream.close()
            self._stream, self._audio, self.playing = None, None, None
            if self._dance_task:
                self._dance_task.cancel()
            return "ok: stopped"
        if self._audio is None:
            return "nothing is playing"
        if a.action == "pause":
            self._paused = True
        elif a.action == "resume":
            self._paused = False
        elif a.action == "volume_up":
            self.volume = min(1.0, self.volume + 0.15)
        elif a.action == "volume_down":
            self.volume = max(0.05, self.volume - 0.15)
        return f"ok: {a.action.replace('_', ' ')}"

    async def tick(self, now: float) -> None:
        if self._audio is not None and self._pos >= len(self._audio):
            await self.control(MusicControl(action="stop"))
