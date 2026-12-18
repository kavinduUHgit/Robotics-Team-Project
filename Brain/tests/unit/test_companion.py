import numpy as np

from percy.companion.module import CompanionModule
from percy.skills.games.words import Quiz
from percy.skills.music import beats
from tests.unit.test_dialogue import _percy


def test_beat_tracker_finds_120_bpm() -> None:
    rate = 22050
    x = np.random.default_rng(1).normal(0, 0.01, rate * 12).astype(np.float32)
    for t in np.arange(0.25, 12, 0.5):  # clicks every 0.5 s = 120 BPM
        i = int(t * rate)
        x[i : i + 200] += np.hanning(200).astype(np.float32) * 0.9
    bpm, bt = beats(x, rate)
    assert 115 < bpm < 125
    err = [min(abs(b - c) for c in np.arange(0.25, 12, 0.5)) for b in bt[2:-2]]
    assert np.median(err) < 0.08  # on the beat within ±80 ms (F36)


async def test_quiz_flow(tmp_path) -> None:  # type: ignore[no-untyped-def]
    p, d, replies = await _percy(tmp_path)
    q = Quiz(p, [("What do bees make?", ["honey"]), ("Capital of Japan?", ["tokyo"])], "trivia", 2)
    await q.start()
    first = q.items[0][1][0]  # items are shuffled: answer the first one right, the second wrong
    assert await q.on_text(f"I think {first}")
    assert await q.on_text("paris")
    assert q.done and q.points == 1
    assert any("1 out of 2" in r["text"] for r in replies)
    assert ("play_clip", {"name": "nod_yes"}) in p.hal.actions  # type: ignore[attr-defined]


async def test_dnd_holds_notifications_and_mutes(tmp_path) -> None:  # type: ignore[no-untyped-def]
    p, d, replies = await _percy(tmp_path)
    c = CompanionModule()
    await c.start(p)
    controls: list[str] = []
    p.bus.on("voice.control", controls.append)
    await c.set_dnd(True)
    assert controls[-1] == "mute" and (await c.notify("Chat", "Hi", "secret body")) == {"held": True}
    await c.set_dnd(False)
    assert controls[-1] == "unmute"
    assert any("1 new message" in r["text"] for r in replies)
    assert not any("secret body" in r["text"] for r in replies)  # content only when asked
    await c._on_text({"text": "read it"})
    assert "secret body" in replies[-1]["text"]


async def test_focus_and_games_tools_registered(tmp_path) -> None:  # type: ignore[no-untyped-def]
    p, d, _ = await _percy(tmp_path)
    c = CompanionModule()
    await c.start(p)
    for name in ("start_focus", "play_game", "play_music", "get_weather"):
        assert name in p.skills.tools
    assert (await p.skills.call("get_weather", {})).startswith("error")  # offline by default
    r = await p.skills.call("start_focus", {"minutes": 5})
    assert r.startswith("ok") and p.bus.last["focus.active"] is True
    assert ("dock", {}) in p.hal.actions  # type: ignore[attr-defined]
    assert (await p.skills.call("stop_focus", {})).startswith("ok")


async def test_says_when_it_hears_and_finds_the_phone(tmp_path) -> None:  # type: ignore[no-untyped-def]
    from percy.protocol import models as m

    p, d, replies = await _percy(tmp_path)
    c = CompanionModule()
    await c.start(p)
    await p.bus.publish("robot.event", m.Event(kind="phone.heard", detail="I hear your phone ringing on my left"))
    await p.bus.publish("robot.event", m.Event(kind="phone.heard", detail="again"))  # once per ring, not per burst
    await p.bus.publish("robot.event", m.Event(kind="phone.alert", detail="Your phone is ringing"))
    texts = [r["text"] for r in replies]
    assert texts[0].startswith("I hear your phone ringing on my left") and "again" not in " ".join(texts)
    assert texts[-1].startswith("Found it")
