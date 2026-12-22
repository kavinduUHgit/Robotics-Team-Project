"""PBP v1 contract: every golden example parses, round-trips and matches its schema file."""

import json
from pathlib import Path

import pytest

from percy.protocol import codec
from percy.protocol.gen_schemas import SCHEMAS, render
from percy.protocol.models import BINARY_TYPES, PAYLOADS

EXAMPLES = Path(__file__).resolve().parents[3] / "Protocol" / "examples"
FILES = sorted(EXAMPLES.glob("*.json"))


def test_every_type_has_an_example() -> None:
    assert {f.stem for f in FILES} == set(PAYLOADS)


@pytest.mark.parametrize("path", FILES, ids=lambda p: p.stem)
def test_example_round_trips(path: Path) -> None:
    raw = path.read_text()
    env = codec.decode_text(raw)
    assert env.t == path.stem
    payload = codec.payload_of(env)
    assert payload is not None
    assert payload.model_dump(mode="json", exclude_none=True) == env.p
    again = codec.decode_text(codec.encode_text(env))
    assert again.model_dump() == env.model_dump()
    if env.t in BINARY_TYPES:
        blob = codec.encode_binary(env, b"\xff\xd8 payload \xff\xd9")
        env2, data = codec.decode_binary(blob)
        assert env2.p == env.p and data == b"\xff\xd8 payload \xff\xd9"
    assert json.loads(raw)["v"] == 1


def test_schemas_up_to_date() -> None:
    for name, text in render().items():
        assert (SCHEMAS / name).read_text() == text, f"{name} is stale: run python -m percy.protocol.gen_schemas"


def test_unknown_fields_ignored_and_unknown_type_tolerated() -> None:
    env = codec.decode_text('{"v":1,"t":"face","id":"b-1","ts":1,"src":"brain","p":{"op":"clip","name":"love","future":1}}')
    face = codec.payload_of(env)
    assert face is not None and not hasattr(face, "future")
    assert codec.payload_of(codec.decode_text('{"v":1,"t":"warp.drive","id":"b-2","ts":1,"src":"brain","p":{}}')) is None


def test_config_set_whitelist_has_no_safety_keys() -> None:
    from percy.protocol.models import CONFIG_WHITELIST

    assert not any(k for k in CONFIG_WHITELIST if "safety" in k or "veto" in k or "cliff" in k or "watchdog" in k)


def test_config_set_sensor_view_variant() -> None:
    from percy.protocol.models import CONFIG_WHITELIST

    p = codec.payload_of(codec.decode_text((EXAMPLES / "variants" / "config.set.sensors.json").read_text()))
    assert p.key in CONFIG_WHITELIST and p.value is True


def test_face_frame_variant() -> None:
    raw = (EXAMPLES / "variants" / "frame.face.json").read_text()
    p = codec.payload_of(codec.decode_text(raw))
    assert p.stream == "face" and p.format == "png" and (p.w, p.h) == (128, 64)


def test_face_alert_variant() -> None:
    p = codec.payload_of(codec.decode_text((EXAMPLES / "variants" / "face.alert.json").read_text()))
    assert p.op == "mode" and p.mode == "alert" and p.args.split("|") == ["alarm", "07:30", "wake up"]


def test_sim_world_rings_the_phone() -> None:
    p = codec.payload_of(codec.decode_text((EXAMPLES / "sim.world.json").read_text()))
    assert p.event == "phone_ring" and p.seconds == 15.0


def test_ui_panel_carries_todos() -> None:
    p = codec.payload_of(codec.decode_text((EXAMPLES / "ui.json").read_text()))
    assert p.panel is not None and p.panel.todos == [{"id": 3, "text": "buy stamps", "done": False}]
