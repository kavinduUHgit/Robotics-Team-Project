"""Binary UART codec between the Pi and the RP2040 (docs/firmware_protocol.md).

Frame on the wire: COBS(id | seq | body | crc16_be) followed by a 0x00 delimiter.
CRC-16/CCITT-FALSE (poly 0x1021, init 0xFFFF, no reflection, no xor-out) over id | seq | body.
Mirrors Assets/DeskBuddy/Scripts/Firmware/Protocol/UartCodec.cs; both are checked against
Protocol/uart_vectors.json.
"""

from __future__ import annotations

import struct
from dataclasses import dataclass
from enum import IntEnum

MAX_BODY = 250


class MsgId(IntEnum):
    """Message ids. Pi → MCU below 0x20, MCU → Pi from 0x20 (mirrors PBP names)."""

    HEARTBEAT = 0x01
    DRIVE_VELOCITY = 0x10
    NECK_POSE = 0x11
    ESTOP = 0x12
    LED_SET = 0x13
    CONFIG_SET = 0x14
    TELEMETRY = 0x20
    SAFETY_EVENT = 0x21
    SERVO_STATE = 0x22
    SENSORS_CLIFF = 0x23
    ACK = 0x7F


class CodecError(ValueError):
    """A frame that cannot be decoded (bad COBS, short, CRC mismatch)."""


def crc16_ccitt(data: bytes, crc: int = 0xFFFF) -> int:
    """CRC-16/CCITT-FALSE. crc16_ccitt(b"123456789") == 0x29B1."""
    for byte in data:
        crc ^= byte << 8
        for _ in range(8):
            crc = ((crc << 1) ^ 0x1021) & 0xFFFF if crc & 0x8000 else (crc << 1) & 0xFFFF
    return crc


def cobs_encode(data: bytes) -> bytes:
    """Consistent Overhead Byte Stuffing: the output contains no 0x00."""
    out = bytearray()
    code_index = 0
    out.append(0)
    code = 1
    for byte in data:
        if byte == 0:
            out[code_index] = code
            code_index = len(out)
            out.append(0)
            code = 1
        else:
            out.append(byte)
            code += 1
            if code == 0xFF:
                out[code_index] = code
                code_index = len(out)
                out.append(0)
                code = 1
    out[code_index] = code
    return bytes(out)


def cobs_decode(data: bytes) -> bytes:
    """Inverse of cobs_encode (input without the 0x00 delimiter)."""
    out = bytearray()
    i = 0
    n = len(data)
    while i < n:
        code = data[i]
        if code == 0:
            raise CodecError("zero byte inside a COBS frame")
        i += 1
        end = i + code - 1
        if end > n:
            raise CodecError("COBS code runs past the frame")
        out += data[i:end]
        i = end
        if code != 0xFF and i < n:
            out.append(0)
    return bytes(out)


def encode(msg_id: int, seq: int, body: bytes) -> bytes:
    """Build one wire frame, delimiter included."""
    if len(body) > MAX_BODY:
        raise CodecError(f"body too long ({len(body)} > {MAX_BODY})")
    raw = bytes([msg_id & 0xFF, seq & 0xFF]) + body
    raw += struct.pack(">H", crc16_ccitt(raw))
    return cobs_encode(raw) + b"\x00"


@dataclass(frozen=True)
class Frame:
    """A decoded frame."""

    msg_id: int
    seq: int
    body: bytes


def decode(frame: bytes) -> Frame:
    """Decode one frame (with or without the trailing 0x00)."""
    if frame.endswith(b"\x00"):
        frame = frame[:-1]
    raw = cobs_decode(frame)
    if len(raw) < 4:
        raise CodecError("frame too short")
    payload, crc = raw[:-2], struct.unpack(">H", raw[-2:])[0]
    if crc16_ccitt(payload) != crc:
        raise CodecError("CRC mismatch")
    return Frame(payload[0], payload[1], payload[2:])


class FrameReader:
    """Accumulates UART bytes and yields complete frames; bad frames are counted and dropped."""

    def __init__(self) -> None:
        self._buf = bytearray()
        self.errors = 0

    def feed(self, data: bytes) -> list[Frame]:
        frames: list[Frame] = []
        for byte in data:
            if byte == 0:
                if self._buf:
                    try:
                        frames.append(decode(bytes(self._buf)))
                    except CodecError:
                        self.errors += 1
                self._buf.clear()
            else:
                self._buf.append(byte)
                if len(self._buf) > MAX_BODY + 8:
                    self._buf.clear()
                    self.errors += 1
        return frames


# ---- message bodies (little-endian, fixed point) ----


def pack_drive(linear_mps: float, angular_rps: float, mode: int) -> bytes:
    """DRIVE_VELOCITY: int16 mm/s, int16 mrad/s, uint8 mode."""
    return struct.pack("<hhB", round(linear_mps * 1000), round(angular_rps * 1000), mode)


def unpack_drive(body: bytes) -> tuple[float, float, int]:
    v, w, mode = struct.unpack("<hhB", body)
    return v / 1000.0, w / 1000.0, mode


def pack_neck(pan_deg: float, tilt_deg: float, speed_dps: float) -> bytes:
    """NECK_POSE: int16 centi-deg pan, int16 centi-deg tilt, uint16 deg/s."""
    return struct.pack("<hhH", round(pan_deg * 100), round(tilt_deg * 100), round(speed_dps))


def unpack_neck(body: bytes) -> tuple[float, float, float]:
    p, t, s = struct.unpack("<hhH", body)
    return p / 100.0, t / 100.0, float(s)


TELEMETRY_FMT = "<iihhbbHhIB"


@dataclass(frozen=True)
class Telemetry:
    """TELEMETRY: what the MCU knows (no pose: that is the Pi's estimate)."""

    ticks_left: int
    ticks_right: int
    speed_left_mmps: int
    speed_right_mmps: int
    pwm_left_pct: int
    pwm_right_pct: int
    battery_mv: int
    current_ma: int
    safety_flags: int
    cliffs: int  # bit0 FL, bit1 FR, bit2 RL, bit3 RR

    def pack(self) -> bytes:
        return struct.pack(
            TELEMETRY_FMT,
            self.ticks_left,
            self.ticks_right,
            self.speed_left_mmps,
            self.speed_right_mmps,
            self.pwm_left_pct,
            self.pwm_right_pct,
            self.battery_mv,
            self.current_ma,
            self.safety_flags,
            self.cliffs,
        )

    @staticmethod
    def unpack(body: bytes) -> Telemetry:
        return Telemetry(*struct.unpack(TELEMETRY_FMT, body))
