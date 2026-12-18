"""Sentence embeddings: fastembed bge-small-en-v1.5 (ONNX, local) with a hashing fallback so memory never blocks."""

from __future__ import annotations

import hashlib
import re
from pathlib import Path
from typing import Any

import numpy as np
import structlog

_log = structlog.get_logger("vectors")
DIM_FALLBACK = 256


class Embedder:
    def __init__(self, model: str = "BAAI/bge-small-en-v1.5", cache_dir: Path | None = None, allow_download: bool = True) -> None:
        self.name = "hash"
        self._m: Any = None
        try:
            from fastembed import TextEmbedding

            self._m = TextEmbedding(model_name=model, cache_dir=str(cache_dir) if cache_dir else None,
                                    local_files_only=not allow_download)
            self.name = model
        except Exception as e:
            _log.info("embedder.fallback", error=str(e)[:120])

    def embed(self, texts: list[str]) -> np.ndarray:
        if not texts:
            return np.zeros((0, DIM_FALLBACK), np.float32)
        if self._m is not None:
            v = np.array(list(self._m.embed(texts)), dtype=np.float32)
        else:
            v = np.stack([_hash_vec(t) for t in texts])
        n = np.linalg.norm(v, axis=1, keepdims=True)
        return v / np.maximum(n, 1e-9)

    def one(self, text: str) -> np.ndarray:
        return self.embed([text])[0]


def _hash_vec(text: str) -> np.ndarray:
    """Bag of words + character trigrams hashed into 256 dims (crude but deterministic)."""
    v = np.zeros(DIM_FALLBACK, np.float32)
    t = text.lower()
    toks = re.findall(r"\w+", t)
    grams = toks + [t[i : i + 3] for i in range(max(0, len(t) - 2))]
    for g in grams:
        h = int.from_bytes(hashlib.blake2b(g.encode(), digest_size=4).digest(), "little")
        v[h % DIM_FALLBACK] += 1.0 if g in toks else 0.3
    return v


def cosine(a: np.ndarray, b: np.ndarray) -> np.ndarray:
    return b @ a if b.ndim == 2 else np.array(float(a @ b))
