"""Dialogue manager: transcript → fast intent → robot actions + reply; otherwise the LLM (P9) or a fallback.

Listens on `audio.transcript` ({text, source, trace?}); publishes `dialogue.reply` ({text, emotion, trace?}) for the
voice module to speak, `dialogue.intent` for the panels, and drives the robot through the HAL.
"""

from __future__ import annotations

import asyncio
import time
from collections.abc import Awaitable, Callable
from typing import TYPE_CHECKING, Any

import structlog

from percy.dialogue.intents import Intent, match

if TYPE_CHECKING:
    from percy.app import Percy

_log = structlog.get_logger("dialogue")
TRIP_TIMEOUT_S = 120.0  # one place: it may have to look for the object first
SlowPath = Callable[[str, dict[str, Any]], Awaitable[None]]


class DialogueModule:
    name = "dialogue"

    def __init__(self) -> None:
        self.percy: Percy | None = None
        self.slow_path: SlowPath | None = None  # set by the LLM layer (P9)
        # An active game or guided flow may take the user's words first (returns True when it handled them).
        self.interceptor: Callable[[str], Awaitable[bool]] | None = None
        self.history: list[dict[str, str]] = []
        self._trip: asyncio.Task[None] | None = None

    async def start(self, percy: Percy) -> None:
        self.percy = percy
        percy.bus.on("audio.transcript", self.on_transcript)
        percy.bus.on("ui.input", self.on_ui_input)
        percy.modules.set("intents", "available")
        try:  # P9: the LLM layer attaches itself if present
            from percy.dialogue.llm_layer import attach

            await attach(self, percy)
        except ImportError:
            percy.modules.set("llm", "off", "not installed yet")

    async def stop(self) -> None:
        return None

    async def on_ui_input(self, u: Any) -> None:
        """Typed lines from Unity (Demo Director, chat box): ui.input panel "say", kind text → same path as speech."""
        if getattr(u, "panel", None) == "say" and getattr(u, "kind", None) == "text" and str(u.value).strip():
            trace = self.percy.latency.start("typed") if self.percy is not None else None
            await self.on_transcript({"text": str(u.value), "source": "typed", "trace": trace})

    async def on_transcript(self, msg: dict[str, Any]) -> None:
        text = str(msg.get("text", "")).strip()
        if not text or self.percy is None:
            return
        # Spoken or typed, everything heard goes through here: the panel's "you:" line follows this topic.
        await self.percy.bus.publish("dialogue.heard", {"text": text, "source": msg.get("source", "voice")})
        trace = msg.get("trace")
        intent = match(text)
        if trace is not None:
            trace.mark("intent")
        if self.interceptor is not None and (intent is None or intent.name not in ("stop", "mute")) and await self.interceptor(text):
            if trace is not None:
                await self.percy.bus.publish("dialogue.done", {"trace": trace})
            return
        await self.percy.bus.publish("dialogue.intent", {"text": text, "intent": intent.name if intent else None})
        self.history.append({"role": "user", "content": text})
        if intent is not None:
            await self.execute(intent, trace)
        elif self.slow_path is not None:
            await self.slow_path(text, msg)
        else:
            await self.reply("Sorry, I can only do simple commands until my thinking module is installed.", "confused", trace)

    async def execute(self, intent: Intent, trace: Any = None) -> None:
        assert self.percy is not None
        p = self.percy
        _log.info("intent", name=intent.name, slots=intent.slots)
        if intent.control:
            await p.bus.publish("voice.control", intent.control)
        if intent.control == "cancel":
            await p.hal.cancel_all("user said stop")
        if intent.face:
            await p.hal.face(**intent.face)
        if intent.trip:
            self._trip = asyncio.create_task(self._go(intent))
        for a in [] if intent.trip else intent.actions:
            h = await p.hal.request_action(a.type, a.args, priority=a.priority, source="voice")
            if trace is not None:
                trace.mark("action_started")
            _log.info("action.sent", type=a.type, id=h.action_id, status=h.status)
        reply = intent.reply
        if reply == "__time__":
            reply = time.strftime("It's %-I:%M %p.")
        if reply:
            await self.reply(reply, intent.emotion, trace)
        elif trace is not None:
            await p.bus.publish("dialogue.done", {"trace": trace})

    async def _go(self, intent: Intent) -> None:
        """Visit the places one after the other. Stop, or any newer command, ends the trip; a failure is said out loud."""
        assert self.percy is not None
        for a, name in zip(intent.actions, intent.trip, strict=True):
            h = await self.percy.hal.request_action(a.type, a.args, priority=a.priority, timeout_s=TRIP_TIMEOUT_S, source="voice")
            r = await h.result()
            _log.info("trip", place=name, status=r.status, detail=r.detail)
            if r.status in ("cancelled", "preempted"):
                return
            if r.status != "succeeded":
                why = "my body isn't connected" if r.detail == "robot offline" else f"I couldn't get to {name}"
                await self.reply(f"Sorry, {why}.", "sad")
                return

    async def reply(self, text: str, emotion: str = "neutral", trace: Any = None) -> None:
        assert self.percy is not None
        self.history.append({"role": "assistant", "content": text})
        self.history = self.history[-20:]
        await self.percy.bus.publish("dialogue.reply", {"text": text, "emotion": emotion, "trace": trace})
