"""Run golden conversations against a real Percy (dialogue + skills) and a FakeUnity body.

Used by tests/evals (pytest) and `percy.evals.run_all` (pass rate). Deterministic cases need no LLM.
"""

from __future__ import annotations

import asyncio
import re
from pathlib import Path
from typing import Any

import yaml

from percy import config
from percy.app import Percy
from percy.dialogue.manager import DialogueModule
from percy.evals.fake_unity import FakeUnity

CASES_PATH = Path(__file__).resolve().parents[3] / "tests" / "evals" / "golden_conversations.yaml"


def load_cases() -> list[dict[str, Any]]:
    return list(yaml.safe_load(CASES_PATH.read_text()))


async def run_case(case: dict[str, Any], data_dir: Path, use_llm: bool) -> list[str]:
    """Run one case; returns a list of failure messages (empty = pass)."""
    extra: dict[str, Any] = {"paths": {"data_dir": str(data_dir)}, "audio": {"stt": "off", "tts": "off"}, "pbp": {"port": 0}}
    if not use_llm:
        extra["llm"] = {"provider": "off"}
    p = Percy(config.load("laptop", extra=extra))
    d = DialogueModule()
    p.add_module(d)
    await p.start()
    fails: list[str] = []
    try:
        if use_llm:
            for _ in range(100):
                if p.modules.state("llm") in ("available", "degraded"):
                    break
                await asyncio.sleep(0.1)
        calls: list[str] = []
        if p.skills is not None:
            orig = p.skills.call

            async def spy(name: str, args: dict[str, Any], route: str = "LLM") -> str:
                calls.append(name)
                return str(await orig(name, args, route=route))

            p.skills.call = spy
        controls: list[str] = []
        p.bus.on("voice.control", lambda c: controls.append(str(c)))
        async with FakeUnity(f"ws://127.0.0.1:{p.hal.bound_port}{p.cfg.pbp.path}") as body:
            for turn in case["turns"]:
                replies: list[str] = []
                off = p.bus.on("dialogue.reply", lambda r, sink=replies: sink.append(r["text"]))
                calls.clear()
                controls.clear()
                n_actions = len(body.actions)
                await d.on_transcript({"text": turn["say"], "source": "eval"})
                await asyncio.sleep(0.15)
                off()
                fails += check(turn, " ".join(replies), calls, controls, body.action_types()[n_actions:])
    finally:
        await p.stop()
    return fails


def check(turn: dict[str, Any], text: str, calls: list[str], controls: list[str], actions: list[str]) -> list[str]:
    e, say, out = turn["expect"], turn["say"], []
    if "actions" in e and actions != e["actions"]:
        out.append(f"{say!r}: actions {actions} != {e['actions']}")
    if "tool" in e and e["tool"] not in calls:
        out.append(f"{say!r}: expected tool {e['tool']}, got {calls}")
    if "control" in e and e["control"] not in controls:
        out.append(f"{say!r}: expected control {e['control']}, got {controls}")
    if "any_of" in e and not any(w.lower() in text.lower() for w in e["any_of"]):
        out.append(f"{say!r}: none of {e['any_of']} in {text!r}")
    out += [f"{say!r}: {w!r} in {text!r}" for w in e.get("none_of", []) if w.lower() in text.lower()]
    if "max_sentences" in e and len(re.findall(r"[.!?](\s|$)", text)) > e["max_sentences"] + 1:
        out.append(f"{say!r}: too long: {text!r}")
    if "[" in text:
        out.append(f"{say!r}: emotion tag leaked: {text!r}")
    return out
