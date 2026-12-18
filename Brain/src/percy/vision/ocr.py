"""Read text (spec 16): RapidOCR on a full-resolution photo; the result is untrusted text."""

from __future__ import annotations

from typing import Any

import numpy as np


class Ocr:
    def __init__(self) -> None:
        from rapidocr_onnxruntime import RapidOCR

        self.engine: Any = RapidOCR()

    def read(self, bgr: np.ndarray) -> str:
        result, _ = self.engine(bgr)
        if not result:
            return ""
        # Sort lines top-to-bottom, then left-to-right.
        lines = sorted(result, key=lambda r: (round(min(p[1] for p in r[0]) / 20), min(p[0] for p in r[0])))
        return " ".join(str(r[1]) for r in lines if float(r[2]) > 0.5)
