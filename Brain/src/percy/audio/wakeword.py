"""Wake word (spec 13): openWakeWord `hey_jarvis` placeholder until `models/hey_percy.onnx` exists.

Threshold 0.5, refractory 2 s. Fed 80 ms chunks of int16. Missing package/model → unavailable (push-to-talk only).
"""

from __future__ import annotations

import time
from pathlib import Path
from typing import Any

import numpy as np


class WakeWord:
    def __init__(self, models_dir: Path, name: str = "hey_percy", threshold: float = 0.5, refractory_s: float = 2.0) -> None:
        from openwakeword.model import Model

        custom = models_dir / f"{name}.onnx"
        self.label = name if custom.exists() else "hey_jarvis"
        self.model: Any = Model(wakeword_models=[str(custom) if custom.exists() else "hey_jarvis"], inference_framework="onnx")
        self.threshold, self.refractory = threshold, refractory_s
        self._buf = np.zeros(0, np.int16)
        self._last = 0.0
        self.score = 0.0

    def push(self, frame: np.ndarray) -> bool:
        """Feed a float32 frame; True once when the wake word fires."""
        self._buf = np.concatenate([self._buf, (np.clip(frame, -1, 1) * 32767).astype(np.int16)])
        fired = False
        while len(self._buf) >= 1280:
            chunk, self._buf = self._buf[:1280], self._buf[1280:]
            scores = self.model.predict(chunk)
            self.score = float(max(scores.values())) if scores else 0.0
            now = time.monotonic()
            if self.score >= self.threshold and now - self._last > self.refractory:
                self._last = now
                fired = True
        return fired

    def reset(self) -> None:
        self.model.reset()
        self._buf = np.zeros(0, np.int16)
