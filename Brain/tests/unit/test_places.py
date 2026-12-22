""" "Go near the mug": places by name, unknown things, and trips with several stops."""

import asyncio
from typing import Any

import pytest

from percy.dialogue.intents import match
from percy.dialogue.manager import DialogueModule
from percy.dialogue.places import match_places
from percy.protocol import models as m


@pytest.mark.parametrize(
    ("text", "names"),
    [
        ("go near mug", ["cup"]),
        ("go near plant", ["potted plant"]),
        ("Percy, can you go near to the mug please?", ["cup"]),
        ("go to the coffee mug", ["cup"]),
        ("drive over to my phone now", ["cell phone"]),
        ("move closer to the orange cube", ["toy"]),
        ("head towards the potted plant", ["potted plant"]),
        ("come over to the keyboard", ["keyboard"]),
        ("approach the monitor", ["tv"]),
        ("I want you to go next to the book", ["book"]),
        ("go near the mugg", ["cup"]),
        ("go to the middle of the desk", ["centre"]),
        ("go near mug and go near plant", ["cup", "potted plant"]),
        ("go to the mug, then the plant and then the book", ["cup", "potted plant", "book"]),
    ],
)
def test_go_to(text: str, names: list[str]) -> None:
    i = match(text)
    assert i is not None and i.name == "go_to", f"{text!r} -> {i}"
    assert [a.args["name"] for a in i.actions] == names and all(a.type == "goto_named" for a in i.actions)


def test_unknown_place_says_what_it_knows() -> None:
    i = match("go near the fridge")
    assert i is not None and i.name == "go_to_unknown" and not i.actions
    assert "fridge" in i.reply and "mug" in i.reply


@pytest.mark.parametrize(
    ("text", "name"),
    [
        ("go to sleep", "sleep"),
        ("go back to your dock", "dock"),
        ("go home", "dock"),
        ("get off the dock", "undock"),
        ("come here", "come_here"),
        ("come over to me", "come_here"),
        ("come closer to me", "come_here"),
        ("go forward", "move"),
        ("go back to talking normally", "whisper_off"),
        ("move to the left", None),
        ("go near the mug and tell me a joke", None),
        ("where is the mug", None),
        ("remind me to go to the bank", None),
        ("i go to school", None),
    ],
)
def test_other_commands_are_not_hijacked(text: str, name: str | None) -> None:
    i = match(text)
    assert (i.name if i else None) == name


class _Handle:
    def __init__(self, status: str) -> None:
        self.status = status

    async def result(self) -> m.ActionResult:
        return m.ActionResult(action_id="a", status=self.status, detail="")  # type: ignore[arg-type]


class _Percy:
    """Just enough of Percy: a body that answers each action with the next status, and the replies."""

    def __init__(self, statuses: list[str]) -> None:
        self.hal = self.bus = self
        self.statuses, self.sent, self.said = statuses, [], []  # type: ignore[var-annotated]

    async def request_action(self, type_: str, args: dict[str, Any], **_: Any) -> _Handle:
        self.sent.append(args["name"])
        return _Handle(self.statuses[len(self.sent) - 1])

    async def publish(self, topic: str, msg: Any) -> None:
        if topic == "dialogue.reply":
            self.said.append(msg["text"])


@pytest.mark.parametrize(
    ("statuses", "sent", "sorry"),
    [
        (["succeeded", "succeeded"], ["cup", "potted plant"], False),
        (["cancelled"], ["cup"], False),
        (["preempted"], ["cup"], False),
        (["failed"], ["cup"], True),
    ],
)
async def test_trip(statuses: list[str], sent: list[str], sorry: bool) -> None:
    p, d = _Percy(statuses), DialogueModule()
    d.percy = p  # type: ignore[assignment]
    i = match("go near mug and go near plant")
    assert i is not None
    await d.execute(i)
    assert d._trip is not None
    await asyncio.wait_for(d._trip, 1)
    assert p.sent == sent
    assert p.said[0] == "Going to the mug, then the plant."
    assert (len(p.said) == 2 and "couldn't get to the mug" in p.said[1]) == sorry


def test_take_me_near_and_misheard_mug() -> None:
    for text in ("take me near mug", "take me to the mug", "go near the mog"):  # "Mog": how Whisper may write a short "mug"
        go = match_places(text)
        assert go is not None and [p.args.get("name") for p in go[0]] == ["cup"], text
    assert match_places("take me through my day") is None
