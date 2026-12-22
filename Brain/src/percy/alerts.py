"""AlertCenter: what is ringing right now (timers, alarms, reminders, messages), one at a time.

The robot shows a full-screen animation for the current alert (face mode `alert`, args "kind|title|detail") until it is
dismissed, snoozed or times out; the others wait in a queue. Dismiss from the panel, by voice or by patting the robot.
The face is refreshed every REFRESH_S and Unity drops an alert that stops being refreshed, so it can't get stuck there
when the brain goes away.
"""

from __future__ import annotations

import itertools
import re
import time
from collections.abc import Awaitable, Callable
from dataclasses import dataclass, field
from typing import TYPE_CHECKING, Any

from percy.protocol import models as m

if TYPE_CHECKING:
    from percy.app import Percy

REFRESH_S = 2.0
RING_EVERY_S = 4.0
QUIET_AFTER_SPEECH_S = 8.0  # don't chirp over the user or the answer
SHOW_S = {"alarm": 300.0, "timer": 120.0, "reminder": 60.0, "message": 12.0}
RINGS = ("alarm", "timer")
CLIPS = {"alarm": "alarm_ring", "timer": "timer_done", "reminder": "reminder_nudge", "message": "reminder_nudge"}
PATS = ("touch.pat", "touch.stroke", "touch.double_tap", "touch.hold")
STOP_WORDS = re.compile(
    r"^\W*(?:(?:hey )?percy\W+)?(?:please )?(stop|dismiss|quiet|be quiet|shut up|turn (?:it|that|the alarm|the timer) off|got it)\b"
)

Snooze = Callable[[float], Awaitable[None]]


@dataclass
class Alert:
    id: int
    kind: str
    title: str
    detail: str
    snooze: Snooze | None = None
    snooze_s: float = 0.0
    since: float = field(default_factory=time.time)
    shown: float | None = None  # monotonic time it reached the screen

    def view(self) -> dict[str, Any]:
        return {
            "id": self.id,
            "kind": self.kind,
            "title": self.title,
            "detail": self.detail,
            "since": self.since,
            "snooze_min": round(self.snooze_s / 60) if self.snooze else 0,
        }


def _arg(text: str) -> str:
    return " ".join(text.replace("|", "/").split())


class AlertCenter:
    def __init__(self, percy: Percy) -> None:
        self.p = percy
        self.queue: list[Alert] = []
        self._ids = itertools.count(1)
        self._next_face = self._next_ring = self._quiet_until = 0.0
        self.last_dismissed = -1e9
        percy.bus.on("robot.event", self._on_event)
        percy.bus.on("dialogue.heard", self._on_heard)

    @property
    def current(self) -> Alert | None:
        return self.queue[0] if self.queue else None

    def view(self) -> dict[str, Any] | None:
        return {**self.queue[0].view(), "waiting": len(self.queue) - 1} if self.queue else None

    async def add(self, kind: str, title: str, detail: str = "", snooze: Snooze | None = None, snooze_s: float = 0.0) -> Alert:
        a = Alert(next(self._ids), kind, _arg(title), _arg(detail), snooze, snooze_s)
        self.queue.append(a)
        if len(self.queue) == 1:
            await self._show(a)
        return a

    async def _show(self, a: Alert) -> None:
        now = time.monotonic()
        a.shown = now
        self._next_ring = now + RING_EVERY_S
        await self.p.hal.face("clip", name=CLIPS[a.kind])
        if a.kind in RINGS:
            await self.p.hal.sound("Alert", 1.0)
        await self._face(a, now)

    async def _face(self, a: Alert, now: float) -> None:
        self._next_face = now + REFRESH_S
        await self.p.hal.face("mode", mode="alert", args=f"{a.kind}|{a.title}|{a.detail}")

    async def tick(self) -> None:
        a, now = self.current, time.monotonic()
        if a is None or a.shown is None:
            return
        if now - a.shown > SHOW_S[a.kind]:
            self._log("alert.missed", a)
            await self._next()
            return
        if now >= self._next_face:
            await self._face(a, now)
        if a.kind in RINGS and now >= max(self._next_ring, self._quiet_until):
            self._next_ring = now + RING_EVERY_S
            await self.p.hal.sound("Alert", 1.0)

    async def dismiss(self, alert_id: int | None = None) -> bool:
        """Clear the current alert (or the one with this id: a tap on a stale screen must not clear the next one)."""
        a = self._find(alert_id)
        if a is None:
            return False
        self.last_dismissed = time.monotonic()
        self._log("alert.dismissed", a)
        await self._remove(a)
        return True

    async def snooze(self, alert_id: int | None = None, seconds: float | None = None) -> float | None:
        """Ring again later; returns the delay in seconds, or None when there is nothing to snooze."""
        a = self._find(alert_id)
        if a is None or a.snooze is None:
            return None
        delay = seconds or a.snooze_s
        await a.snooze(delay)
        self._log("alert.snoozed", a)
        await self._remove(a)
        return delay

    def _find(self, alert_id: int | None) -> Alert | None:
        return self.current if alert_id is None else next((a for a in self.queue if a.id == alert_id), None)

    async def _remove(self, a: Alert) -> None:
        if a is self.current:
            await self._next()
        else:
            self.queue.remove(a)

    async def _next(self) -> None:
        self.queue.pop(0)
        if self.queue:
            await self._show(self.queue[0])
        else:
            await self.p.hal.face("mode", mode="sleeping" if self.p.bus.last.get("dnd.active") else "eyes")

    def _log(self, kind: str, a: Alert) -> None:
        self.p.events.append({"time": time.strftime("%H:%M:%S"), "kind": kind, "detail": f"{a.kind}: {a.title}"})

    async def _on_event(self, e: m.Event) -> None:
        if e.kind in PATS:
            await self.dismiss()

    async def _on_heard(self, d: dict[str, Any]) -> None:
        self._quiet_until = time.monotonic() + QUIET_AFTER_SPEECH_S
        if STOP_WORDS.search(str(d.get("text", "")).lower()):
            await self.dismiss()
