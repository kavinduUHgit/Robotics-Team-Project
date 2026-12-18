"""Microphone capture: 16 kHz mono, 20 ms frames, a 10 s ring buffer, level in dB.

Audio lives only in memory. Nothing is written to disk unless `debug.record_audio` is true (privacy rule).
"""

from __future__ import annotations

import asyncio
import math
from collections import deque
from typing import Any

import numpy as np
import structlog

_log = structlog.get_logger("mic")

RATE = 16000
FRAME = 320  # 20 ms


def level_db(frame: np.ndarray) -> float:
    """Approximate SPL (dB) of a float32 frame: dBFS + 94 offset calibrated for a typical laptop mic."""
    rms = float(np.sqrt(np.mean(np.square(frame), dtype=np.float64)) + 1e-9)
    return 20.0 * math.log10(rms) + 94.0


class RingBuffer:
    """Last N seconds of audio (float32)."""

    def __init__(self, seconds: float = 10.0, rate: int = RATE) -> None:
        self._frames: deque[np.ndarray] = deque(maxlen=int(seconds * rate / FRAME))

    def push(self, frame: np.ndarray) -> None:
        self._frames.append(frame)

    def last(self, seconds: float) -> np.ndarray:
        n = int(seconds * RATE / FRAME)
        frames = list(self._frames)[-n:]
        return np.concatenate(frames) if frames else np.zeros(0, np.float32)

    def clear(self) -> None:
        self._frames.clear()


class MicSource:
    """sounddevice input stream → asyncio queue of 20 ms float32 frames."""

    def __init__(self, device: str | int | None = None, rate: int = RATE) -> None:
        self.device, self.rate = device, rate
        self.queue: asyncio.Queue[np.ndarray] = asyncio.Queue(maxsize=500)
        self.muted = False
        self.level = 0.0
        self._stream: Any = None
        self._loop: asyncio.AbstractEventLoop | None = None

    def start(self) -> None:
        import sounddevice as sd  # optional dependency

        self._loop = asyncio.get_running_loop()
        self._stream = sd.InputStream(samplerate=self.rate, channels=1, dtype="float32", blocksize=FRAME,
                                      device=self.device, callback=self._callback)
        self._stream.start()
        _log.info("mic.started", device=str(self._stream.device), rate=self.rate)

    def _callback(self, data: np.ndarray, frames: int, time: Any, status: Any) -> None:
        if self.muted or self._loop is None:
            return
        frame = data[:, 0].copy()
        self._loop.call_soon_threadsafe(self._put, frame)

    def _put(self, frame: np.ndarray) -> None:
        if self.queue.full():
            self.queue.get_nowait()
        self.queue.put_nowait(frame)

    def stop(self) -> None:
        if self._stream is not None:
            self._stream.stop()
            self._stream.close()
            self._stream = None
