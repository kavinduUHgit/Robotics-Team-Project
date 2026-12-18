"""RealHAL (stub, completed in P16): the same HAL on the Raspberry Pi 5.

On the robot the Pi runs the motion stack and talks to the RP2040 over UART (`percy.hal.uart_codec`: COBS + CRC-16).
The brain still sends only high-level actions; the Pi-side action server (a port of Unity's ActionServer) turns them
into motor/servo commands, and the RP2040 firmware keeps the SafetyVeto, cliff veto, servo limits and watchdog.
Until P16 every method raises NotImplementedError with a pointer to the bring-up guide.
"""

from __future__ import annotations

from typing import Any

from percy.hal.base import HAL, ActionHandle
from percy.protocol import models as m

_MSG = "RealHAL is a P16 stub: see docs/bringup/README.md. Use SimHAL (Unity) for now."


class RealHAL(HAL):
    def __init__(self, port: str = "/dev/ttyAMA0", baud: int = 921600) -> None:
        self.port, self.baud = port, baud

    @property
    def connected(self) -> bool:
        return False

    async def start(self) -> None:
        raise NotImplementedError(_MSG)

    async def stop(self) -> None:
        return None

    async def request_action(self, type_: str, args: dict[str, Any] | None = None, priority: int = 50,
                             timeout_s: float = 30.0, source: m.ActionSource = "skill") -> ActionHandle:
        raise NotImplementedError(_MSG)

    async def cancel_all(self, reason: str = "") -> None:
        raise NotImplementedError(_MSG)

    async def send(self, t: str, payload: m.Msg) -> bool:
        raise NotImplementedError(_MSG)

    async def send_binary(self, t: str, header: m.Msg, data: bytes) -> bool:
        raise NotImplementedError(_MSG)
