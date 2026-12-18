"""Skill and Tool base classes.

A Tool has a pydantic argument model (validated before running), a description and example phrases (used to pick
the top tools by embedding similarity). Handlers return a short plain-text result for the LLM. Robot motion always
goes through the HAL action server (so the arbiter, SafetyVeto and watchdog apply).
"""

from __future__ import annotations

from collections.abc import Awaitable, Callable
from dataclasses import dataclass, field
from typing import TYPE_CHECKING, Any

from pydantic import BaseModel, ValidationError

if TYPE_CHECKING:
    from percy.app import Percy
    from percy.memory.store import Store


class NoArgs(BaseModel):
    pass


@dataclass
class Tool:
    name: str
    description: str
    args: type[BaseModel]
    handler: Callable[[Any], Awaitable[str]]
    examples: list[str] = field(default_factory=list)
    online_only: bool = False

    def schema(self) -> dict[str, Any]:
        """Ollama / OpenAI function schema."""
        params = self.args.model_json_schema()
        params.pop("title", None)
        for p in params.get("properties", {}).values():
            p.pop("title", None)
        return {"type": "function", "function": {"name": self.name, "description": self.description, "parameters": params}}

    async def call(self, raw: dict[str, Any]) -> str:
        try:
            args = self.args.model_validate(raw or {})
        except ValidationError as e:
            return f"error: invalid arguments for {self.name}: {e.errors()[0]['msg']}"
        return await self.handler(args)


class Skill:
    """A group of tools plus optional background work (`tick`)."""

    name = "skill"

    def __init__(self) -> None:
        self.percy: Percy | None = None

    @property
    def p(self) -> Percy:
        assert self.percy is not None
        return self.percy

    @property
    def store(self) -> Store:
        return self.p.store  # type: ignore[no-any-return]

    def tools(self) -> list[Tool]:
        return []

    async def start(self, percy: Percy) -> None:
        self.percy = percy

    async def tick(self, now: float) -> None:
        return None

    def panel(self) -> dict[str, Any]:
        return {}

    async def say(self, text: str, emotion: str = "neutral") -> None:
        await self.p.bus.publish("dialogue.reply", {"text": text, "emotion": emotion})
