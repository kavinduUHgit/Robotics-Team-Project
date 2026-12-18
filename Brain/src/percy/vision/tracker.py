"""IoU + embedding tracker: stable track ids across frames; names stick to a track once recognised."""

from __future__ import annotations

import time
from dataclasses import dataclass

import numpy as np

from percy.vision.faces import Face
from percy.vision.geometry import iou


@dataclass
class Track:
    id: int
    bbox: tuple[float, float, float, float]
    embedding: np.ndarray | None
    name: str | None
    last: float
    hits: int = 1


class Tracker:
    def __init__(self, max_age_s: float = 1.0) -> None:
        self.tracks: list[Track] = []
        self.max_age = max_age_s
        self._next = 1

    def update(self, faces: list[Face], now: float | None = None) -> list[Face]:
        now = now if now is not None else time.monotonic()
        self.tracks = [t for t in self.tracks if now - t.last <= self.max_age]
        used: set[int] = set()
        for f in sorted(faces, key=lambda f: -f.score):
            best, score = None, 0.25
            for t in self.tracks:
                if t.id in used:
                    continue
                s = iou(f.bbox, t.bbox)
                if f.embedding is not None and t.embedding is not None:
                    s = 0.6 * s + 0.4 * max(0.0, float(f.embedding @ t.embedding))
                if s > score:
                    best, score = t, s
            if best is None:
                best = Track(self._next, f.bbox, f.embedding, f.name, now)
                self._next += 1
                self.tracks.append(best)
            else:
                best.bbox, best.last, best.hits = f.bbox, now, best.hits + 1
                if f.embedding is not None:
                    best.embedding = f.embedding if best.embedding is None else 0.8 * best.embedding + 0.2 * f.embedding
                best.name = f.name or best.name
            used.add(best.id)
            f.track_id, f.name = best.id, best.name
        return faces
