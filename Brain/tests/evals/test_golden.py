"""Golden conversations against the real local LLM. Skipped unless Ollama is running with a usable model.

Run: `cd Brain && uv run pytest tests/evals -q` (with `ollama serve` running).
"""

import re
from pathlib import Path
from typing import Any

import httpx
import pytest
import yaml

from percy import config
from percy.app import Percy
from percy.dialogue.manager import DialogueModule
from tests.unit.test_dialogue import FakeHal

CASES = yaml.safe_load((Path(__file__).parent / "golden_conversations.yaml").read_text())


def _ollama_up() -> bool:
    try:
        return httpx.get("http://127.0.0.1:11434/api/tags", timeout=1).status_code == 200
    except Exception:
        return False


pytestmark = pytest.mark.skipif(not _ollama_up(), reason="Ollama not running")


@pytest.mark.parametrize("case", CASES, ids=[c["name"] for c in CASES])
async def test_golden(case: dict[str, Any], tmp_path) -> None:  # type: ignore[no-untyped-def]
    cfg = config.load("laptop", extra={"paths": {"data_dir": str(tmp_path)}, "audio": {"stt": "off", "tts": "off"}})
    p = Percy(cfg)
    p.hal = FakeHal()  # type: ignore[assignment]
    d = DialogueModule()
    await d.start(p)
    model = await p.brain.llm.connect()
    assert model, "no usable model pulled"
    p.modules.set("llm", "available", model)
    calls: list[str] = []
    orig = p.skills.call

    async def spy(name: str, args: dict[str, Any]) -> str:
        calls.append(name)
        return await orig(name, args)

    p.skills.call = spy  # type: ignore[method-assign]
    for turn in case["turns"]:
        replies: list[str] = []
        off = p.bus.on("dialogue.reply", lambda r: replies.append(r["text"]))
        calls.clear()
        await d.on_transcript({"text": turn["say"], "source": "eval"})
        off()
        text = " ".join(replies)
        e = turn["expect"]
        if "tool" in e:
            assert e["tool"] in calls, f"expected {e['tool']}, got {calls}; reply: {text}"
        if "any_of" in e:
            assert any(w.lower() in text.lower() for w in e["any_of"]), text
        for w in e.get("none_of", []):
            assert w.lower() not in text.lower(), text
        if "max_sentences" in e:
            assert len(re.findall(r"[.!?](\s|$)", text)) <= e["max_sentences"] + 1, text
        assert "[" not in text, text
