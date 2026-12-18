"""UART codec against the golden vectors shared with the C# firmware codec."""

import json
from pathlib import Path

import pytest

from percy.hal import uart_codec as u

VECTORS = json.loads((Path(__file__).resolve().parents[3] / "Protocol" / "uart_vectors.json").read_text())


def test_crc_known_value() -> None:
    assert u.crc16_ccitt(b"123456789") == 0x29B1


@pytest.mark.parametrize("v", VECTORS["vectors"], ids=lambda v: v["name"])
def test_golden_vectors(v: dict) -> None:
    frame = u.encode(v["id"], v["seq"], bytes.fromhex(v["body"]))
    assert frame.hex() == v["frame"]
    f = u.decode(frame)
    assert (f.msg_id, f.seq, f.body.hex()) == (v["id"], v["seq"], v["body"])


def test_reader_drops_corrupt() -> None:
    bad = bytearray(u.encode(1, 9, b"\x01\x02\x03"))
    bad[2] ^= 0x40
    stream = b"".join(bytes.fromhex(v["frame"]) for v in VECTORS["vectors"]) + bytes(bad)
    r = u.FrameReader()
    assert len(r.feed(stream)) == len(VECTORS["vectors"])
    assert r.errors == 1


def test_drive_roundtrip() -> None:
    v, w, m = u.unpack_drive(u.pack_drive(-0.06, -1.2, 1))
    assert (round(v, 3), round(w, 3), m) == (-0.06, -1.2, 1)
