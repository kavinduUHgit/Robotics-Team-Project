"""Alarms (F7): time of day, optional repeat (daily / weekdays / weekends), snooze 9 min, persisted over restarts."""

from __future__ import annotations

import datetime as dt
from typing import Any

import dateparser
from pydantic import BaseModel, Field

from percy.skills.base import NoArgs, Skill, Tool

SNOOZE_S = 9 * 60


class SetAlarm(BaseModel):
    time: str = Field(..., description="time of day, e.g. '07:30' or '7:30 am'")
    label: str = Field("alarm", description="optional name")
    repeat: str = Field("none", description="none, daily, weekdays or weekends")


class CancelAlarm(BaseModel):
    label: str | None = None


def parse_hhmm(text: str) -> str | None:
    d = dateparser.parse(text, settings={"PREFER_DATES_FROM": "future"})
    return d.strftime("%H:%M") if d else None


def next_fire(hhmm: str, repeat: str, after: dt.datetime) -> dt.datetime:
    h, mi = (int(x) for x in hhmm.split(":"))
    cand = after.replace(hour=h, minute=mi, second=0, microsecond=0)
    if cand <= after:
        cand += dt.timedelta(days=1)
    for _ in range(8):
        wd = cand.weekday()
        if repeat == "weekdays" and wd >= 5 or repeat == "weekends" and wd < 5:
            cand += dt.timedelta(days=1)
            continue
        break
    return cand


class AlarmsSkill(Skill):
    name = "alarms"

    def __init__(self) -> None:
        super().__init__()
        self.ringing: int | None = None

    def tools(self) -> list[Tool]:
        return [
            Tool(
                "set_alarm",
                "Set an alarm for a time of day",
                SetAlarm,
                self.set_alarm,
                ["wake me up at 7", "set an alarm for 6:30 tomorrow", "alarm every weekday at 8"],
            ),
            Tool("cancel_alarm", "Cancel an alarm", CancelAlarm, self.cancel_alarm, ["cancel my alarm", "delete the morning alarm"]),
            Tool("list_alarms", "List alarms", NoArgs, self.list_alarms, ["what alarms do I have"]),
        ]

    async def set_alarm(self, a: SetAlarm) -> str:
        hhmm = parse_hhmm(a.time)
        if hhmm is None:
            return f"error: I couldn't understand the time '{a.time}'"
        rep = a.repeat if a.repeat in ("none", "daily", "weekdays", "weekends") else "none"
        nxt = next_fire(hhmm, rep, dt.datetime.now())
        self.store.x("INSERT INTO alarms(label, hhmm, repeat, next, enabled) VALUES (?,?,?,?,1)", (a.label, hhmm, rep, nxt.timestamp()))
        return f"ok: alarm '{a.label}' at {hhmm}{'' if rep == 'none' else ' ' + rep}, next {nxt:%a %H:%M}"

    async def cancel_alarm(self, a: CancelAlarm) -> str:
        rows = self.store.q("SELECT * FROM alarms WHERE enabled=1")
        hit = [r for r in rows if not a.label or a.label.lower() in r["label"].lower()]
        for r in hit:
            self.store.x("UPDATE alarms SET enabled=0 WHERE id=?", (r["id"],))
        return f"ok: cancelled {len(hit)} alarm(s)" if hit else "no matching alarms"

    async def list_alarms(self, _: NoArgs) -> str:
        rows = self.store.q("SELECT * FROM alarms WHERE enabled=1 ORDER BY next")
        return "; ".join(f"{r['label']} at {r['hhmm']} ({r['repeat']})" for r in rows) or "no alarms set"

    async def snooze(self) -> str:
        if self.ringing is None:
            return "nothing is ringing"
        self.store.x("UPDATE alarms SET next=?, enabled=1 WHERE id=?", (dt.datetime.now().timestamp() + SNOOZE_S, self.ringing))
        self.ringing = None
        return "ok: snoozed for 9 minutes"

    async def dismiss(self) -> None:
        self.ringing = None

    async def tick(self, now: float) -> None:
        t = dt.datetime.now()
        for r in self.store.q("SELECT * FROM alarms WHERE enabled=1 AND next <= ?", (t.timestamp(),)):
            self.ringing = r["id"]
            if r["repeat"] == "none":
                self.store.x("UPDATE alarms SET enabled=0 WHERE id=?", (r["id"],))
            else:
                self.store.x("UPDATE alarms SET next=? WHERE id=?", (next_fire(r["hhmm"], r["repeat"], t).timestamp(), r["id"]))
            await self.p.hal.face("clip", name="alarm_ring")
            await self.p.hal.sound("Alert", 1.0)
            await self.say(
                f"It's {r['hhmm']}. {'Your ' + r['label'] + ' alarm!' if r['label'] != 'alarm' else 'Time to get up!'} Say snooze for nine more minutes.",  # noqa: E501
                "excited",
            )

    def panel(self) -> dict[str, Any]:
        return {
            "alarms": [
                {"id": r["id"], "label": r["label"], "time": r["hhmm"], "repeat": r["repeat"]}
                for r in self.store.q("SELECT * FROM alarms WHERE enabled=1 ORDER BY next LIMIT 5")
            ]
        }
