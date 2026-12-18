"""Game base: games get the user's words, gestures and robot events while active, and talk through `say`."""

from __future__ import annotations

import time
from typing import TYPE_CHECKING, Any

if TYPE_CHECKING:
    from percy.app import Percy


class Game:
    name = "game"
    title = "a game"

    def __init__(self, percy: Percy) -> None:
        self.p = percy
        self.done = False
        self.started = time.monotonic()

    async def say(self, text: str, emotion: str = "excited") -> None:
        await self.p.bus.publish("dialogue.reply", {"text": text, "emotion": emotion})

    async def start(self) -> None: ...

    async def on_text(self, text: str) -> bool:
        """Return True if the game used the words."""
        return False

    async def on_gesture(self, name: str) -> None: ...

    async def on_event(self, kind: str, data: dict[str, Any]) -> None: ...

    async def tick(self) -> None: ...

    def save_score(self, score: float, who: str | None = None) -> float:
        """Store a score; returns the previous best (or −inf)."""
        rows = self.p.store.q("SELECT MAX(score) AS best FROM scores WHERE game=?", (self.name,))
        best = rows[0]["best"] if rows and rows[0]["best"] is not None else float("-inf")
        self.p.store.x("INSERT INTO scores(game, score, who, t) VALUES (?,?,?,?)", (self.name, score, who, time.time()))
        return float(best)
