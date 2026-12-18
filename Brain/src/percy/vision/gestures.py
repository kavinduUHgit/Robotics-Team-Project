"""Gestures (spec 16): MediaPipe gesture recogniser (thumbs up/down, open palm, victory, pointing, fist), wave from
wrist x-oscillation, rock/paper/scissors from hand landmarks, and nod/shake/blink from the face landmarker."""

from __future__ import annotations

import time
from collections import deque
from dataclasses import dataclass
from pathlib import Path
from typing import Any

import numpy as np

MP_NAMES = {
    "Thumb_Up": "thumbs_up",
    "Thumb_Down": "thumbs_down",
    "Open_Palm": "open_palm",
    "Victory": "victory",
    "Pointing_Up": "pointing",
    "Closed_Fist": "fist",
}


@dataclass
class GestureEvent:
    name: str
    conf: float


class Oscillation:
    """Counts direction reversals of a 1-D signal within a window (wave, nod, shake)."""

    def __init__(self, window_s: float = 1.5, min_amp: float = 0.03, reversals: int = 3) -> None:
        self.buf: deque[tuple[float, float]] = deque()
        self.window, self.min_amp, self.need = window_s, min_amp, reversals
        self._last_fire = float("-inf")

    def push(self, v: float, now: float) -> bool:
        self.buf.append((now, v))
        while self.buf and now - self.buf[0][0] > self.window:
            self.buf.popleft()
        vals = [x for _, x in self.buf]
        if len(vals) < 6 or max(vals) - min(vals) < self.min_amp or now - self._last_fire < self.window:
            return False
        d = np.sign(np.diff(np.array(vals)))
        d = d[d != 0]
        if int(np.sum(d[1:] != d[:-1])) >= self.need:
            self._last_fire = now
            self.buf.clear()
            return True
        return False


def rps(landmarks: list[Any]) -> str | None:
    """Rock / paper / scissors from 21 hand landmarks (finger extended = tip farther from the wrist than its PIP)."""
    wrist = np.array([landmarks[0].x, landmarks[0].y])

    def ext(tip: int, pip: int) -> bool:
        t, p = np.array([landmarks[tip].x, landmarks[tip].y]), np.array([landmarks[pip].x, landmarks[pip].y])
        return bool(np.linalg.norm(t - wrist) > np.linalg.norm(p - wrist) * 1.1)

    fingers = [ext(8, 6), ext(12, 10), ext(16, 14), ext(20, 18)]
    if not any(fingers):
        return "rock"
    if all(fingers):
        return "paper"
    if fingers[0] and fingers[1] and not fingers[2] and not fingers[3]:
        return "scissors"
    return None


def ear(pts: np.ndarray, idx: tuple[int, ...]) -> float:
    """Eye aspect ratio from six face-mesh points."""
    p = pts[list(idx)]
    return float((np.linalg.norm(p[1] - p[5]) + np.linalg.norm(p[2] - p[4])) / (2.0 * np.linalg.norm(p[0] - p[3]) + 1e-9))


LEFT_EYE, RIGHT_EYE = (33, 160, 158, 133, 153, 144), (362, 385, 387, 263, 373, 380)


class GestureEngine:
    def __init__(self, models_dir: Path) -> None:
        import mediapipe as mp
        from mediapipe.tasks.python import BaseOptions
        from mediapipe.tasks.python import vision as v

        self.mp = mp
        g = models_dir / "vision" / "gesture_recognizer.task"
        fl = models_dir / "vision" / "face_landmarker.task"
        if not g.exists():
            raise FileNotFoundError(f"{g} (run `percy models`)")
        self.rec = v.GestureRecognizer.create_from_options(
            v.GestureRecognizerOptions(base_options=BaseOptions(model_asset_path=str(g)), running_mode=v.RunningMode.VIDEO, num_hands=1)
        )
        self.face = (
            v.FaceLandmarker.create_from_options(
                v.FaceLandmarkerOptions(base_options=BaseOptions(model_asset_path=str(fl)), running_mode=v.RunningMode.VIDEO, num_faces=1)
            )
            if fl.exists()
            else None
        )
        self.wave = Oscillation(1.5, 0.06, 3)
        self.nod = Oscillation(1.2, 0.015, 2)
        self.shake = Oscillation(1.2, 0.02, 2)
        self.closed = False
        self.blinks = 0
        self.last_hand: str | None = None
        self.t0 = time.monotonic()

    def process(self, bgr: np.ndarray) -> list[GestureEvent]:
        rgb = bgr[:, :, ::-1].copy()
        img = self.mp.Image(image_format=self.mp.ImageFormat.SRGB, data=rgb)
        ts = int((time.monotonic() - self.t0) * 1000)
        now = time.monotonic()
        out: list[GestureEvent] = []
        r = self.rec.recognize_for_video(img, ts)
        self.last_hand = None
        if r.gestures:
            top = r.gestures[0][0]
            if top.category_name in MP_NAMES and top.score > 0.6:
                out.append(GestureEvent(MP_NAMES[top.category_name], float(top.score)))
            if r.hand_landmarks:
                lm = r.hand_landmarks[0]
                if self.wave.push(lm[0].x, now):
                    out.append(GestureEvent("wave", 0.8))
                self.last_hand = rps(lm)
        if self.face is not None:
            fr = self.face.detect_for_video(img, ts)
            if fr.face_landmarks:
                pts = np.array([[p.x, p.y] for p in fr.face_landmarks[0]])
                nose = pts[1]
                if self.nod.push(float(nose[1]), now):
                    out.append(GestureEvent("nod", 0.75))
                if self.shake.push(float(nose[0]), now):
                    out.append(GestureEvent("shake", 0.75))
                e = (ear(pts, LEFT_EYE) + ear(pts, RIGHT_EYE)) / 2
                if e < 0.18 and not self.closed:
                    self.closed = True
                    self.blinks += 1
                    out.append(GestureEvent("blink", 0.9))
                elif e > 0.23:
                    self.closed = False
        return out
