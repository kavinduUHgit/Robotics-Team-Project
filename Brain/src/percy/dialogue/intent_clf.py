"""Intent classifier (spec 14/18.1): routes no-argument tool requests straight to the skill, skipping the LLM.

If `models/registry.yaml` lists a trained `intent_clf` (training/intent: bge-small + calibrated logistic regression,
with an out-of-scope class "llm"), it is used; otherwise an embedding nearest-neighbour over the tools' example
phrases (cosine ≥ 0.75). Either way only a confident match to a tool that needs no arguments is returned.
"""

from __future__ import annotations

from dataclasses import dataclass
from pathlib import Path
from typing import Any

import numpy as np
import structlog
import yaml

from percy.memory.vectors import Embedder
from percy.skills.base import NoArgs, Tool


@dataclass
class ClfResult:
    tool: str
    confidence: float


TRAINED_MIN_PROB = 0.6
_log = structlog.get_logger("intent_clf")


def load_trained(models_dir: Path | None) -> Any:
    """The registered trained classifier, or None (no run yet, or joblib/sklearn missing)."""
    reg = models_dir / "registry.yaml" if models_dir else None
    if reg is None or not reg.exists():
        return None
    try:
        entry = (yaml.safe_load(reg.read_text()) or {}).get("intent_clf")
        if not entry:
            return None
        import joblib

        model = joblib.load(models_dir / entry["path"] / entry["files"]["model"])   # type: ignore[operator]
        _log.info("intent_clf.trained", path=entry["path"], acc=entry.get("metrics", {}).get("test_accuracy"))
        return model
    except Exception as e:
        _log.warning("intent_clf.load_failed", error=str(e)[:120])
        return None


class IntentClassifier:
    def __init__(self, embedder: Embedder, tools: list[Tool], threshold: float = 0.75, models_dir: Path | None = None) -> None:
        self.threshold = threshold
        self.trained = load_trained(models_dir) if embedder.name != "hash" else None
        self.no_arg_tools = {t.name for t in tools if t.args is NoArgs}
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
        if self.emb.name == "hash":
            return None   # the hashing fallback is too crude to act on directly
        if self.trained is not None:
            proba = self.trained.predict_proba(self.emb.one(text)[None, :])[0]
            i = int(np.argmax(proba))
            label, conf = str(self.trained.classes_[i]), float(proba[i])
            return ClfResult(label, conf) if label in self.no_arg_tools and conf >= TRAINED_MIN_PROB else None
        if not self.labels:
            return None
        sims = self.vecs @ self.emb.one(text)
        i = int(np.argmax(sims))
        conf = float(sims[i])
        return ClfResult(self.labels[i], conf) if conf >= self.threshold else None
