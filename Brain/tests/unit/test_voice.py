import numpy as np
import pytest

from percy.audio.mic import FRAME, RATE
from percy.audio.tts import from_wav, split_sentences, to_wav
from percy.audio.vad import EnergyVad, Segmenter
from percy.audio.voicefx import envelope, pitch_shift, robot_voice
from percy.dialogue.intents import match, normalise


@pytest.mark.parametrize(
    ("text", "name"),
    [
        ("Percy, go home", "dock"),
        ("hey percy go charge", "dock"),
        ("stop", "stop"),
        ("STOP!", "stop"),
        ("come here please", "come_here"),
        ("turn left", "turn"),
        ("turn right 45 degrees", "turn"),
        ("go forward 20 cm", "move"),
        ("look at me", "look_at_me"),
        ("can you dance", "dance"),
        ("what time is it", "time"),
        ("hello", "greet"),
        ("thanks percy", "thanks"),
        ("stop listening", "mute"),
        ("speak quietly", "whisper_on"),
        ("explore", "explore"),
    ],
)
def test_fast_intents(text: str, name: str) -> None:
    i = match(text)
    assert i is not None and i.name == name


def test_intent_slots_and_misses() -> None:
    t = match("turn right 45 degrees")
    assert t and t.actions[0].args == {"degrees": 45.0}
    left = match("turn left")
    assert left and left.actions[0].args == {"degrees": -90.0}
    back = match("go back 2 metres")
    assert back and back.actions[0].args["metres"] == -0.5  # capped at 50 cm
    assert match("tell me about the history of rome") is None
    assert normalise("Hey Percy, um, could you dock?") == "dock"


@pytest.mark.parametrize(
    ("text", "name", "args"),
    [
        # "go back to <something>" is not a drive command (it used to reverse the robot).
        ("go back to speaking normally", "whisper_off", None),
        ("go back to sleep", None, None),
        ("quit whispering", "whisper_off", None),
        ("you don't have to whisper", "whisper_off", None),
        ("rotate right", "turn", {"degrees": 90.0}),
        ("rotate 30 degrees left", "turn", {"degrees": -30.0}),
        ("drive off the charging station", "undock", None),
    ],
)
def test_intent_rule_fixes(text: str, name: str | None, args: dict[str, float] | None) -> None:
    i = match(text)
    if name is None:
        assert i is None or i.name != "move", i
        return
    assert i is not None and i.name == name, i
    if args is not None:
        assert i.actions[0].args == args


def _tone(seconds: float, amp: float, hz: float = 220.0) -> np.ndarray:
    t = np.arange(int(seconds * RATE)) / RATE
    return (amp * np.sin(2 * np.pi * hz * t)).astype(np.float32)


def test_segmenter_finds_one_utterance() -> None:
    vad, seg = EnergyVad(), Segmenter()
    rng = np.random.default_rng(0)
    audio = np.concatenate(
        [rng.normal(0, 0.001, RATE).astype(np.float32), _tone(1.0, 0.3), rng.normal(0, 0.001, RATE * 2).astype(np.float32)]
    )
    utts = []
    for i in range(0, len(audio) - FRAME, FRAME):
        f = audio[i : i + FRAME]
        u = seg.push(f, vad.prob(f), i / RATE)
        if u:
            utts.append(u)
    assert len(utts) == 1 and 0.8 < utts[0].duration_s < 1.8


def test_voicefx_keeps_duration_and_raises_pitch() -> None:
    x = _tone(1.0, 0.5, 200.0)
    y = pitch_shift(x, 3.0, RATE)
    assert abs(len(y) - len(x)) < RATE * 0.05
    spec = np.abs(np.fft.rfft(y[2000:14000]))
    peak_hz = np.argmax(spec) * RATE / 12000
    assert 225 < peak_hz < 252  # 200 Hz × 2^(3/12) ≈ 238 Hz
    assert np.max(np.abs(robot_voice(x, RATE))) <= 0.951
    assert len(envelope(x, RATE)) == 100


def test_wav_round_trip_and_sentences() -> None:
    x = _tone(0.2, 0.5)
    y, rate = from_wav(to_wav(x, 22050))
    assert rate == 22050 and np.allclose(x, y, atol=1e-3)
    assert split_sentences("Hi there. How are you? Fine!") == ["Hi there.", "How are you?", "Fine!"]
