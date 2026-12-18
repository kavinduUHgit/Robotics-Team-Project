"""Staring contest (F32): first to blink loses. Blinks come from the face landmarker's eye aspect ratio."""

from __future__ import annotations

import random
import time

from percy.skills.games.base import Game


class Staring(Game):
    name, title = "staring", "a staring contest"

    async def start(self) -> None:
        await self.say("Staring contest! Look into my eyes. Three, two, one, go!", "determined")
        await self.p.hal.face("emotion", name="determined", intensity=1.0, duration_s=120)
        self.t0 = time.monotonic()
        self.robot_gives_up = self.t0 + random.uniform(25, 45)  # the robot can lose too

    async def on_gesture(self, name: str) -> None:
        if name == "blink" and not self.done and time.monotonic() - self.t0 > 1.0:
            secs = time.monotonic() - self.t0
            best = self.save_score(secs)
            self.done = True
            await self.p.hal.face("clip", name="celebrate")
            await self.say(
                f"You blinked after {secs:.1f} seconds! I win." + (" That's your best yet though!" if secs > best else ""), "proud"
            )

    async def tick(self) -> None:
        if not self.done and time.monotonic() > self.robot_gives_up:
            self.done = True
            await self.p.hal.face("clip", name="shy")
            await self.say("Argh, I blinked! You win.", "shy")
