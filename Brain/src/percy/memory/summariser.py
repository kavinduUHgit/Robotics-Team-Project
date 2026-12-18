"""Conversation summaries and fact extraction (spec 14).

After a conversation goes quiet the LLM proposes up to 3 lasting facts (stored if not near-duplicates). Nightly at
03:00 the day's conversation is summarised into `summaries` and the 30-day retention runs.
"""

from __future__ import annotations

import datetime as dt
import json
import re
from typing import Any

import structlog

from percy.memory.store import Store

_log = structlog.get_logger("summariser")

FACTS_PROMPT = (
    "From this conversation between a user and their desk robot, list at most 3 short lasting facts about the user "
    "worth remembering (preferences, names, plans, important dates). Third person, one per line, no numbering. "
    "If nothing is worth keeping, reply NONE.\n\n{chat}"
)
DAY_PROMPT = "Summarise today's conversations between the user and their desk robot in 3 sentences:\n\n{chat}"


def _chat(turns: list[dict[str, str]]) -> str:
    return "\n".join(f"{t['role']}: {t['content']}" for t in turns[-16:])


async def extract_facts(llm: Any, store: Store, turns: list[dict[str, str]]) -> list[str]:
    if len([t for t in turns if t["role"] == "user"]) < 2:
        return []
    out = await llm.complete([{"role": "user", "content": FACTS_PROMPT.format(chat=_chat(turns))}])
    if "NONE" in out.upper():
        return []
    facts = [re.sub(r"^[-*•\d.\s]+", "", line).strip() for line in out.splitlines()]
    kept = []
    for f in [f for f in facts if 8 < len(f) < 160][:3]:
        if store.add_fact(f, "user", importance=0.5, source="summary"):
            kept.append(f)
    _log.info("facts.extracted", kept=kept)
    return kept


async def nightly(llm: Any, store: Store) -> str | None:
    since = (dt.datetime.now() - dt.timedelta(days=1)).timestamp()
    rows = store.q("SELECT role, text FROM conversations WHERE t >= ? ORDER BY t", (since,))
    text = None
    if rows and llm is not None:
        text = await llm.complete(
            [{"role": "user", "content": DAY_PROMPT.format(chat=_chat([{"role": r["role"], "content": r["text"]} for r in rows]))}]
        )
        store.x(
            "INSERT INTO summaries(day, text, created) VALUES (?,?,?)",
            (dt.date.today().isoformat(), text.strip(), dt.datetime.now().timestamp()),
        )
    store.apply_retention()
    return text


def export(store: Store) -> dict[str, Any]:
    return json.loads(json.dumps(store.export_json(), default=str))
