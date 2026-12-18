"""SimHAL against a fake Unity client: hello/ack, heartbeat, telemetry on the bus, action round trip, ack timeout."""

import asyncio
import json
from pathlib import Path

from websockets.asyncio.client import connect

from percy.bus import Bus
from percy.hal.sim_hal import SimHAL
from percy.modules import Modules
from percy.protocol import codec
from percy.protocol import models as m

EX = Path(__file__).resolve().parents[3] / "Protocol" / "examples"


def example(t: str) -> str:
    return (EX / f"{t}.json").read_text()


async def _hal(**kw: object) -> tuple[SimHAL, Bus]:
    bus = Bus()
    mods = Modules()
    mods.set("llm", "degraded", "test")
    hal = SimHAL(bus, mods, port=0, heartbeat_hz=20.0, **kw)  # type: ignore[arg-type]
    await hal.start()
    return hal, bus


async def _recv_type(ws, t: str, timeout: float = 2.0) -> dict:
    async def loop() -> dict:
        while True:
            d = json.loads(await ws.recv())
            if d["t"] == t:
                return d

    return await asyncio.wait_for(loop(), timeout)


async def test_hello_heartbeat_telemetry_action() -> None:
    hal, bus = await _hal()
    got: list[m.Telemetry] = []
    bus.on("robot.telemetry", got.append)
    try:
        async with connect(f"ws://127.0.0.1:{hal.bound_port}/pbp") as ws:
            await ws.send(example("hello"))
            ack = await _recv_type(ws, "hello.ack")
            assert ack["p"]["accepted"] is True
            hb = await _recv_type(ws, "heartbeat")
            assert hb["p"]["brain_state"] == "degraded" and hb["p"]["modules"]["llm"] == "degraded"
            await ws.send(example("telemetry"))
            await asyncio.sleep(0.05)
            assert hal.connected and got and got[0].battery.pct == 81.5

            handle = await hal.request_action("turn_angle", {"deg": 90}, priority=60, source="voice")
            req = await _recv_type(ws, "action.request")
            assert req["p"]["type"] == "turn_angle" and req["p"]["args"] == {"deg": 90}
            aid = req["p"]["action_id"]
            await ws.send(
                codec.encode_text(
                    codec.make("action.feedback", m.ActionFeedback(action_id=aid, status="running", progress=0.5), 1, src="unity")
                )
            )
            await ws.send(codec.encode_text(codec.make("action.result", m.ActionResult(action_id=aid, status="succeeded"), 2, src="unity")))
            r = await handle.result(timeout=2)
            assert r.status == "succeeded" and handle.feedback[0].progress == 0.5
    finally:
        await hal.stop()


async def test_unacked_action_times_out_and_disconnect_fails_actions() -> None:
    hal, _ = await _hal(ack_timeout_s=0.2)
    try:
        async with connect(f"ws://127.0.0.1:{hal.bound_port}/pbp") as ws:
            await ws.send(example("hello"))
            await _recv_type(ws, "hello.ack")
            h = await hal.request_action("dock")
            assert (await h.result(timeout=2)).status == "timed_out"
            h2 = await hal.request_action("dock")
            await _recv_type(ws, "action.request")
            await ws.send(
                codec.encode_text(codec.make("action.feedback", m.ActionFeedback(action_id=h2.action_id, status="running"), 1, src="unity"))
            )
            await asyncio.sleep(0.05)
        r2 = await h2.result(timeout=2)
        assert r2.status == "failed" and "disconnected" in r2.detail
        assert not hal.connected
        offline = await hal.request_action("dock")
        assert (await offline.result(timeout=1)).status == "rejected"
    finally:
        await hal.stop()


async def test_binary_frame_reaches_bus() -> None:
    hal, bus = await _hal()
    frames: list[tuple[m.FrameHeader, bytes]] = []
    bus.on("robot.frame", frames.append)
    try:
        async with connect(f"ws://127.0.0.1:{hal.bound_port}/pbp") as ws:
            await ws.send(example("hello"))
            await _recv_type(ws, "hello.ack")
            env = codec.decode_text(example("frame"))
            await ws.send(codec.encode_binary(env, b"\xff\xd8jpeg\xff\xd9"))
            await asyncio.sleep(0.05)
        assert frames and frames[0][0].seq == 1201 and frames[0][1].endswith(b"\xff\xd9")
    finally:
        await hal.stop()
