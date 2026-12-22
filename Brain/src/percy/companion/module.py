"""CompanionModule: proactive, polite behaviours driven by the robot's telemetry and events.

- Comfort nudges (F20): CO₂ > 1200 ppm or temperature < 18 °C, at most once per 30 min, never during focus/DND.
- Break & hydration (F23): after 50 min of continuous presence; "snooze" delays 10 min; respects DND/focus.
- Morning briefing (F24): first time the user is present after 06:00 each day (or "good morning").
- Do not disturb (F25): mic muted, LEDs off, reminders held until "I'm back".
- Notifications (F26): POST /notify → turn to the user, icon, "message from X"; content read only when asked.
- Battery (F38) / thermal (F39) care: spoken lines on battery.low / docked+charging / thermal.throttle.
- Mood (F28): talking to the robot nudges social; long neglect lets it drift (Unity owns mood).
"""

from __future__ import annotations

import asyncio
import datetime as dt
import re
import time
from typing import TYPE_CHECKING, Any

import structlog

from percy.protocol import models as m

if TYPE_CHECKING:
    from percy.app import Percy

_log = structlog.get_logger("companion")
NUDGE_GAP_S = 30 * 60
BREAK_AFTER_S = 50 * 60


class CompanionModule:
    name = "companion"

    def __init__(self) -> None:
        self.p: Percy | None = None
        self.dnd = False
        self.present_since: float | None = None
        self.last_nudge: dict[str, float] = {}
        self.break_snooze_until = 0.0
        self.briefed_on: dt.date | None = None
        self.notifications: list[dict[str, str]] = []
        self._present = False

    async def start(self, percy: Percy) -> None:
        self.p = percy
        percy.companion = self  # type: ignore[attr-defined]
        if percy.skills is not None:
            from percy.skills.focus import FocusSkill
            from percy.skills.games_skill import GamesSkill
            from percy.skills.music import MusicSkill
            from percy.skills.weather import WeatherSkill

            for s in (FocusSkill(), GamesSkill(), MusicSkill(), WeatherSkill()):
                await percy.skills.add_live(s)
        percy.bus.on("robot.telemetry", self._on_telemetry)
        percy.bus.on("robot.event", self._on_event)
        percy.bus.on("audio.transcript", self._on_text)
        percy.bus.on("dialogue.reply", lambda _: asyncio.create_task(self._nudge_mood(social=0.03)))
        percy.modules.set("companion", "available")
        asyncio.create_task(self._loop())

    async def stop(self) -> None:
        return None

    # ------------------------------------------------------------------ helpers
    @property
    def busy(self) -> bool:
        assert self.p is not None
        return self.dnd or bool(self.p.bus.last.get("focus.active"))

    async def say(self, text: str, emotion: str = "neutral") -> None:
        assert self.p is not None
        await self.p.bus.publish("dialogue.reply", {"text": text, "emotion": emotion})

    def _due(self, key: str, gap: float = NUDGE_GAP_S) -> bool:
        now = time.monotonic()
        if now - self.last_nudge.get(key, -1e9) < gap:
            return False
        self.last_nudge[key] = now
        return True

    async def _nudge_mood(self, social: float = 0.0, curiosity: float = 0.0, reason: str = "interaction") -> None:
        assert self.p is not None
        await self.p.hal.send("mood.nudge", m.MoodNudge(social=social, curiosity=curiosity, reason=reason))

    # ------------------------------------------------------------------ inputs
    async def _on_telemetry(self, t: m.Telemetry) -> None:
        now = time.monotonic()
        if t.user.present and not self._present:
            self.present_since = now
            await self._maybe_brief()
        elif not t.user.present:
            self.present_since = None
        self._present = t.user.present
        if self.busy:
            return
        if t.room.co2 > 1200 and self._due("co2"):
            await self.p.hal.face("overlay", name="sweat", seconds=3)  # type: ignore[union-attr]
            await self.say(f"The air's getting stuffy, {t.room.co2:.0f} ppm of CO2. Maybe open a window?", "curious")
        elif t.room.temp_c < 18 and self._due("cold"):
            await self.p.hal.face("clip", name="cold_brr")  # type: ignore[union-attr]
            await self.say(f"Brr, it's only {t.room.temp_c:.0f} degrees in here.", "sad")
        if (
            self.present_since
            and now - self.present_since > BREAK_AFTER_S
            and now > self.break_snooze_until
            and self._due("break", BREAK_AFTER_S)
        ):
            await self.p.hal.face("clip", name="break_stretch")  # type: ignore[union-attr]
            await self.say("You've been at it for nearly an hour. Time for a stretch and a glass of water?", "happy")
            self.present_since = now

    async def _on_event(self, e: m.Event) -> None:
        assert self.p is not None
        if e.kind == "battery.low" and self._due("battery", 600):
            await self.say("My battery's getting low, so I'm heading home to charge.", "sleepy")
        elif e.kind == "battery.critical":
            await self.say("Battery critical! Going home now.", "scared")
        elif e.kind == "docked" and self.p.hal.telemetry and self.p.hal.telemetry.battery.pct < 50 and self._due("charging", 600):
            await self.say("Ahh, that's better. Charging up.", "happy")
        elif e.kind == "thermal.throttle" and self._due("hot", 600):
            await self.say("Phew, I'm running hot. I'll take it easy for a bit.", "sad")
            vis = getattr(self.p, "vision", None)
            if vis is not None:
                self.p.cfg.vision.fps = max(2.0, self.p.cfg.vision.fps / 2)  # thinking lighter while hot
        elif e.kind == "phone.heard" and not self.busy and self._due("phone", 20):
            # The robot heard a ringtone itself (mic array): the detail says which side ("… on my left").
            await self.say(f"{e.detail or 'I hear your phone'}. I'll find it!", "surprised")
        elif e.kind == "phone.alert":
            await self.say("Found it! Your phone is ringing, right here.", "excited")
        elif e.kind in ("touch.pat", "touch.stroke"):
            await self._nudge_mood(social=0.05, reason="petting")

    async def _on_text(self, msg: dict[str, Any]) -> None:
        t = str(msg.get("text", "")).lower()
        if re.search(r"\b(do not disturb|don't disturb me|dnd)\b", t):
            await self.set_dnd(True)
        elif re.search(r"\b(i'm back|i am back|back now)\b", t) and self.dnd:
            await self.set_dnd(False)
        elif re.search(r"\bgood morning\b", t):
            self.briefed_on = None
            await self._maybe_brief(force=True)
        elif re.search(r"\b(snooze|later)\b", t) and time.monotonic() - self.last_nudge.get("break", -1e9) < 120:
            self.break_snooze_until = time.monotonic() + 600
        elif re.search(r"\bread (it|the message|my message)\b", t) and self.notifications:
            n = self.notifications.pop(0)
            await self.say(f"From {n['app']}: {n['title']}. {n['body']}"[:240])

    # ------------------------------------------------------------------ features
    async def set_dnd(self, on: bool) -> None:
        assert self.p is not None
        self.dnd = on
        self.p.bus.last["dnd.active"] = on
        rem = next((s for s in (self.p.skills.skills if self.p.skills else []) if s.name == "reminders"), None)
        if rem is not None:
            rem.hold = on  # type: ignore[attr-defined]
        await self.p.bus.publish("voice.control", "mute" if on else "unmute")
        if on:
            await self.p.hal.led("off")
            await self.p.hal.face("mode", mode="sleeping")
        else:
            await self.p.hal.face("mode", mode="eyes")
            await self.say("Welcome back!", "happy")
            if rem is not None:
                await rem.user_returned()  # type: ignore[attr-defined]
            if self.notifications:
                await self.say(
                    f"You have {len(self.notifications)} new message{'s' * (len(self.notifications) > 1)}. Say read it to hear them."
                )

    async def _maybe_brief(self, force: bool = False) -> None:
        assert self.p is not None
        now = dt.datetime.now()
        if self.busy or (not force and (now.hour < 6 or now.hour >= 12)) or self.briefed_on == now.date():
            return
        self.briefed_on = now.date()
        parts = [f"Good morning{', ' + self.p.people.present if self.p.people and self.p.people.present else ''}!"]
        panel = self.p.bus.last.get("ui.panel") or {}
        if panel.get("alarms"):
            parts.append(f"You have {len(panel['alarms'])} alarm{'s' * (len(panel['alarms']) > 1)} set.")
        if panel.get("reminders"):
            parts.append("Reminders today: " + ", ".join(r["text"] for r in panel["reminders"][:2]) + ".")
        t = self.p.hal.telemetry
        if t is not None:
            parts.append(f"It's {t.room.temp_c:.0f} degrees in here and my battery is at {t.battery.pct:.0f} percent.")
        weather = next((s for s in (self.p.skills.skills if self.p.skills else []) if s.name == "weather"), None)
        if weather is not None and self.p.skills.online:
            try:
                w = await weather.forecast_text("today")  # type: ignore[attr-defined]
                if w and not w.startswith("error"):
                    parts.append(w)
            except Exception:
                pass
        await self.p.hal.face("clip", name="greet_morning")
        await self.say(" ".join(parts), "happy")

    async def notify(self, app: str, title: str, body: str) -> dict[str, Any]:
        """F26: announce without reading the content; held during DND/focus."""
        assert self.p is not None
        self.notifications.append({"app": app[:40], "title": title[:80], "body": body[:400]})
        self.notifications = self.notifications[-20:]
        if self.busy:
            return {"held": True}
        await self.p.hal.request_action("track_face", {"seconds": 4}, priority=55, source="skill")
        await self.p.alerts.add("message", title[:80] or app[:40], app[:40] if title else "")
        await self.say(f"You've got a message from {app[:40]}.", "curious")
        return {"announced": True}

    async def _loop(self) -> None:
        while True:
            await asyncio.sleep(30)
            # Online check for weather / web tools (a HEAD to a public API; no personal data sent).
            if self.p is not None and self.p.skills is not None:
                self.p.skills.online = self.p.cfg.online.enabled and await _online()


async def _online() -> bool:
    import httpx

    try:
        async with httpx.AsyncClient(timeout=1.5) as c:
            r = await c.head("https://api.open-meteo.com/v1/forecast")
            return r.status_code < 500
    except Exception:
        return False
