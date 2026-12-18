"""Reaction tap (F33): wait for the "!" then tap my head as fast as you can; measures milliseconds, keeps a high score."""

from __future__ import annotations

import asyncio
import random
import time
from typing import Any

from percy.skills.games.base import Game


class Reaction(Game):
    name, title = "reaction", "reaction tap"

    def __init__(self, percy):  # type: ignore[no-untyped-def]
        super().__init__(percy)
        self.go_at: float | None = None
        self.tries: list[float] = []

    async def start(self) -> None:
        await self.say("When you see the exclamation mark, tap my head as fast as you can!")
        await self.arm()

    async def arm(self) -> None:
        self.go_at = None
        await asyncio.sleep(random.uniform(2.0, 5.0))
        if self.done:
            return
        await self.p.hal.face("overlay", name="exclaim", seconds=2)
        self.go_at = time.monotonic()

    async def on_event(self, kind: str, data: dict[str, Any]) -> None:
        if not kind.startswith("touch.") or self.done:
            return
        if self.go_at is None:
            await self.say("Too early!", "annoyed")
            asyncio.create_task(self.arm())
            return
        ms = (time.monotonic() - self.go_at) * 1000.0   # includes the touch → PBP path (~10–30 ms)
        self.tries.append(ms)
        if len(self.tries) < 3:
            await self.say(f"{ms:.0f} milliseconds!", "excited")
            asyncio.create_task(self.arm())
            return
        best = min(self.tries)
        prev = -self.save_score(-best)   # store negative so MAX = fastest
        self.done = True
        await self.say(f"Best of three: {best:.0f} milliseconds." + (" A new record!" if best < prev else ""), "proud")
