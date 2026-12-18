"""Echo handling (spec 13): half-duplex gate by default (the mic is ignored while the robot speaks, except for an
energy-normalised wake channel so "hey percy"/"stop" can interrupt). Optional speexdsp AEC when installed."""

from __future__ import annotations

import time

import numpy as np

from percy.audio.mic import level_db


class HalfDuplexGate:
    def __init__(self, tail_s: float = 0.25) -> None:
        self.speaking_until = 0.0
        self.tail_s = tail_s
        self._speech_level = 60.0

    def robot_speaking(self, on: bool) -> None:
        self.speaking_until = float("inf") if on else time.monotonic() + self.tail_s

    @property
    def closed(self) -> bool:
        return time.monotonic() < self.speaking_until

    def wake_channel(self, frame: np.ndarray) -> np.ndarray:
        """While speaking, attenuate by the robot's own level so only a louder, closer voice reaches the wake word."""
        if not self.closed:
            return frame
        db = level_db(frame)
        self._speech_level += (db - self._speech_level) * 0.02
        gain = 10 ** (-max(0.0, self._speech_level - 55.0) / 20.0)
        return (frame * gain).astype(np.float32)
