"""Focus timer (F22): dock, dim, hold non-urgent things; `focus_end_proud` then a break suggestion."""

from __future__ import annotations

import time
from typing import Any

from pydantic import BaseModel, Field

from percy.skills.base import NoArgs, Skill, Tool


class StartFocus(BaseModel):
    minutes: float = Field(25, ge=1, le=180)


class FocusSkill(Skill):
    name = "focus"

    def __init__(self) -> None:
        super().__init__()
        self.ends: float | None = None
        self.minutes = 0.0
        self._shown = -1

    def tools(self) -> list[Tool]:
        return [
            Tool(
                "start_focus",
                "Start a focus session (pomodoro)",
                StartFocus,
                self.start_focus,
                ["help me focus for 25 minutes", "start a pomodoro", "I need to concentrate"],
            ),
            Tool("stop_focus", "End the focus session early", NoArgs, self.stop_focus, ["stop focus mode", "I'm done focusing"]),
        ]

    async def start_focus(self, a: StartFocus) -> str:
        self.ends, self.minutes = time.time() + a.minutes * 60, a.minutes
        self.p.bus.last["focus.active"] = True
        await self.p.hal.request_action("dock", {}, priority=60, source="skill")
        await self.p.hal.face("clip", name="focus_start")
        await self.p.hal.face("mode", mode="timer", args=f"{int(a.minutes * 60)}/{int(a.minutes * 60)}")
        await self.p.hal.led("breathe", "#203060", speed=0.3, brightness=0.3)
        return f"ok: focus for {a.minutes:.0f} minutes; I'll stay quiet on my dock"

    async def stop_focus(self, _: NoArgs) -> str:
        if self.ends is None:
            return "no focus session running"
        await self._end(early=True)
        return "ok: focus ended"

    async def _end(self, early: bool = False) -> None:
        self.ends = None
        self.p.bus.last["focus.active"] = False
        await self.p.hal.led("off")
        await self.p.hal.face("mode", mode="eyes")
        if not early:
            await self.p.hal.face("clip", name="focus_end_proud")
            await self.say(f"That's {self.minutes:.0f} minutes of focus. Well done! Time for a five-minute break.", "proud")

    async def tick(self, now: float) -> None:
        if self.ends is None:
            return
        left = self.ends - time.time()
        if left <= 0:
            await self._end()
        elif int(left) // 15 != self._shown:
            self._shown = int(left) // 15
            await self.p.hal.face("mode", mode="timer", args=f"{int(left)}/{int(self.minutes * 60)}")

    def panel(self) -> dict[str, Any]:
        return {"focus": {"remaining_s": round(self.ends - time.time())} if self.ends else None}
