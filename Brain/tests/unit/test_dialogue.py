"""Memory, emotion tags, skills and the LLM layer with a scripted fake LLM (no Ollama needed)."""

import asyncio
import time
from typing import Any

import pytest

from percy import config
from percy.app import Percy
from percy.dialogue import emotion_tags
from percy.dialogue.llm import Chunk
from percy.dialogue.manager import DialogueModule
from percy.memory.store import Store
from percy.memory.vectors import Embedder


def test_store_facts_dedupe_recall_forget(tmp_path) -> None:  # type: ignore[no-untyped-def]
    s = Store(tmp_path / "m.db", Embedder(allow_download=False))
    assert s.add_fact("Sam likes green tea")
    assert s.add_fact("Sam likes green tea") is None  # near duplicate
    s.add_fact("Sam's birthday is on 3 May", importance=0.9)
    hits = s.recall("what tea does Sam like", k=2)
    assert hits and "tea" in hits[0]["text"]
    assert s.forget("green tea") >= 1
    assert "tea" not in " ".join(s.what_do_you_know())
    s.forget_everything()
    assert s.what_do_you_know() == []
    old = time.time() - 40 * 86400
    s.x("INSERT INTO conversations(session, role, text, t) VALUES ('x','user','hi',?)", (old,))
    assert s.apply_retention() == 1


@pytest.mark.parametrize(
    ("raw", "text", "emotion", "gesture"),
    [
        ("[happy] Hello there!", "Hello there!", "happy", None),
        ("[nod] [excited] Yes, let's go!", "Yes, let's go!", "excited", "nod_yes"),
        ("[shake] No thanks.", "No thanks.", None, "shake_no"),
        ("*thinking* Let me see.", "Let me see.", "thinking", None),
        ("[weird] Odd tag gone.", "Odd tag gone.", None, None),
    ],
)
def test_emotion_tags(raw: str, text: str, emotion: str | None, gesture: str | None) -> None:
    c = emotion_tags.parse(raw)
    assert (c.text, c.emotion, c.gesture) == (text, emotion, gesture)
    assert "[" not in c.text


class FakeHal:
    def __init__(self) -> None:
        self.sent: list[tuple[str, Any]] = []
        self.actions: list[tuple[str, dict[str, Any]]] = []
        self.telemetry = None
        self.connected = True

    async def face(self, op: str, **kw: Any) -> bool:
        self.sent.append(("face", {"op": op, **kw}))
        return True

    async def sound(self, name: str, volume: float = 1.0) -> bool:
        self.sent.append(("sound", name))
        return True

    async def send(self, t: str, payload: Any) -> bool:
        self.sent.append((t, payload))
        return True

    async def led(self, pattern: str, color: str = "#ffffff", **kw: Any) -> bool:
        self.sent.append(("led", pattern))
        return True

    async def request_action(self, type_: str, args: dict[str, Any] | None = None, **kw: Any) -> Any:
        self.actions.append((type_, dict(args or {})))

        class H:
            status, detail, action_id = "accepted", "", "a-1"

        return H()

    async def cancel_all(self, reason: str = "") -> None:
        self.sent.append(("cancel_all", reason))


class ScriptedLlm:
    """Round 1: call set_timer. Round 2: a tagged two-sentence reply."""

    def __init__(self) -> None:
        self.rounds = 0
        self.model = "fake"

    async def chat(self, messages: list[dict[str, Any]], tools: Any = None):  # type: ignore[no-untyped-def]
        self.rounds += 1
        if self.rounds == 1:
            yield Chunk(tool_calls=[{"function": {"name": "set_timer", "arguments": {"label": "tea", "seconds": 180}}}])
            yield Chunk(done=True)
        else:
            assert messages[-1]["role"] == "tool" and messages[-1]["content"].startswith("ok")
            for part in ["[happy] Tea timer set", " for three minutes. ", "[nod] Enjoy!"]:
                yield Chunk(text=part)
            yield Chunk(done=True)

    async def complete(self, messages: list[dict[str, Any]]) -> str:
        return "NONE"


async def _percy(tmp_path) -> tuple[Percy, DialogueModule, list[dict[str, Any]]]:  # type: ignore[no-untyped-def]
    cfg = config.load("ci", extra={"paths": {"data_dir": str(tmp_path)}, "llm": {"provider": "off"}})
    p = Percy(cfg)
    p.hal = FakeHal()  # type: ignore[assignment]
    d = DialogueModule()
    await d.start(p)
    replies: list[dict[str, Any]] = []
    p.bus.on("dialogue.reply", replies.append)
    return p, d, replies


async def test_llm_layer_tool_call_and_tagged_reply(tmp_path) -> None:  # type: ignore[no-untyped-def]
    p, d, replies = await _percy(tmp_path)
    p.brain.llm = ScriptedLlm()
    p.modules.set("llm", "available")
    await d.on_transcript({"text": "can you time my tea, three minutes", "source": "typed"})
    assert p.store.q("SELECT label, state FROM timers")[0]["label"] == "tea"
    texts = [r["text"] for r in replies]
    assert texts == ["Tea timer set for three minutes.", "Enjoy!"]
    assert replies[0]["emotion"] == "happy" and replies[1]["gesture"] == "nod_yes"


async def test_fast_intent_beats_llm_and_offline_message(tmp_path) -> None:  # type: ignore[no-untyped-def]
    p, d, replies = await _percy(tmp_path)
    await d.on_transcript({"text": "percy go home", "source": "typed"})
    assert p.hal.actions[0][0] == "dock"  # type: ignore[attr-defined]
    await d.on_transcript({"text": "tell me a story about dragons", "source": "typed"})
    assert "offline" in replies[-1]["text"]


async def test_timer_rings(tmp_path) -> None:  # type: ignore[no-untyped-def]
    p, d, replies = await _percy(tmp_path)
    await p.skills.call("set_timer", {"label": "eggs", "seconds": 0.05})
    await asyncio.sleep(0.6)
    assert any("eggs timer is done" in r["text"] for r in replies)
    assert ("face", {"op": "clip", "name": "timer_done"}) in p.hal.sent  # type: ignore[attr-defined]


async def test_privacy_commands(tmp_path) -> None:  # type: ignore[no-untyped-def]
    p, d, replies = await _percy(tmp_path)
    await p.skills.call("remember", {"fact": "The user likes jazz"})
    await d.on_transcript({"text": "what do you know about me", "source": "typed"})
    assert "jazz" in replies[-1]["text"]
    await d.on_transcript({"text": "forget everything about me", "source": "typed"})
    assert p.store.what_do_you_know() == []


async def test_invalid_tool_args_are_rejected(tmp_path) -> None:  # type: ignore[no-untyped-def]
    p, _, _ = await _percy(tmp_path)
    assert (await p.skills.call("move", {"action": "move_distance", "metres": 5})).startswith("error")
    assert (await p.skills.call("set_timer", {"seconds": -3})).startswith("error")
    assert p.hal.actions == []  # type: ignore[attr-defined]
