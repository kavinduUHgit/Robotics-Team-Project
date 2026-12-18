"""Faces (spec 16): YuNet detection (OpenCV zoo ONNX) + SFace 128-d embeddings, matched to enrolled people at
cosine ≥ 0.36. Templates exist only after explicit enrolment ("remember my face": 5 guided captures)."""

from __future__ import annotations

from dataclasses import dataclass, field
from pathlib import Path
from typing import Any

import numpy as np

YUNET = "face_detection_yunet_2023mar.onnx"
SFACE = "face_recognition_sface_2021dec.onnx"
MATCH = 0.36


@dataclass
class Face:
    bbox: tuple[float, float, float, float]  # x, y, w, h (pixels)
    score: float
    landmarks: np.ndarray  # 5 × 2
    embedding: np.ndarray | None = None
    name: str | None = None
    similarity: float = 0.0
    track_id: int | None = None
    extra: dict[str, Any] = field(default_factory=dict)


class FaceEngine:
    def __init__(self, models_dir: Path) -> None:
        import cv2

        det, rec = models_dir / "vision" / YUNET, models_dir / "vision" / SFACE
        if not det.exists():
            raise FileNotFoundError(f"{det} (run `percy models`)")
        self.cv2 = cv2
        self.det = cv2.FaceDetectorYN.create(str(det), "", (640, 480), 0.7, 0.3, 50)
        self.rec = cv2.FaceRecognizerSF.create(str(rec), "") if rec.exists() else None
        self.known: list[tuple[str, np.ndarray]] = []

    def detect(self, img: np.ndarray, embed: bool = True) -> list[Face]:
        h, w = img.shape[:2]
        self.det.setInputSize((w, h))
        _, rows = self.det.detect(img)
        faces: list[Face] = []
        for r in rows if rows is not None else []:
            f = Face((float(r[0]), float(r[1]), float(r[2]), float(r[3])), float(r[14]), r[4:14].reshape(5, 2).copy())
            if embed and self.rec is not None:
                aligned = self.rec.alignCrop(img, r)
                e = self.rec.feature(aligned).flatten().astype(np.float32)
                f.embedding = e / max(1e-9, float(np.linalg.norm(e)))
                f.name, f.similarity = self.identify(f.embedding)
            faces.append(f)
        return faces

    def identify(self, e: np.ndarray) -> tuple[str | None, float]:
        best, sim = None, 0.0
        for name, t in self.known:
            s = float(e @ (t / max(1e-9, float(np.linalg.norm(t)))))
            if s > sim:
                best, sim = name, s
        return (best, sim) if sim >= MATCH else (None, sim)


class Enrolment:
    """Five guided captures (centre, left, right, up, closer) averaged into one template."""

    PROMPTS = (
        "Look straight at me.",
        "Turn a little to your left.",
        "Now a little to your right.",
        "Tilt your chin up a bit.",
        "And come a little closer.",
    )

    def __init__(self, name: str) -> None:
        self.name = name
        self.samples: list[np.ndarray] = []

    @property
    def step(self) -> int:
        return len(self.samples)

    def add(self, e: np.ndarray) -> bool:
        self.samples.append(e)
        return len(self.samples) >= len(self.PROMPTS)

    def template(self) -> np.ndarray:
        t = np.mean(self.samples, axis=0)
        return (t / max(1e-9, float(np.linalg.norm(t)))).astype(np.float32)
