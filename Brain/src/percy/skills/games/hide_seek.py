"""Hide and seek (F35): hide the orange toy cube; the robot counts to ten, then explores until vision spots it (90 s)."""

from __future__ import annotations

import asyncio
import time

from percy.skills.games.base import Game


class HideSeek(Game):
    name, title = "hide_seek", "hide and seek"
    LIMIT_S = 90.0

    async def start(self) -> None:
        await self.say("Hide my orange cube somewhere on the desk. I'm covering my eyes!", "excited")
        await self.p.hal.face("mode", mode="sleeping")
        for i in range(10, 0, -1):
            await self.p.hal.face("caption", text=str(i), seconds=1.0)
            await asyncio.sleep(1.0)
        await self.p.hal.face("mode", mode="eyes")
        await self.say("Ready or not, here I come!", "determined")
        self.t0 = time.monotonic()
        await self.p.hal.request_action("scan_for", {"label": "toy", "seconds": self.LIMIT_S}, priority=60, source="skill")
        asyncio.create_task(self._watch())

    async def _watch(self) -> None:
        try:
            await self.p.bus.wait_for("vision.detections", lambda d: any(o.label == "toy" for o in d["objects"]), timeout=self.LIMIT_S)
        except TimeoutError:
            self.done = True
            await self.p.hal.request_action("stop", {}, priority=70, source="skill")
            await self.say("I give up! Where was it?", "confused")
            return
        secs = time.monotonic() - self.t0
        self.done = True
        await self.p.hal.request_action("stop", {}, priority=70, source="skill")
        await self.p.hal.face("clip", name="found_it")
        self.save_score(secs)
        await self.say(f"Found it in {secs:.0f} seconds!", "excited")
