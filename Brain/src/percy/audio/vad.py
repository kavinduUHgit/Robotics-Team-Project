"""Voice activity detection and utterance segmentation (spec 13).

Backends: Silero VAD (ONNX, models/silero_vad.onnx, threshold 0.5) when present, otherwise an adaptive energy VAD.
The segmenter needs 250 ms of speech to start and ends after a hangover of 600 ms (adaptive 400–900 ms: shorter
for short commands, longer after long, pausing sentences).
"""

from __future__ import annotations

from collections import deque
from dataclasses import dataclass
from pathlib import Path
from typing import Protocol

import numpy as np

from percy.audio.mic import FRAME, RATE, level_db


class Vad(Protocol):
    name: str

    def prob(self, frame: np.ndarray) -> float: ...


class EnergyVad:
    """Speech probability from level above an adaptive noise floor."""

    name = "energy"

    def __init__(self, margin_db: float = 9.0) -> None:
        self.floor = 40.0
        self.margin = margin_db

    def prob(self, frame: np.ndarray) -> float:
        db = level_db(frame)
        if db < self.floor + 3.0:
            self.floor += (db - self.floor) * 0.05
        else:
            self.floor += 0.002
        return float(np.clip((db - self.floor - self.margin) / 6.0 + 0.5, 0.0, 1.0))


class SileroVad:
    """Silero VAD v5 ONNX (512-sample windows at 16 kHz); frames are buffered to fit."""

    name = "silero"

    def __init__(self, model: Path) -> None:
        import onnxruntime as ort

        opts = ort.SessionOptions()
        opts.inter_op_num_threads = opts.intra_op_num_threads = 1
        self.sess = ort.InferenceSession(str(model), opts, providers=["CPUExecutionProvider"])
        self.state = np.zeros((2, 1, 128), np.float32)
        self.context = np.zeros(64, np.float32)
        self.buf = np.zeros(0, np.float32)
        self.last = 0.0

    def prob(self, frame: np.ndarray) -> float:
        self.buf = np.concatenate([self.buf, frame])
        while len(self.buf) >= 512:
            chunk, self.buf = self.buf[:512], self.buf[512:]
            x = np.concatenate([self.context, chunk])[None, :].astype(np.float32)
            out, self.state = self.sess.run(None, {"input": x, "state": self.state, "sr": np.array(RATE, np.int64)})
            self.context = chunk[-64:]
            self.last = float(out[0][0])
        return self.last


def make_vad(models_dir: Path) -> Vad:
    p = models_dir / "silero_vad.onnx"
    if p.exists():
        try:
            return SileroVad(p)
        except Exception:  # broken model → energy VAD
            pass
    return EnergyVad()


@dataclass
class Utterance:
    audio: np.ndarray
    duration_s: float
    end_mono: float


class Segmenter:
    """Turns frames + speech probabilities into utterances."""

    def __init__(
        self,
        threshold: float = 0.5,
        min_speech_ms: int = 250,
        hangover_ms: int = 600,
        hangover_range: tuple[int, int] = (400, 900),
        max_s: float = 15.0,
        preroll_ms: int = 300,
    ) -> None:
        self.threshold, self.min_frames = threshold, min_speech_ms // 20
        self.hangover_ms, self.hang_lo, self.hang_hi = hangover_ms, *hangover_range
        self.max_frames = int(max_s * RATE / FRAME)
        self.pre: deque[np.ndarray] = deque(maxlen=preroll_ms // 20)
        self.frames: list[np.ndarray] = []
        self.speech_run = 0
        self.silence_run = 0
        self.active = False

    @property
    def hangover_frames(self) -> int:
        # Adaptive: short utterances (commands) end quickly; long ones tolerate pauses.
        spoken_s = len(self.frames) * FRAME / RATE
        ms = self.hangover_ms + (spoken_s - 2.0) * 60.0
        return int(np.clip(ms, self.hang_lo, self.hang_hi)) // 20

    def push(self, frame: np.ndarray, p: float, now: float) -> Utterance | None:
        speech = p >= self.threshold
        if not self.active:
            self.pre.append(frame)
            self.speech_run = self.speech_run + 1 if speech else 0
            if self.speech_run >= self.min_frames:
                self.active, self.frames, self.silence_run = True, list(self.pre), 0
            return None
        self.frames.append(frame)
        self.silence_run = 0 if speech else self.silence_run + 1
        if self.silence_run >= self.hangover_frames or len(self.frames) >= self.max_frames:
            audio = np.concatenate(self.frames[: len(self.frames) - self.silence_run + 5])
            self.reset()
            return Utterance(audio, len(audio) / RATE, now)
        return None

    def reset(self) -> None:
        self.active, self.frames, self.speech_run, self.silence_run = False, [], 0, 0
        self.pre.clear()
