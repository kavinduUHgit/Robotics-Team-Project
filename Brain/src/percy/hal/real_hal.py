"""RealHAL: the brain's HAL on the Raspberry Pi 5, talking to the RP2040 over UART (ADR 001, P16 bring-up kit).

What works now (the link layer, enough for bench bring-up):
- the serial link (pyserial, `uv sync --extra robot`), COBS + CRC-16 framing (`percy.hal.uart_codec`);
- HEARTBEAT at 10 Hz, sent only while the brain is alive: the MCU stops brain-owned motion when it stops;
- TELEMETRY/SAFETY_EVENT decoded onto the bus (`robot.mcu_telemetry`, `robot.event`);
- `drive()` (the dashboard's remote-drive page) streams DRIVE_VELOCITY at 50 Hz; `neck()`, `estop()`;
- `cancel_all()` sends a zero drive.

What does not exist yet: the Pi-side motion stack. In the twin, odometry, the planner, the action server and
look-at are C# in Unity (`Scripts/Motion`, `Scripts/Attention`). High-level actions (`dock`, `move_distance`,
`come_here`, ...) need that stack ported to the Pi, so `request_action` rejects them, with the reason, instead of
pretending. The face, speaker and camera are Pi peripherals (SPI OLED, I2S, CSI) and are also listed in
docs/deploy_pi.md as the next bring-up steps.

Safety: as everywhere, this HAL has no path that disables the SafetyVeto, the cliff veto, the servo limits or the
watchdog. They run on the RP2040, and CONFIG_SET has no safety keys.
"""

from __future__ import annotations

import asyncio
import contextlib
import secrets
import threading
from collections.abc import Callable
from typing import Any, Protocol

import structlog

from percy.bus import Bus
from percy.hal import uart_codec as uc
from percy.hal.base import HAL, ActionHandle
from percy.modules import Modules
from percy.protocol import models as m

_log = structlog.get_logger("real_hal")

HEARTBEAT_HZ = 10.0
DRIVE_HZ = 50.0
MAX_LINEAR_MPS = 0.12  # bench / remote-drive cap (the MCU applies its own caps too)
MAX_ANGULAR_RPS = 2.5
NOT_PORTED = "needs the Pi motion stack (port of Scripts/Motion; see docs/deploy_pi.md, 'What is not ported yet')"
SAFETY_RULES = (
    "ESTOP",
    "WATCHDOG",
    "CLIFF_FRONT",
    "CLIFF_BACK",
    "DROPOFF",
    "OBSTACLE",
    "OBSTACLE_SLOW",
    "PICKED_UP",
    "STALLED",
    "BATTERY_WARN",
    "BATTERY_CUTOFF",
    "THERMAL",
    "SPEED_CAP",
    "FORCED_MOVE",
)


class Transport(Protocol):
    def read(self, n: int) -> bytes: ...
    def write(self, data: bytes) -> int: ...
    def close(self) -> None: ...


def open_serial(port: str, baud: int) -> Transport:
    import serial  # pyserial: `uv sync --extra robot`

    return serial.Serial(port, baud, timeout=0.02)  # type: ignore[no-any-return]


