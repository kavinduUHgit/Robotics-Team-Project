"""structlog setup: readable console output, JSON lines in data/logs/percy.jsonl."""

from __future__ import annotations

import logging
import sys
from collections import deque
from pathlib import Path
from typing import Any

import structlog

# The last 500 log events for the dashboard's Logs tab (in memory only).
RECENT: deque[dict[str, Any]] = deque(maxlen=500)


def _remember(_: Any, __: str, event: dict[str, Any]) -> dict[str, Any]:
    RECENT.append({k: (v if isinstance(v, (int, float, bool)) or v is None else str(v)[:300]) for k, v in event.items()})
    return event


def setup(data_dir: Path | None = None, dev: bool = False) -> None:
    level = logging.DEBUG if dev else logging.INFO
    handlers: list[logging.Handler] = [logging.StreamHandler(sys.stderr)]
    if data_dir is not None:
        logs = data_dir / "logs"
        logs.mkdir(parents=True, exist_ok=True)
        handlers.append(logging.FileHandler(logs / "percy.jsonl", encoding="utf-8"))
    logging.basicConfig(level=level, handlers=handlers, format="%(message)s", force=True)
    for noisy in ("websockets", "uvicorn.access", "httpx"):
        logging.getLogger(noisy).setLevel(logging.WARNING)
    processors: list[Any] = [
        structlog.contextvars.merge_contextvars,
        structlog.processors.add_log_level,
        structlog.processors.TimeStamper(fmt="iso"),
        _remember,
    ]
    renderer: Any = (
        structlog.dev.ConsoleRenderer(colors=sys.stderr.isatty()) if dev or sys.stderr.isatty() else structlog.processors.JSONRenderer()
    )
    structlog.configure(
        processors=[*processors, renderer],
        wrapper_class=structlog.make_filtering_bound_logger(level),
        logger_factory=structlog.stdlib.LoggerFactory(),
        cache_logger_on_first_use=True,
    )


def get(name: str) -> Any:
    return structlog.get_logger(name)
