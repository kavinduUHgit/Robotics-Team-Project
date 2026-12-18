"""Interaction traces (spec 12): one `trace_id` per interaction with timestamps for each stage.

Stages: wake, vad_end, stt, intent, llm_first_token, tts_first_audio, unity_playback, action_started. Finished traces
go to data/metrics/latency.jsonl and to the bus (`metrics.trace`) for the waterfall on both panels.
"""

from __future__ import annotations

import json
import secrets
import time
from dataclasses import dataclass, field
from pathlib import Path
from typing import Any

STAGES = ("wake", "vad_end", "stt", "intent", "llm_first_token", "tts_first_audio", "unity_playback", "action_started")


@dataclass
class Trace:
    kind: str = "voice"
    trace_id: str = field(default_factory=lambda: "t-" + secrets.token_hex(4))
    t0: float = field(default_factory=time.monotonic)
    marks: dict[str, float] = field(default_factory=dict)
    info: dict[str, Any] = field(default_factory=dict)

    def mark(self, stage: str, at: float | None = None) -> float:
        ms = ((at if at is not None else time.monotonic()) - self.t0) * 1000.0
        self.marks.setdefault(stage, round(ms, 1))
        return ms

    def to_dict(self) -> dict[str, Any]:
        return {"trace_id": self.trace_id, "kind": self.kind, "wall": time.time(), "marks_ms": self.marks, **self.info}


class LatencyRecorder:
    def __init__(self, data_dir: Path | None) -> None:
        self.path = data_dir / "metrics" / "latency.jsonl" if data_dir else None
        self.recent: list[dict[str, Any]] = []
        self.active: dict[str, Trace] = {}

    def start(self, kind: str = "voice", **info: Any) -> Trace:
        t = Trace(kind=kind, info=dict(info))
        self.active[t.trace_id] = t
        return t

    def finish(self, t: Trace) -> dict[str, Any]:
        self.active.pop(t.trace_id, None)
        d = t.to_dict()
        self.recent = (self.recent + [d])[-50:]
        if self.path is not None:
            self.path.parent.mkdir(parents=True, exist_ok=True)
            with self.path.open("a", encoding="utf-8") as f:
                f.write(json.dumps(d) + "\n")
        return d

    def summary(self) -> dict[str, dict[str, float]]:
        """Median and p90 per stage over the recent traces."""
        out: dict[str, dict[str, float]] = {}
        for s in STAGES:
            vals = sorted(d["marks_ms"][s] for d in self.recent if s in d["marks_ms"])
            if vals:
                out[s] = {"p50": vals[len(vals) // 2], "p90": vals[min(len(vals) - 1, int(len(vals) * 0.9))], "n": float(len(vals))}
        return out