class RealHAL(HAL):
    def __init__(
        self,
        bus: Bus,
        modules: Modules,
        port: str = "/dev/ttyAMA0",
        baud: int = 1_000_000,
        transport_factory: Callable[[], Transport] | None = None,
    ) -> None:
        self.bus, self.modules, self.port, self.baud = bus, modules, port, baud
        self._factory = transport_factory or (lambda: open_serial(port, baud))
        self._tx: Transport | None = None
        self._reader = uc.FrameReader()
        self._seq = 0
        self._lock = threading.Lock()
        self._tasks: list[asyncio.Task[None]] = []
        self._rx_thread: threading.Thread | None = None
        self._running = False
        self._loop: asyncio.AbstractEventLoop | None = None
        self._drive = (0.0, 0.0)
        self._last_rx = 0.0
        self.mcu: uc.Telemetry | None = None
        # The fields the rest of the brain reads from a HAL (SimHAL has the same).
        self.telemetry: m.Telemetry | None = None  # full PBP telemetry needs the Pi stack (pose, mood): not yet
        self.hello: Any = None
        self.stats: dict[str, int] = {"rx": 0, "tx": 0, "bad": 0, "connects": 0}

    # ------------------------------------------------------------------ lifecycle
    @property
    def connected(self) -> bool:
        return self._tx is not None and self._loop is not None and self._loop.time() - self._last_rx < 1.0

    async def start(self) -> None:
        self._loop = asyncio.get_running_loop()
        try:
            self._tx = self._factory()
        except Exception as e:  # no serial port / pyserial missing: the brain still runs, degraded
            self.modules.set("pbp", "off", f"UART {self.port}: {e}")
            _log.warning("uart.open_failed", port=self.port, error=str(e)[:120])
            return
        self.stats["connects"] += 1
        self.modules.set("pbp", "available", f"UART {self.port} @ {self.baud}")
        self._running = True
        self._rx_thread = threading.Thread(target=self._rx_loop, name="uart-rx", daemon=True)
        self._rx_thread.start()
        self._tasks = [asyncio.create_task(self._heartbeat()), asyncio.create_task(self._drive_stream())]

    async def stop(self) -> None:
        self._running = False
        self._write(uc.MsgId.DRIVE_VELOCITY, uc.pack_drive(0.0, 0.0, 0))
        for t in self._tasks:
            t.cancel()
            with contextlib.suppress(asyncio.CancelledError):
                await t
        if self._tx is not None:
            self._tx.close()
            self._tx = None

    # ------------------------------------------------------------------ link
    def _write(self, msg_id: int, body: bytes = b"") -> bool:
        if self._tx is None:
            return False
        with self._lock:
            self._seq = (self._seq + 1) & 0xFF
            frame = uc.encode(msg_id, self._seq, body)
            self._tx.write(frame)
        self.stats["tx"] += 1
        return True

    def _rx_loop(self) -> None:
        while self._running and self._tx is not None:
            try:
                data = self._tx.read(256)
            except Exception as e:
                _log.warning("uart.read_failed", error=str(e)[:120])
                break
            if not data:
                continue
            before = self._reader.errors
            frames = self._reader.feed(data)
            self.stats["bad"] += self._reader.errors - before
            for f in frames:
                assert self._loop is not None
                self._loop.call_soon_threadsafe(self._on_frame, f)

    def _on_frame(self, f: uc.Frame) -> None:
        assert self._loop is not None
        self._last_rx = self._loop.time()
        self.stats["rx"] += 1
        if f.msg_id == uc.MsgId.TELEMETRY:
            self.mcu = uc.Telemetry.unpack(f.body)
            asyncio.ensure_future(self.bus.publish("robot.mcu_telemetry", self.mcu))
        elif f.msg_id == uc.MsgId.SAFETY_EVENT and len(f.body) >= 5:
            rule = SAFETY_RULES[f.body[0]] if f.body[0] < len(SAFETY_RULES) else f"RULE_{f.body[0]}"
            detail = f.body[5:].decode("utf-8", "replace") or rule.lower()
            asyncio.ensure_future(self.bus.publish("robot.event", m.Event(kind="safety", detail=detail, data={"rule": rule})))

    async def _heartbeat(self) -> None:
        while True:
            # Sent only while this brain process runs: if it dies, the MCU watchdog stops brain-owned motion.
            self._write(uc.MsgId.HEARTBEAT)
            await asyncio.sleep(1.0 / HEARTBEAT_HZ)

    async def _drive_stream(self) -> None:
        while True:
            lin, ang = self._drive
            if lin or ang:
                self._write(uc.MsgId.DRIVE_VELOCITY, uc.pack_drive(lin, ang, 0))
            await asyncio.sleep(1.0 / DRIVE_HZ)

    # ------------------------------------------------------------------ bench primitives
    async def drive(self, linear: float, angular: float) -> bool:
        """Remote drive (dashboard joystick). Clamped here; the MCU's SafetyVeto still has the last word."""
        lin = max(-MAX_LINEAR_MPS, min(MAX_LINEAR_MPS, float(linear)))
        ang = max(-MAX_ANGULAR_RPS, min(MAX_ANGULAR_RPS, float(angular)))
        self._drive = (lin, ang)
        if not lin and not ang:
            return self._write(uc.MsgId.DRIVE_VELOCITY, uc.pack_drive(0.0, 0.0, 0))
        return self._tx is not None

    async def neck(self, pan_deg: float, tilt_deg: float, speed_dps: float = 180.0) -> bool:
        return self._write(uc.MsgId.NECK_POSE, uc.pack_neck(pan_deg, tilt_deg, speed_dps))

    async def estop(self, latch: bool = True) -> bool:
        return self._write(uc.MsgId.ESTOP, bytes([1 if latch else 0]))

    # ------------------------------------------------------------------ HAL
    async def request_action(
        self, type_: str, args: dict[str, Any] | None = None, priority: int = 50, timeout_s: float = 30.0, source: m.ActionSource = "skill"
    ) -> ActionHandle:
        h = ActionHandle("a-" + secrets.token_hex(4), type_, dict(args or {}))
        if type_ in ("stop", "estop"):
            await self.cancel_all("stop")
            if type_ == "estop":
                await self.estop(True)
            h.finish(m.ActionResult(action_id=h.action_id, status="succeeded"))
        else:
            h.finish(m.ActionResult(action_id=h.action_id, status="rejected", detail=f"{type_}: {NOT_PORTED}"))
        return h

    async def cancel_all(self, reason: str = "") -> None:
        self._drive = (0.0, 0.0)
        self._write(uc.MsgId.DRIVE_VELOCITY, uc.pack_drive(0.0, 0.0, 0))

    async def send(self, t: str, payload: m.Msg) -> bool:
        return False  # face / sound / speech are Pi peripherals: next bring-up steps (docs/deploy_pi.md)

    async def send_binary(self, t: str, header: m.Msg, data: bytes) -> bool:
        return False
