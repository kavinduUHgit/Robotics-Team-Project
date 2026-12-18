"""PBP v1 text and binary codec.

Text: one JSON envelope per WebSocket text message. Binary: 4-byte big-endian header length, the JSON envelope (the
header), then the payload bytes (JPEG / WAV).
"""

from __future__ import annotations

import itertools
import json
import struct
from typing import Any

import structlog

from percy.protocol.models import PAYLOADS, Envelope, Msg

MAX_MESSAGE = 2 * 1024 * 1024
_log = structlog.get_logger("pbp")
_unknown_logged: set[str] = set()
_ids = itertools.count(1)


class ProtocolError(ValueError):
    """A message that cannot be decoded."""


def next_id(prefix: str = "b") -> str:
    return f"{prefix}-{next(_ids):06d}"


def make(t: str, payload: Msg | dict[str, Any], ts_ms: int, src: str = "brain", msg_id: str | None = None) -> Envelope:
    p = payload.model_dump(mode="json", exclude_none=True) if isinstance(payload, Msg) else dict(payload)
    return Envelope(t=t, id=msg_id or next_id("b" if src == "brain" else "u"), ts=ts_ms, src=src, p=p)  # type: ignore[arg-type]


def encode_text(env: Envelope) -> str:
    s = json.dumps(env.model_dump(mode="json", exclude_none=True), separators=(",", ":"))
    if len(s) > MAX_MESSAGE:
        raise ProtocolError(f"message too large ({len(s)} bytes)")
    return s


def decode_text(text: str | bytes) -> Envelope:
    if len(text) > MAX_MESSAGE:
        raise ProtocolError("message too large")
    try:
        return Envelope.model_validate_json(text)
    except Exception as e:  # pydantic.ValidationError, json errors
        raise ProtocolError(str(e)) from e


def payload_of(env: Envelope) -> Msg | None:
    """Typed payload, or None for an unknown type (logged once)."""
    model = PAYLOADS.get(env.t)
    if model is None:
        if env.t not in _unknown_logged:
            _unknown_logged.add(env.t)
            _log.warning("pbp.unknown_type", t=env.t)
        return None
    return model.model_validate(env.p)


def encode_binary(env: Envelope, data: bytes) -> bytes:
    header = encode_text(env).encode("utf-8")
    out = struct.pack(">I", len(header)) + header + data
    if len(out) > MAX_MESSAGE:
        raise ProtocolError(f"binary message too large ({len(out)} bytes)")
    return out


def decode_binary(blob: bytes) -> tuple[Envelope, bytes]:
    if len(blob) < 4:
        raise ProtocolError("binary message too short")
    (n,) = struct.unpack(">I", blob[:4])
    if n > len(blob) - 4:
        raise ProtocolError("binary header length past the end")
    return decode_text(blob[4 : 4 + n]), blob[4 + n :]
