"""Skill registry: starts skills, ticks them at 4 Hz, picks tools for the LLM, publishes the panel to the robot."""

from __future__ import annotations

import asyncio
import json
from typing import TYPE_CHECKING, Any

import numpy as np
import structlog

from percy.protocol import models as m
from percy.skills.base import Skill, Tool

if TYPE_CHECKING:
    from percy.app import Percy

_log = structlog.get_logger("skills")
ALWAYS = ("express", "remember")
ROBOT_PANEL_ROWS, ROBOT_PANEL_TODOS = 5, 20  # the Unity HUD is small; the web panel gets everything


# F10 pi-realistic timing (matches config/profiles/pi_realistic.yaml).
PI_TOK_S, PI_VISION_FPS, LAPTOP_VISION_FPS = 8.0, 3.0, 5.0


class Registry:
    def __init__(self, percy: Percy) -> None:
        self.p = percy
        self.skills: list[Skill] = []
        self.tools: dict[str, Tool] = {}
        self._vecs: np.ndarray | None = None
        self._names: list[str] = []
        self._task: asyncio.Task[None] | None = None
        self._last_panel = ""
        self.online = False
        self.conversation: dict[str, Any] = {}
        self._panel_dirty = False

    def add(self, skill: Skill) -> None:
        self.skills.append(skill)
        for t in skill.tools():
            self.tools[t.name] = t
        self._vecs = None

    async def add_live(self, skill: Skill) -> None:
        """Register and start a skill after the registry is running (companion module)."""
        self.add(skill)
        await skill.start(self.p)
        if getattr(self.p, "brain", None) is not None and hasattr(self.p.brain, "refresh_classifier"):
            self.p.brain.refresh_classifier()

    async def start(self) -> None:
        for s in self.skills:
            await s.start(self.p)
        self._hook_conversation()
        self.p.bus.on("ui.input", self._on_ui)
        self._task = asyncio.create_task(self._loop())

    async def _on_ui(self, u: Any) -> None:
        """Unity control panel buttons: Take photo, cancel timer/alarm by label."""
        panel, value = getattr(u, "panel", ""), getattr(u, "value", "")
        if panel == "camera" and value == "photo" and "take_photo" in self.tools:
            await self.call("take_photo", {})
        elif panel == "profile":
            # F10: emulate the Pi 5's slower LLM and vision (timing only; the pipeline is the same).
            pi = value == "pi_realistic"
            self.p.cfg.llm.pi_realistic_tok_s = PI_TOK_S if pi else 0.0
            self.p.cfg.vision.fps = PI_VISION_FPS if pi else LAPTOP_VISION_FPS
            llm = getattr(self.p.brain, "llm", None) if self.p.brain is not None else None
            if llm is not None:
                llm.pi_tok_s = self.p.cfg.llm.pi_realistic_tok_s
            _log.info("profile.timing", pi_realistic=pi)
        elif panel == "timers" and value.startswith("cancel:"):
            _, kind, label = (value.split(":", 2) + ["", ""])[:3]
            tool = {"timer": "cancel_timer", "alarm": "cancel_alarm"}.get(kind)
            if tool in self.tools:
                await self.call(tool, {"label": label or None})

    async def _loop(self) -> None:
        loop = asyncio.get_running_loop()
        n = 0
        while True:
            await asyncio.sleep(0.25)
            now = loop.time()
            for s in self.skills:
                try:
                    await s.tick(now)
                except Exception:
                    _log.exception("skill.tick_failed", skill=s.name)
            try:
                await self.p.alerts.tick()
            except Exception:
                _log.exception("alerts.tick_failed")
            n += 1
            if n % 4 == 0 or self._panel_dirty:
                self._panel_dirty = False
                await self._publish_panel()

    async def _publish_panel(self) -> None:
        merged: dict[str, Any] = {}
        for s in self.skills:
            for k, v in s.panel().items():
                merged.setdefault(k, []).extend(v) if isinstance(v, list) else merged.__setitem__(k, v)
        conv = self.conversation
        key = json.dumps([merged, conv], sort_keys=True, default=str)
        if key == self._last_panel:
            return
        self._last_panel = key
        panel = m.PanelData(
            timers=merged.get("timers", []),
            alarms=merged.get("alarms", [])[:ROBOT_PANEL_ROWS],
            reminders=merged.get("reminders", [])[:ROBOT_PANEL_ROWS],
            todos=merged.get("todos", [])[:ROBOT_PANEL_TODOS],
            transcript=conv.get("transcript"),
            intent=conv.get("intent"),
            chat_line=conv.get("chat_line"),
            latency=conv.get("latency", {}),
        )
        self.p.bus.last["ui.panel"] = merged
        await self.p.hal.send("ui", m.Ui(kind="panel", panel=panel))

    def refresh_panel(self) -> None:
        """Publish the panel on the next loop step (something changed outside the tools)."""
        self._panel_dirty = True

    def select(self, query: str, k: int = 6) -> list[Tool]:
        """Top-k tools by similarity to the query, plus the always-on ones; online-only tools only when online."""
        avail = [t for t in self.tools.values() if self.online or not t.online_only]
        if self._vecs is None or len(self._names) != len(avail):
            self._names = [t.name for t in avail]
            texts = [f"{t.name.replace('_', ' ')}: {t.description}. " + " ".join(t.examples) for t in avail]
            self._vecs = self.p.store.emb.embed(texts)
        q = self.p.store.emb.one(query)
        order = np.argsort(-(self._vecs @ q))
        picked = [self._names[i] for i in order[:k]]
        for a in ALWAYS:
            if a in self.tools and a not in picked:
                picked.append(a)
        return [self.tools[n] for n in picked]

    def note(self, **kw: Any) -> None:
        """Conversation fields for the Unity panel (transcript, intent, chat_line, tool, latency); pushed promptly."""
        self.conversation.update({k: v for k, v in kw.items() if v is not None})
        self._panel_dirty = True

    def _hook_conversation(self) -> None:
        bus = self.p.bus
        bus.on("dialogue.heard", lambda d: self.note(transcript=str(d.get("text", ""))[:200], chat_line=""))
        bus.on("dialogue.intent", lambda d: self.note(intent=f"{d['intent']} · rules" if d.get("intent") else "→ LLM"))
        bus.on(
            "dialogue.reply",
            lambda d: self.note(chat_line=(self.conversation.get("chat_line", "") + " " + str(d.get("text", ""))).strip()[-300:]),
        )

        def done(d: dict[str, Any]) -> None:
            tr = d.get("trace")
            if tr is not None and getattr(tr, "marks", None):
                self.note(latency={k: float(v) for k, v in tr.marks.items()})

        bus.on("dialogue.done", done)

    async def call(self, name: str, args: dict[str, Any], route: str = "LLM") -> str:
        """Run a tool. `route` (rules / classifier 0.83 / LLM) is shown with the intent on the Unity panel."""
        self.note(intent=f"tool: {name} · {route}")
        t = self.tools.get(name)
        if t is None:
            return f"error: no tool named {name}"
        if t.online_only and not self.online:
            return "error: that needs the internet and I'm offline"
        _log.info("tool.call", tool=name, args=args)
        try:
            return await t.call(args)
        except Exception as e:
            _log.exception("tool.failed", tool=name)
            return f"error: {name} failed ({e})"
