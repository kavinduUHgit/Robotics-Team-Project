"""A/B eval of the base vs the tuned model through Ollama (spec 18.2) → REPORT.md.

- Tool accuracy on 60 held-out tool cases from data/test.jsonl (right tool + required args).  Target ≥ 90 %, > base.
- Reply length ≤ 28 words and valid emotion tags on the gold/multi-turn test replies.
- Persona: qwen2.5:3b as judge (1–5) on 20 replies; 20 human ratings go in REPORT.md by hand.
- Latency: time to first token and total.
"""

from __future__ import annotations

import json
import re
import statistics
import time
from pathlib import Path
from typing import Any

import httpx

from percy.dialogue.emotion_tags import FACE_TAGS, GESTURE_TAGS
from training.llm.build_data import DATA

URL = "http://127.0.0.1:11434"
TAG = re.compile(r"\[([a-zA-Z_ ]{2,20})\]")
HERE = Path(__file__).parent


def chat(model: str, messages: list[dict[str, Any]], tools: list[dict[str, Any]] | None = None) -> tuple[dict[str, Any], float, float]:
    t0 = time.perf_counter()
    first = None
    msg: dict[str, Any] = {"content": "", "tool_calls": []}
    with httpx.stream(
        "POST",
        f"{URL}/api/chat",
        json={"model": model, "messages": messages, "tools": tools or [], "stream": True, "options": {"temperature": 0.2}},
        timeout=120,
    ) as r:
        for line in r.iter_lines():
            if not line:
                continue
            j = json.loads(line)
            m = j.get("message", {})
            if first is None and (m.get("content") or m.get("tool_calls")):
                first = time.perf_counter() - t0
            msg["content"] += m.get("content", "")
            msg["tool_calls"] += m.get("tool_calls", []) or []
    return msg, (first or 0.0), time.perf_counter() - t0


def evaluate(models: list[str], out: Path, n_tools: int = 60, n_persona: int = 20) -> dict[str, Any]:
    rows = [json.loads(x) for x in (DATA / "test.jsonl").read_text().splitlines() if x.strip()]
    tool_rows = [r for r in rows if "tools" in r][:n_tools]
    chat_rows = [r for r in rows if "tools" not in r][:n_persona]
    res: dict[str, Any] = {}
    for model in models:
        hits, ttft, total, lengths, tag_ok, judged = 0, [], [], [], 0, []
        for r in tool_rows:
            want = r["messages"][2]["tool_calls"][0]["function"]
            msg, f, t = chat(model, r["messages"][:2], r["tools"])
            ttft.append(f)
            total.append(t)
            got = (msg["tool_calls"] or [{}])[0].get("function", {})
            args = got.get("arguments") or {}
            if got.get("name") == want["name"] and all(k in args for k in want["arguments"]):
                hits += 1
        for r in chat_rows:
            msg, f, t = chat(model, r["messages"][:2])
            reply = msg["content"].strip()
            lengths.append(len(TAG.sub("", reply).split()))
            tags = [x.lower() for x in TAG.findall(reply)]
            tag_ok += all(x in FACE_TAGS or x in GESTURE_TAGS for x in tags) and len(tags) <= 2
            judged.append(judge(r["messages"][1]["content"], reply))
        res[model] = {
            "tool_accuracy": round(hits / max(1, len(tool_rows)), 3),
            "reply_words_mean": round(statistics.mean(lengths or [0]), 1),
            "reply_over_28": sum(x > 28 for x in lengths),
            "tags_valid": round(tag_ok / max(1, len(chat_rows)), 3),
            "persona_judge_mean": round(statistics.mean([j for j in judged if j] or [0]), 2),
            "ttft_ms_p50": round(1000 * statistics.median(ttft or [0])),
            "total_ms_p50": round(1000 * statistics.median(total or [0])),
        }
    write_report(res, out)
    return res


def judge(user: str, reply: str) -> int | None:
    prompt = (
        "Rate this reply from Percy, a cheerful, brief, British desk robot, from 1 (off-persona, long, wrong) to 5 "
        f"(warm, brief, in character). Answer with one digit.\nUser: {user}\nPercy: {reply}"
    )
    try:
        r = httpx.post(
            f"{URL}/api/generate",
            json={"model": "qwen2.5:3b", "prompt": prompt, "stream": False, "options": {"temperature": 0}},
            timeout=60,
        )
        m = re.search(r"[1-5]", r.json().get("response", ""))
        return int(m[0]) if m else None
    except httpx.HTTPError:
        return None


def write_report(res: dict[str, Any], out: Path) -> None:
    lines = ["# percy LLM: base vs LoRA A/B", "", "| metric | " + " | ".join(res) + " |", "|---|" + "---|" * len(res)]
    for k in next(iter(res.values())):
        lines.append(f"| {k} | " + " | ".join(str(v[k]) for v in res.values()) + " |")
    lines += [
        "",
        "Targets: tool accuracy ≥ 0.90 and above base; replies ≤ 28 words; tags valid.",
        "Human persona ratings (20 replies, 1–5): _fill in after listening_.",
        f"Run folder: `{out}`",
    ]
    text = "\n".join(lines) + "\n"
    (out / "REPORT.md").write_text(text)
    (HERE / "REPORT.md").write_text(text)
