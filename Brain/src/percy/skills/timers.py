"""Timers (F6): multiple named timers, persisted; ring with `timer_done` + sound + a spoken line."""

from __future__ import annotations

import time
from functools import partial
from typing import Any

from pydantic import BaseModel, Field

from percy.skills.base import NoArgs, Skill, Tool

SNOOZE_S = 5 * 60


class SetTimer(BaseModel):
    label: str = Field("timer", description="short name, e.g. 'tea'")
    seconds: float = Field(..., gt=0, le=86400, description="duration in seconds")


class CancelTimer(BaseModel):
    label: str | None = Field(None, description="which timer; omit to cancel the only/latest one")


def say_duration(s: float) -> str:
    s = round(s)
    h, rem = divmod(s, 3600)
    mi, sec = divmod(rem, 60)
    parts = [
        f"{h} hour{'s' * (h != 1)}" if h else "",
        f"{mi} minute{'s' * (mi != 1)}" if mi else "",
        f"{sec} second{'s' * (sec != 1)}" if sec and not h else "",
    ]
    return " ".join(p for p in parts if p) or "0 seconds"


class TimersSkill(Skill):
    name = "timers"

    def tools(self) -> list[Tool]:
        return [
            Tool(
                "set_timer",
                "Start a countdown timer",
                SetTimer,
                self.set_timer,
                ["set a timer for 5 minutes", "tea timer 3 minutes", "remind me in 10 minutes", "countdown"],
            ),
            Tool("cancel_timer", "Cancel a running timer", CancelTimer, self.cancel_timer, ["cancel the timer", "stop the tea timer"]),
            Tool(
                "list_timers",
                "List running timers and time left",
                NoArgs,
                self.list_timers,
                ["how long is left on my timer", "what timers"],
            ),
        ]

    async def set_timer(self, a: SetTimer) -> str:
        label = a.label.strip().lower() or "timer"
        self.store.x("DELETE FROM timers WHERE label=? AND state='running'", (label,))
        self.store.x(
            "INSERT INTO timers(label, ends, seconds, state) VALUES (?,?,?, 'running')", (label, time.time() + a.seconds, a.seconds)
        )
        return f"ok: {label} timer set for {say_duration(a.seconds)}"

    async def cancel_timer(self, a: CancelTimer) -> str:
        rows = self.running()
        if not rows:
            return "no timers are running"
        target = [r for r in rows if a.label and a.label.lower() in r["label"]] or ([rows[-1]] if not a.label or len(rows) == 1 else [])
        if not target:
            return f"no timer called {a.label}"
        for r in target:
            self.store.x("UPDATE timers SET state='cancelled' WHERE id=?", (r["id"],))
        return f"ok: cancelled {', '.join(r['label'] for r in target)}"

    async def list_timers(self, _: NoArgs) -> str:
        rows = self.running()
        if not rows:
            return "no timers are running"
        now = time.time()
        return "; ".join(f"{r['label']}: {say_duration(max(0, r['ends'] - now))} left" for r in rows)

    def running(self) -> list[Any]:
        return self.store.q("SELECT * FROM timers WHERE state='running' ORDER BY ends")

    async def _again(self, label: str, seconds: float) -> None:
        self.store.x("INSERT INTO timers(label, ends, seconds, state) VALUES (?,?,?, 'running')", (label, time.time() + seconds, seconds))

    async def tick(self, now: float) -> None:
        t = time.time()
        for r in self.running():
            if r["ends"] <= t:
                self.store.x("UPDATE timers SET state='done' WHERE id=?", (r["id"],))
                label = r["label"]
                await self.p.alerts.add("timer", "Time's up", label if label != "timer" else "", partial(self._again, label), SNOOZE_S)
                await self.say(f"Your {label} timer is done!" if label != "timer" else "Time's up!", "excited")

    def panel(self) -> dict[str, Any]:
        now = time.time()
        return {
            "timers": [
                {
                    "id": r["id"],
                    "label": r["label"],
                    "remaining_s": round(max(0, r["ends"] - now)),
                    "total_s": r["seconds"],
                    "ends": r["ends"],
                }
                for r in self.running()
            ]
        }
