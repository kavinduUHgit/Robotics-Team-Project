"""System prompt + compact context (spec 14): persona, time, people, room, battery, mood, timers/alarms/reminders,
top memories, camera labels, modes. Kept within ~900 tokens (chars / 4)."""

from __future__ import annotations

import datetime as dt
from pathlib import Path
from typing import TYPE_CHECKING, Any

if TYPE_CHECKING:
    from percy.app import Percy

PERSONA = (Path(__file__).parent / "prompts" / "persona.md").read_text()
MAX_TOKENS = 900


def approx_tokens(s: str) -> int:
    return len(s) // 4 + 1


def context_block(p: Percy, memories: list[dict[str, Any]], whisper: bool = False) -> str:
    now = dt.datetime.now()
    lines = [f"Now: {now:%A %d %B %Y, %H:%M}."]
    t = p.hal.telemetry
    if t is not None:
        who = p.people.present if getattr(p, "people", None) and p.people.present else ("someone" if t.user.present else "nobody")
        lines.append(f"At the desk: {who}.")
        lines.append(f"Room: {t.room.temp_c:.0f} °C, CO2 {t.room.co2:.0f} ppm, {t.room.lux:.0f} lux.")
        lines.append(f"You: battery {t.battery.pct:.0f} %{' charging' if t.battery.charging else ''}, mood {t.mood.label}, mode {t.mode}.")
    else:
        lines.append("Your body is disconnected right now (you can talk but not move).")
    panel = p.bus.last.get("ui.panel") or {}
    for key in ("timers", "alarms", "reminders"):
        items = panel.get(key) or []
        if items:
            desc = ", ".join(str(i.get("label") or i.get("text")) for i in items[:3])
            lines.append(f"{key.capitalize()}: {desc}.")
    labels = p.bus.last.get("vision.labels")
    if labels:
        lines.append("You can see: " + ", ".join(labels[:3]) + ".")
    if memories:
        lines.append("You remember: " + " | ".join(m["text"] for m in memories[:5]))
    modes = [
        m
        for m, on in (
            ("whisper mode (keep it very short and quiet)", whisper),
            ("focus mode", bool(p.bus.last.get("focus.active"))),
            ("privacy mode", not p.cfg.privacy.camera),
        )
        if on
    ]
    if modes:
        lines.append("Modes: " + ", ".join(modes) + ".")
    return "\n".join(lines)


def system_prompt(p: Percy, memories: list[dict[str, Any]], whisper: bool = False) -> str:
    s = PERSONA + "\n\nContext:\n" + context_block(p, memories, whisper)
    while approx_tokens(s) > MAX_TOKENS and memories:
        memories = memories[:-1]
        s = PERSONA + "\n\nContext:\n" + context_block(p, memories, whisper)
    return s
