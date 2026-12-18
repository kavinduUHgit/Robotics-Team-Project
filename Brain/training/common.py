"""Shared helpers: timestamped output dirs under Brain/models/<name>/, metrics.json, models/registry.yaml."""

from __future__ import annotations

import datetime as dt
import json
import platform
import subprocess
from pathlib import Path
from typing import Any

import yaml

BRAIN = Path(__file__).resolve().parents[1]
MODELS = BRAIN / "models"
REGISTRY = MODELS / "registry.yaml"


def out_dir(name: str) -> Path:
    d = MODELS / name / dt.datetime.now().strftime("%Y%m%d-%H%M")
    d.mkdir(parents=True, exist_ok=True)
    return d


def git_rev() -> str:
    try:
        return subprocess.run(["git", "rev-parse", "--short", "HEAD"], cwd=BRAIN, capture_output=True, text=True, timeout=5).stdout.strip()
    except (OSError, subprocess.SubprocessError):
        return "unknown"


def write_metrics(d: Path, metrics: dict[str, Any]) -> Path:
    p = d / "metrics.json"
    p.write_text(
        json.dumps(
            {**metrics, "git": git_rev(), "host": platform.platform(), "created": dt.datetime.now().isoformat(timespec="seconds")}, indent=2
        )
    )
    return p


def register(name: str, path: Path, metrics: dict[str, Any], files: dict[str, str]) -> None:
    """Point `models/registry.yaml` at the newest run of `name` (the brain loads models through it)."""
    MODELS.mkdir(parents=True, exist_ok=True)
    reg: dict[str, Any] = yaml.safe_load(REGISTRY.read_text()) if REGISTRY.exists() else {}
    reg = reg or {}
    reg[name] = {
        "path": str(path.relative_to(MODELS)),
        "files": files,
        "metrics": {k: v for k, v in metrics.items() if isinstance(v, (int, float, str))},
    }
    REGISTRY.write_text(yaml.safe_dump(reg, sort_keys=True))


def lookup(name: str) -> Path | None:
    if not REGISTRY.exists():
        return None
    entry = (yaml.safe_load(REGISTRY.read_text()) or {}).get(name)
    return MODELS / entry["path"] if entry else None
