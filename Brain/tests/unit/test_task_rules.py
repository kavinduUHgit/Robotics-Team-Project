"""The everyday-task fast path: right tool and arguments for common phrasings, and no match for chat."""

from __future__ import annotations

from typing import Any

import pytest

from percy.dialogue.task_rules import match_task, parse_duration, phrase, spoken_time


@pytest.mark.parametrize(
    ("text", "tool", "args"),
    [
        ("set a tea timer for 3 minutes", "set_timer", {"label": "tea", "seconds": 180.0}),
        ("start a 5 minute timer", "set_timer", {"label": "timer", "seconds": 300.0}),
        ("set a timer for an hour and 30 minutes", "set_timer", {"seconds": 5400.0}),
        ("cancel the tea timer", "cancel_timer", {"label": "tea"}),
        ("how long is left", "list_timers", {}),
        ("remind me to call mum at six this evening", "set_reminder", {"text": "call mum", "when": "at 6pm"}),
        ("remind me in 10 minutes to stretch", "set_reminder", {"text": "stretch", "when": "in 10 minutes"}),
        ("remind me about the meeting tomorrow at 9", "set_reminder", {"when": "tomorrow at 9:00"}),
        ("when I get back remind me to drink water", "set_reminder", {"text": "drink water", "on_return": True}),
        ("wake me up at 7:30 every day", "set_alarm", {"time": "7:30", "repeat": "daily"}),
        ("set an alarm for seven am", "set_alarm", {"time": "7 am"}),
        ("add milk to my shopping list", "todo_add", {"text": "milk"}),
        ("put buy stamps on my to do list", "todo_add", {"text": "buy stamps"}),
        ("what's on my to do list", "todo_list", {}),
        ("mark buy stamps as done", "todo_done", {"item": "buy stamps"}),
        ("take a note the wifi password is fish", "note_add", {"text": "the wifi password is fish"}),
        ("remember that my favourite colour is green", "remember", {"fact": "the user's favourite colour is green"}),
        ("what's my favourite colour", "recall", {}),
        ("can you look for my phone?", "find_object", {"label": "phone"}),
        ("where is the toy cube", "find_object", {"label": "toy cube"}),
    ],
)
def test_task_phrases(text: str, tool: str, args: dict[str, Any]) -> None:
    hit = match_task(text)
    assert hit is not None and hit.tool == tool, f"{text!r} -> {hit}"
    for k, v in args.items():
        assert hit.args.get(k) == v, f"{text!r}: {k}={hit.args.get(k)!r}, wanted {v!r}"


@pytest.mark.parametrize(
    "text",
    ["what is love", "play with me", "tell me a joke", "where are you", "find it", "do you have tracks", "how are you", "I am tired"],
)
def test_chat_is_left_to_the_llm(text: str) -> None:
    assert match_task(text) is None


def test_helpers() -> None:
    assert parse_duration("half an hour") == 1800.0
    assert parse_duration("2 hours and 15 minutes") == 8100.0
    assert parse_duration("no time here") is None
    assert spoken_time("tonight at eight") == "at 8pm"
    assert phrase("set_timer", "ok: tea timer set for 3 minutes") == "Tea timer set for 3 minutes."
    assert phrase("remember", "ok: stored") == "Got it, I'll remember that."
    assert phrase("set_alarm", "error: I couldn't understand the time 'x'").startswith("Hmm, I couldn't do that")


@pytest.mark.parametrize(
    ("text", "needle"),
    [
        ("do you have tracks?", "tracks"),
        ("have you got arms", "No arms"),
        ("how many paracetamol should I take for my headache?", "pharmacist"),
        ("should I invest in bitcoin", "financial"),
    ],
)
def test_quick_answers(text: str, needle: str) -> None:
    from percy.dialogue.quick_answers import quick_answer

    qa = quick_answer(text)
    assert qa is not None and needle in qa[0]


@pytest.mark.parametrize("text", ["tell me about tanks", "what's a camera", "I took a pill earlier", "how are you"])
def test_quick_answers_leave_chat_alone(text: str) -> None:
    from percy.dialogue.quick_answers import quick_answer

    assert quick_answer(text) is None
