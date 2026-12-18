"""Rock-paper-scissors (F30): fair (robot picks before seeing your hand), best of 3, hand read by vision."""

from __future__ import annotations

import asyncio
import random

from percy.skills.games.base import Game

BEATS = {"rock": "scissors", "paper": "rock", "scissors": "paper"}


class Rps(Game):
    name, title = "rps", "rock paper scissors"

    def __init__(self, percy):  # type: ignore[no-untyped-def]
        super().__init__(percy)
        self.score = [0, 0]
        self.round = 0
        self._throwing = False

    async def start(self) -> None:
        await self.say("Rock paper scissors, best of three! Show your hand to my camera on shoot.")
        await asyncio.sleep(2.5)
        await self.throw()

    async def throw(self) -> None:
        mine = random.SystemRandom().choice(list(BEATS))  # chosen before looking: fair
        for word in ("Rock", "paper", "scissors", "shoot!"):
            await self.p.hal.face("caption", text=word.upper(), seconds=0.8)
            await self.p.hal.sound("Ack", 0.5)
            await asyncio.sleep(0.6)
        await asyncio.sleep(0.4)
        vis = getattr(self.p, "vision", None)
        theirs = vis.gestures.last_hand if vis and vis.gestures else None
        await self.p.hal.face("caption", text=mine.upper(), seconds=2)
        if theirs is None:
            await self.say(f"I picked {mine}, but I couldn't see your hand. Again!", "confused")
        else:
            self.round += 1
            if theirs == mine:
                await self.say(f"{mine} and {theirs}: a draw!", "surprised")
            elif BEATS[mine] == theirs:
                self.score[1] += 1
                await self.say(f"My {mine} beats your {theirs}!", "proud")
            else:
                self.score[0] += 1
                await self.say(f"Your {theirs} beats my {mine}. Nice!", "happy")
        if max(self.score) >= 2:
            won = self.score[0] > self.score[1]
            await self.p.hal.face("clip", name="celebrate" if not won else "answer_yes")
            await self.say(
                f"{'You win' if won else 'I win'}, {max(self.score)} to {min(self.score)}! Good game.", "happy" if won else "proud"
            )
            self.save_score(self.score[0])
            self.done = True
            return
        await asyncio.sleep(2.0)
        await self.throw()
