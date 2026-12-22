"""Reminders (F8): at a time, or when the user comes back (presence trigger fires within 5 s of user.present)."""

from __future__ import annotations

import time
from functools import partial
from typing import Any

import dateparser
from pydantic import BaseModel, Field

from percy.protocol import models as m
from percy.skills.base import NoArgs, Skill, Tool

SNOOZE_S = 10 * 60


class SetReminder(BaseModel):
    text: str = Field(..., description="what to remind about")
    when: str | None = Field(None, description="natural time, e.g. 'in 20 minutes', 'at 5pm', 'tomorrow 9am'")
    on_return: bool = Field(False, description="remind when the user is next back at the desk")


class CancelReminder(BaseModel):
    id: int | None = Field(None, description="reminder number from the list")
    text: str | None = Field(None, description="words from the reminder, e.g. 'call mum'")


class ReminderSkill(Skill):
    name = "reminders"

    def __init__(self) -> None:
        super().__init__()
        self._present: bool | None = None
        self.hold = False  # do-not-disturb holds reminders until "I'm back"

    def tools(self) -> list[Tool]:
        return [
            Tool(
                "set_reminder",
                "Remind the user of something at a time or when they come back",
                SetReminder,
                self.set_reminder,
                ["remind me to call mum at 6", "remind me to drink water in an hour", "when I get back remind me to"],
            ),
            Tool("list_reminders", "List pending reminders", NoArgs, self.list_reminders, ["what are my reminders"]),
            Tool("cancel_reminder", "Cancel a pending reminder", CancelReminder, self.cancel_reminder, ["cancel the reminder to call mum"]),
        ]

    async def start(self, percy: Any) -> None:
        await super().start(percy)
        percy.bus.on("robot.telemetry", self._on_telemetry)
        percy.bus.on("robot.event", self._on_event)

    async def set_reminder(self, a: SetReminder) -> str:
        if a.on_return or not a.when:
            self.store.x(
                "INSERT INTO reminders(text, due, trigger, state, created) VALUES (?,?, 'on_return', 'pending', ?)",
                (a.text, None, time.time()),
            )
            return f"ok: I'll remind you to {a.text} when you're back"
        d = dateparser.parse(a.when, settings={"PREFER_DATES_FROM": "future", "RETURN_AS_TIMEZONE_AWARE": False})
        if d is None:
            return f"error: I couldn't understand when '{a.when}' is"
        self.store.x(
            "INSERT INTO reminders(text, due, trigger, state, created) VALUES (?,?, 'time', 'pending', ?)",
            (a.text, d.timestamp(), time.time()),
        )
        return f"ok: reminder at {d:%a %H:%M}: {a.text}"

    async def cancel_reminder(self, a: CancelReminder) -> str:
        rows = self.store.q("SELECT * FROM reminders WHERE state='pending' ORDER BY due")
        hit = next((r for r in rows if a.id is not None and r["id"] == a.id), None)
        if hit is None and a.text:
            hit = next((r for r in rows if a.text.lower() in r["text"].lower()), None)
        if hit is None:
            return "error: no such reminder"
        self.store.x("UPDATE reminders SET state='cancelled' WHERE id=?", (hit["id"],))
        return f"ok: cancelled the reminder to {hit['text']}"

    async def list_reminders(self, _: NoArgs) -> str:
        rows = self.store.q("SELECT * FROM reminders WHERE state='pending' ORDER BY due")
        return (
            "; ".join(
                f"{r['text']} ({'when you are back' if r['trigger'] == 'on_return' else time.strftime('%a %H:%M', time.localtime(r['due']))})"  # noqa: E501
                for r in rows
            )
            or "no reminders"
        )

    async def _snooze(self, reminder_id: int, seconds: float) -> None:
        self.store.x("UPDATE reminders SET state='pending', trigger='time', due=? WHERE id=?", (time.time() + seconds, reminder_id))

    async def _fire(self, r: Any) -> None:
        self.store.x("UPDATE reminders SET state='done' WHERE id=?", (r["id"],))
        await self.p.alerts.add("reminder", r["text"], "", partial(self._snooze, r["id"]), SNOOZE_S)
        await self.say(f"Reminder: {r['text']}.", "curious")

    async def tick(self, now: float) -> None:
        if self.hold:
            return
        for r in self.store.q("SELECT * FROM reminders WHERE state='pending' AND trigger='time' AND due <= ?", (time.time(),)):
            await self._fire(r)

    async def user_returned(self) -> None:
        if self.hold:
            return
        for r in self.store.q("SELECT * FROM reminders WHERE state='pending' AND trigger='on_return'"):
            await self._fire(r)

    async def _on_telemetry(self, t: m.Telemetry) -> None:
        was, self._present = self._present, t.user.present
        if was is False and t.user.present:
            await self.user_returned()

    async def _on_event(self, e: m.Event) -> None:
        if e.kind == "user.present":
            await self.user_returned()

    def panel(self) -> dict[str, Any]:
        return {
            "reminders": [
                {"id": r["id"], "text": r["text"], "due": r["due"], "trigger": r["trigger"]}
                for r in self.store.q("SELECT * FROM reminders WHERE state='pending' ORDER BY due")
            ]
        }
