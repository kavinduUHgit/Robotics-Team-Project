"""Speech-to-text (spec 13): mlx-whisper (Apple silicon), fallback faster-whisper int8, or off.

`pi_realistic` adds the whisper.cpp-on-Pi-5 latency (≈ 0.5× real time) as a labelled sleep so laptop runs show
robot-like timings.
"""

from __future__ import annotations

import asyncio
import time
from dataclasses import dataclass
from pathlib import Path
from typing import Any

import numpy as np
import structlog

_log = structlog.get_logger("stt")

# Words Percy hears every day, given to Whisper as context: without it a short "mug" came out as "Mog".
VOCABULARY = "Percy, go near the mug, the plant, the phone, the keyboard, the book. Undock. Dock."


@dataclass
class Transcript:
    text: str
    confidence: float
    language: str
    duration_s: float
    latency_ms: float
    backend: str


class Stt:
    def __init__(self, backend: str = "auto", model: str = "small.en", models_dir: Path | None = None, pi_realistic: bool = False) -> None:
        self.pi_realistic = pi_realistic
        self.model_name = model
        self.backend = "off"
        self._impl: Any = None
        order = ["mlx-whisper", "faster-whisper"] if backend == "auto" else [backend]
        for b in order:
            try:
                if b == "mlx-whisper":
                    import mlx_whisper

                    self._impl = mlx_whisper
                    self._repo = f"mlx-community/whisper-{model.replace('.en', '')}{'.en' if model.endswith('.en') else ''}-mlx"
                elif b == "faster-whisper":
                    from faster_whisper import WhisperModel

                    self._impl = WhisperModel(
                        model.replace("small", "base") if pi_realistic else model,
                        device="cpu",
                        compute_type="int8",
                        download_root=str(models_dir / "whisper") if models_dir else None,
                    )
                else:
                    continue
                self.backend = b
                break
            except Exception as e:
                _log.info("stt.backend_unavailable", backend=b, error=str(e)[:120])

    @property
    def available(self) -> bool:
        return self.backend != "off"

    def _run(self, audio: np.ndarray) -> tuple[str, float, str]:
        if self.backend == "mlx-whisper":
            r = self._impl.transcribe(
                audio.astype(np.float32),
                path_or_hf_repo=self._repo,
                language="en",
                condition_on_previous_text=False,
                temperature=0.0,
                initial_prompt=VOCABULARY,
            )
            segs = r.get("segments") or []
            conf = float(np.exp(np.mean([s.get("avg_logprob", -1.0) for s in segs]))) if segs else 0.0
            return str(r.get("text", "")).strip(), conf, str(r.get("language", "en"))
        segs, info = self._impl.transcribe(
            audio.astype(np.float32), language="en", beam_size=1, vad_filter=False, initial_prompt=VOCABULARY
        )
        segs = list(segs)
        conf = float(np.exp(np.mean([s.avg_logprob for s in segs]))) if segs else 0.0
        return " ".join(s.text.strip() for s in segs).strip(), conf, info.language

    async def transcribe(self, audio: np.ndarray) -> Transcript:
        t0 = time.monotonic()
        dur = len(audio) / 16000
        text, conf, lang = await asyncio.to_thread(self._run, audio)
        if self.pi_realistic:
            # Labelled simulation: whisper.cpp base.en on a Pi 5 runs at ≈ 0.5× real time.
            await asyncio.sleep(max(0.0, 0.5 * dur - (time.monotonic() - t0)))
        return Transcript(text, conf, lang, dur, (time.monotonic() - t0) * 1000, self.backend)
