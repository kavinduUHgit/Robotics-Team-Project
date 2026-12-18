"""Module health registry: each module is available, degraded or off (spec 12).

LLM down → fast intents only; STT down → typed text; vision down → DoA only. The states go to the robot in every
heartbeat and to /health.
"""

from __future__ import annotations

from typing import Literal

import structlog

State = Literal["available", "degraded", "off"]
_log = structlog.get_logger("modules")


class Modules:
    def __init__(self) -> None:
        self._states: dict[str, State] = {}
        self._why: dict[str, str] = {}

    def set(self, name: str, state: State, why: str = "") -> None:
        if self._states.get(name) != state:
            _log.info("module.state", module=name, state=state, why=why)
        self._states[name] = state
        self._why[name] = why

    def state(self, name: str) -> State:
        return self._states.get(name, "off")

    def ok(self, name: str) -> bool:
        return self._states.get(name) == "available"

    def snapshot(self) -> dict[str, str]:
        return dict(self._states)

    def details(self) -> dict[str, dict[str, str]]:
        return {k: {"state": v, "why": self._why.get(k, "")} for k, v in self._states.items()}
