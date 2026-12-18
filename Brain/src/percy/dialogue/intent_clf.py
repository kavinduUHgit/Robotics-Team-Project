"""Intent classifier (spec 14): embedding nearest-neighbour over tool example phrases.

A confident match (cosine ≥ 0.75) to a tool that needs no arguments runs the skill directly, skipping the LLM.
P13 replaces this with a trained classifier (training/intent); the interface stays the same.
"""

from __future__ import annotations

from dataclasses import dataclass

import numpy as np

from percy.memory.vectors import Embedder
from percy.skills.base import NoArgs, Tool


@dataclass
class ClfResult:
    tool: str
    confidence: float


class IntentClassifier:
    def __init__(self, embedder: Embedder, tools: list[Tool], threshold: float = 0.75) -> None:
        self.threshold = threshold
        self.emb = embedder
        self.labels: list[str] = []
        phrases: list[str] = []
        for t in tools:
            if t.args is NoArgs:
                for ex in t.examples:
                    self.labels.append(t.name)
                    phrases.append(ex)
        self.vecs = embedder.embed(phrases) if phrases else np.zeros((0, 1), np.float32)

    def classify(self, text: str) -> ClfResult | None:
        if not self.labels or self.emb.name == "hash":
            return None   # the hashing fallback is too crude to act on directly
        sims = self.vecs @ self.emb.one(text)
        i = int(np.argmax(sims))
        conf = float(sims[i])
        return ClfResult(self.labels[i], conf) if conf >= self.threshold else None
