"""Simon says with head moves (F31): nod, shake, or look left/right; only obey when Simon says. Vision checks it."""

from __future__ import annotations

import asyncio
import random

from percy.skills.games.base import Game

MOVES = {"nod your head": "nod", "shake your head": "shake", "wave at me": "wave", "show me a thumbs up": "thumbs_up"}


class Simon(Game):
    name, title = "simon", "Simon says"

    def __init__(self, percy):  # type: ignore[no-untyped-def]
        super().__init__(percy)
        self.rounds, self.points = 0, 0
        self.want: str | None = None
        self.simon = True
        self.seen: set[str] = set()

    async def start(self) -> None:
        await self.say("Let's play Simon says! Only do it if Simon says.")
        await asyncio.sleep(2.0)
        await self.next()

    async def next(self) -> None:
        if self.rounds >= 8:
            await self.say(f"Game over! You got {self.points} out of 8.", "proud")
            self.save_score(self.points)
            self.done = True
            return
        self.rounds += 1
        phrase, self.want = random.choice(list(MOVES.items()))
        self.simon = random.random() < 0.7
        self.seen.clear()
        await self.say(("Simon says " if self.simon else "") + phrase + "!")
        asyncio.get_running_loop().call_later(4.5, lambda: asyncio.ensure_future(self.judge()))

    async def on_gesture(self, name: str) -> None:
        self.seen.add(name)

    async def judge(self) -> None:
        did = self.want in self.seen
        if did == self.simon:
            self.points += 1
            await self.p.hal.face("emotion", name="happy", intensity=0.8, duration_s=1.0)
        else:
            await self.say("Ha, gotcha!" if did else "Simon said so!", "excited")
        await asyncio.sleep(1.0)
        await self.next()
