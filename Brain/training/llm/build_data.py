"""LLM LoRA dataset (spec 18.2): ~1,200 synthetic chat examples in mlx-lm "chat" format with tools.

- 300 gold persona: brevity (≤ 28 words), emotion tags, honesty about tools, refusals (unsafe / medical / off-desk).
- 600 tool use from the real tool schemas (every call validated with the tool's pydantic model), with a tool result
  and a short tagged confirmation.
- 300 multi-turn (context carried across turns, follow-ups, corrections).
Split 80/10/10 → data/{train,valid,test}.jsonl. Deterministic (seed). Synthetic data only.
"""

from __future__ import annotations

import argparse
import json
import random
from collections.abc import Callable
from pathlib import Path
from typing import Any

from percy.dialogue.persona import PERSONA as SYSTEM_BASE
from percy.skills.base import NoArgs, Tool
from training.llm import tool_cases
from training.llm.gold import GOLD, MULTI

HERE = Path(__file__).parent
DATA = HERE / "data"
N_GOLD, N_TOOLS, N_MULTI = 300, 600, 300


def all_tools() -> dict[str, Tool]:
    """Instantiate every skill (without starting it) to read its tool schemas."""
    import importlib
    import inspect
    import pkgutil

    import percy.skills as pkg
    from percy.skills.base import Skill

    tools: dict[str, Tool] = {}
    for m in pkgutil.iter_modules(pkg.__path__):
        if m.name in ("base", "registry"):
            continue
        mod = importlib.import_module(f"percy.skills.{m.name}")
        for _, cls in inspect.getmembers(mod, inspect.isclass):
            if issubclass(cls, Skill) and cls is not Skill and cls.__module__ == mod.__name__:
                for t in cls().tools():
                    tools.setdefault(t.name, t)
    return tools


def schema(t: Tool) -> dict[str, Any]:
    params = {"type": "object", "properties": {}} if t.args is NoArgs else t.args.model_json_schema()
    params.pop("title", None)
    return {"type": "function", "function": {"name": t.name, "description": t.description, "parameters": params}}


def tool_example(
    rng: random.Random, tools: dict[str, Tool], gen: Callable[[random.Random], tuple[str, str, dict[str, Any], str, str]]
) -> dict[str, Any]:
    user, name, args, result, reply = gen(rng)
    t = tools[name]
    if t.args is not NoArgs:
        t.args.model_validate(args)  # schema-validated: a bad generator fails the build
    picked = [schema(t)] + [schema(x) for x in rng.sample([x for x in tools.values() if x.name != name], 5)]
    rng.shuffle(picked)
    return {
        "messages": [
            {"role": "system", "content": SYSTEM_BASE},
            {"role": "user", "content": user},
            {"role": "assistant", "content": "", "tool_calls": [{"type": "function", "function": {"name": name, "arguments": args}}]},
            {"role": "tool", "content": result},
            {"role": "assistant", "content": reply},
        ],
        "tools": picked,
    }


def chat_example(turns: list[tuple[str, str]]) -> dict[str, Any]:
    msgs: list[dict[str, Any]] = [{"role": "system", "content": SYSTEM_BASE}]
    for u, a in turns:
        msgs += [{"role": "user", "content": u}, {"role": "assistant", "content": a}]
    return {"messages": msgs}


def build(seed: int = 11) -> dict[str, int]:
    rng = random.Random(seed)
    tools = all_tools()
    rows: list[dict[str, Any]] = []
    gold = [chat_example([g]) for g in GOLD]
    rows += [gold[i % len(gold)] if i < len(gold) else chat_example([tool_cases.vary(rng, *GOLD[i % len(GOLD)])]) for i in range(N_GOLD)]
    gens = tool_cases.GENERATORS
    for i in range(N_TOOLS):
        rows.append(tool_example(rng, tools, gens[i % len(gens)]))
    for i in range(N_MULTI):
        rows.append(chat_example(MULTI[i % len(MULTI)] if i < len(MULTI) else [tool_cases.vary(rng, *t) for t in MULTI[i % len(MULTI)]]))
    for r in rows:  # brevity check on every assistant reply
        for msg in r["messages"]:
            if msg["role"] == "assistant" and msg.get("content"):
                assert len(msg["content"].split()) <= 28, msg["content"]
    rng.shuffle(rows)
    n = len(rows)
    splits = {"train": rows[: int(n * 0.8)], "valid": rows[int(n * 0.8) : int(n * 0.9)], "test": rows[int(n * 0.9) :]}
    DATA.mkdir(exist_ok=True)
    for k, v in splits.items():
        (DATA / f"{k}.jsonl").write_text("\n".join(json.dumps(x, ensure_ascii=False) for x in v) + "\n")
    counts = {k: len(v) for k, v in splits.items()}
    print(f"{n} examples {counts} → {DATA}")
    return counts


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--seed", type=int, default=11)
    build(ap.parse_args().seed)
