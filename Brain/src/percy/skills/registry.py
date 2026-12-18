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
        self._task = asyncio.create_task(self._loop())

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
            n += 1
            if n % 4 == 0:
                await self._publish_panel()

    async def _publish_panel(self) -> None:
        merged: dict[str, Any] = {}
        for s in self.skills:
            for k, v in s.panel().items():
                merged.setdefault(k, []).extend(v) if isinstance(v, list) else merged.__setitem__(k, v)
        key = json.dumps(merged, sort_keys=True, default=str)
        if key == self._last_panel:
            return
        self._last_panel = key
        panel = m.PanelData(timers=merged.get("timers", []), alarms=merged.get("alarms", []), reminders=merged.get("reminders", []))
        self.p.bus.last["ui.panel"] = merged
        await self.p.hal.send("ui", m.Ui(kind="panel", panel=panel))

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

    async def call(self, name: str, args: dict[str, Any]) -> str:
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
