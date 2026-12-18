"""RealHAL over an in-memory "serial port" with a fake RP2040: heartbeat, drive stream, telemetry, safety events,
estop, and high-level actions honestly rejected until the Pi motion stack is ported."""

import asyncio
import queue

from percy.bus import Bus
from percy.hal import uart_codec as uc
from percy.hal.real_hal import RealHAL
from percy.modules import Modules


class FakeMcu:
    """The transport RealHAL writes to; it parses Pi frames and can inject MCU frames."""

    def __init__(self) -> None:
        self.reader = uc.FrameReader()
        self.got: list[uc.Frame] = []
        self.out: queue.Queue[bytes] = queue.Queue()

    def read(self, n: int) -> bytes:
        try:
            return self.out.get(timeout=0.01)
        except queue.Empty:
            return b""

    def write(self, data: bytes) -> int:
        self.got += self.reader.feed(data)
        return len(data)

    def close(self) -> None:
        pass

    def ids(self) -> list[int]:
        return [f.msg_id for f in self.got]


async def test_link_layer() -> None:
    bus, mcu = Bus(), FakeMcu()
    events: list[object] = []
    tele: list[uc.Telemetry] = []
    bus.on("robot.event", events.append)
    bus.on("robot.mcu_telemetry", tele.append)
    hal = RealHAL(bus, Modules(), transport_factory=lambda: mcu)
    await hal.start()
    try:
        await asyncio.sleep(0.25)
        assert mcu.ids().count(uc.MsgId.HEARTBEAT) >= 2

        await hal.drive(0.5, 0.0)  # clamped to the bench cap
        await asyncio.sleep(0.1)
        drives = [uc.unpack_drive(f.body) for f in mcu.got if f.msg_id == uc.MsgId.DRIVE_VELOCITY]
        assert len(drives) >= 3 and all(abs(v - 0.12) < 1e-9 for v, _, _ in drives)
        await hal.drive(0.0, 0.0)
        assert uc.unpack_drive(mcu.got[-1].body)[0] == 0.0

        t = uc.Telemetry(10, 12, 100, 98, 40, 39, 7600, 650, 0, 0b0001)
        mcu.out.put(uc.encode(uc.MsgId.TELEMETRY, 1, t.pack()))
        mcu.out.put(uc.encode(uc.MsgId.SAFETY_EVENT, 2, bytes([2, 0, 0, 0, 0])))
        await asyncio.sleep(0.1)
        assert hal.connected and tele and tele[0].battery_mv == 7600 and hal.mcu is not None
        assert events and events[0].data["rule"] == "CLIFF_FRONT"  # type: ignore[attr-defined]

        await hal.estop(True)
        assert mcu.got[-1].msg_id == uc.MsgId.ESTOP and mcu.got[-1].body == b"\x01"

        h = await hal.request_action("dock")
        r = await h.result(timeout=1)
        assert r.status == "rejected" and "motion stack" in r.detail
        s = await (await hal.request_action("stop")).result(timeout=1)
        assert s.status == "succeeded"
    finally:
        await hal.stop()


async def test_no_serial_port_degrades() -> None:
    mods = Modules()

    def boom() -> FakeMcu:
        raise OSError("no such device")

    hal = RealHAL(Bus(), mods, transport_factory=boom)
    await hal.start()
    assert not hal.connected and mods.state("pbp") == "off"
    await hal.stop()
