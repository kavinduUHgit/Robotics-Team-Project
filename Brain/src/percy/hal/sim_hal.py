"""SimHAL: the PBP v1 server the Unity digital twin connects to (spec 11/12).

One robot connection at a time (a new one replaces the old). Sends `hello.ack`, a 5 Hz `heartbeat` (the robot's
brain watchdog), routes every incoming message to the bus (`robot.telemetry`, `robot.sensors`, `robot.event`,
`robot.frame`, `robot.photo`, `robot.speak_state`, `ui.input`, `robot.link`) and tracks action handles.
"""

from __future__ import annotations

import asyncio
import secrets
from typing import Any

import structlog
from websockets.asyncio.server import Server, ServerConnection, serve
from websockets.exceptions import ConnectionClosed

from percy.bus import Bus
from percy.clock import Clock
from percy.hal.base import HAL, ActionHandle
from percy.modules import Modules
from percy.protocol import codec
from percy.protocol import models as m

_log = structlog.get_logger("sim_hal")
LOCALHOST = {"127.0.0.1", "::1", "localhost"}


class SimHAL(HAL):
    def __init__(
        self,
        bus: Bus,
        modules: Modules,
        host: str = "127.0.0.1",
        port: int = 8765,
        path: str = "/pbp",
        token: str = "",
        heartbeat_hz: float = 5.0,
        ack_timeout_s: float = 2.0,
        version: str = "percy 0.1.0",
    ) -> None:
        self.bus, self.modules = bus, modules
        self.host, self.port, self.path, self.token = host, port, path, token
        self.heartbeat_hz, self.ack_timeout_s, self.version = heartbeat_hz, ack_timeout_s, version
        self.clock = Clock()
        self.session_id = ""
        self.actions: dict[str, ActionHandle] = {}
        self._conn: ServerConnection | None = None
        self._server: Server | None = None
        self._hb_task: asyncio.Task[None] | None = None
        self._seq = 0
        self._hb_paused_until = 0.0
        self._drive: ActionHandle | None = None
        self.face_png: bytes | None = None
        self.face_seq = 0
        self.stats: dict[str, int] = {"rx": 0, "tx": 0, "bad": 0, "connects": 0}

    # ------------------------------------------------------------------ lifecycle
    @property
    def connected(self) -> bool:
        return self._conn is not None and self.hello is not None

    @property
    def bound_port(self) -> int:
        if self._server is None:
            return self.port
        return int(next(iter(self._server.sockets)).getsockname()[1])

    async def start(self) -> None:
        self._server = await serve(self._handle, self.host, self.port, max_size=codec.MAX_MESSAGE)
        self._hb_task = asyncio.create_task(self._heartbeat_loop())
        _log.info("pbp.listening", url=f"ws://{self.host}:{self.bound_port}{self.path}")

    async def stop(self) -> None:
        if self._hb_task:
            self._hb_task.cancel()
        if self._server:
            self._server.close()
            await self._server.wait_closed()

    # ------------------------------------------------------------------ connection
    async def _handle(self, ws: ServerConnection) -> None:
        if ws.request is not None and ws.request.path.split("?")[0] != self.path:
            await ws.close(1008, "wrong path")
            return
        if self._conn is not None:
            _log.info("pbp.replacing_connection")
            await self._conn.close(1012, "replaced")
        self._conn = ws
        self.hello = None
        self.stats["connects"] += 1
        remote = ws.remote_address[0] if ws.remote_address else "?"
        try:
            async for raw in ws:
                self.stats["rx"] += 1
                try:
                    if isinstance(raw, bytes) and raw[:1] == b"\x00":
                        env, data = codec.decode_binary(raw)
                        await self._on_binary(env, data)
                    else:
                        await self._on_text(codec.decode_text(raw), remote)
                except codec.ProtocolError as e:
                    self.stats["bad"] += 1
                    _log.warning("pbp.bad_message", error=str(e)[:200])
        except ConnectionClosed:
            pass
        finally:
            if self._conn is ws:
                self._conn = None
                self.hello = None
                for h in list(self.actions.values()):
                    if not h.done:
                        h.finish(m.ActionResult(action_id=h.action_id, status="failed", detail="robot disconnected"))
                self.actions.clear()
                _log.info("pbp.disconnected")
                await self.bus.publish("robot.link", {"connected": False})

    async def _on_text(self, env: m.Envelope, remote: str) -> None:
        self.clock.observe_robot(env.ts)
        payload = codec.payload_of(env)
        if payload is None:
            return
        t = env.t
        if isinstance(payload, m.Hello):
            if remote not in LOCALHOST and self.token and payload.token != self.token:
                await self.send("hello.ack", m.HelloAck(brain_version=self.version, session_id="", accepted=False, reason="bad token"))
                return
            self.hello = payload
            self.session_id = "s-" + secrets.token_hex(4)
            await self.send("hello.ack", m.HelloAck(brain_version=self.version, session_id=self.session_id))
            _log.info("pbp.hello", robot=payload.robot, fw=payload.fw_version, actions=len(payload.caps.actions))
            await self.bus.publish("robot.link", {"connected": True, "hello": payload})
        elif isinstance(payload, m.Telemetry):
            self.telemetry = payload
            await self.bus.publish("robot.telemetry", payload)
        elif isinstance(payload, m.Sensors):
            self.sensors = payload
            await self.bus.publish("robot.sensors", payload)
        elif isinstance(payload, m.Event):
            await self.bus.publish("robot.event", payload)
        elif isinstance(payload, m.ActionFeedback):
            h = self.actions.get(payload.action_id)
            if h:
                h.on_feedback(payload)
            await self.bus.publish("robot.action_feedback", payload)
        elif isinstance(payload, m.ActionResult):
            h = self.actions.pop(payload.action_id, None)
            if h:
                h.finish(payload)
            await self.bus.publish("robot.action_result", payload)
        elif isinstance(payload, m.SpeakState):
            await self.bus.publish("robot.speak_state", payload)
        elif isinstance(payload, m.UiInput):
            await self.bus.publish("ui.input", payload)
        else:
            _log.debug("pbp.unhandled", t=t)

    async def _on_binary(self, env: m.Envelope, data: bytes) -> None:
        payload = codec.payload_of(env)
        if isinstance(payload, m.FrameHeader) and payload.stream == "face":
            self.face_png = data  # OLED mirror for the dashboard (PNG); not a camera frame
            self.face_seq += 1
        elif isinstance(payload, m.FrameHeader):
            await self.bus.publish("robot.frame", (payload, data))
        elif isinstance(payload, m.PhotoHeader):
            await self.bus.publish("robot.photo", (payload, data))

    async def _heartbeat_loop(self) -> None:
        period = 1.0 / max(0.5, self.heartbeat_hz)
        while True:
            await asyncio.sleep(period)
            if self._conn is None or asyncio.get_running_loop().time() < self._hb_paused_until:
                continue
            self._seq += 1
            degraded = any(v == "degraded" for v in self.modules.snapshot().values())
            await self.send(
                "heartbeat", m.Heartbeat(seq=self._seq, brain_state="degraded" if degraded else "ok", modules=self.modules.snapshot())
            )

    def pause_heartbeat(self, seconds: float) -> None:
        """Watchdog demo: stop the heartbeat for a while; the robot goes Offline and stops brain-owned motion."""
        self._hb_paused_until = asyncio.get_running_loop().time() + max(0.0, seconds)
        _log.warning("pbp.heartbeat_paused", seconds=seconds)

    # ------------------------------------------------------------------ sending
    async def send(self, t: str, payload: m.Msg) -> bool:
        ws = self._conn
        if ws is None:
            return False
        try:
            await ws.send(codec.encode_text(codec.make(t, payload, self.clock.robot_ms())))
            self.stats["tx"] += 1
            return True
        except ConnectionClosed:
            return False

    async def send_binary(self, t: str, header: m.Msg, data: bytes) -> bool:
        ws = self._conn
        if ws is None:
            return False
        try:
            await ws.send(codec.encode_binary(codec.make(t, header, self.clock.robot_ms()), data))
            self.stats["tx"] += 1
            return True
        except ConnectionClosed:
            return False

    async def request_action(
        self, type_: str, args: dict[str, Any] | None = None, priority: int = 50, timeout_s: float = 30.0, source: m.ActionSource = "skill"
    ) -> ActionHandle:
        h = ActionHandle(action_id=codec.next_id("a"), type=type_, args=dict(args or {}))
        h._cancel = lambda reason: self.send("action.cancel", m.ActionCancel(action_id=h.action_id, reason=reason))
        if not self.connected:
            h.finish(m.ActionResult(action_id=h.action_id, status="rejected", detail="robot offline"))
            return h
        self.actions[h.action_id] = h
        await self.send(
            "action.request",
            m.ActionRequest(action_id=h.action_id, type=type_, args=h.args, priority=priority, timeout_s=timeout_s, source=source),
        )
        asyncio.create_task(self._ack_watch(h))
        return h

    async def drive(self, linear: float, angular: float, priority: int = 70) -> str:
        """Remote drive (F43): one drive_velocity action whose deadman is refreshed by re-sending the same id.
        Speeds are clamped here and capped again by the robot's own limits and SafetyVeto."""
        linear, angular = max(-0.12, min(0.12, linear)), max(-2.5, min(2.5, angular))
        h = self._drive
        if h is None or h.done:
            h = await self.request_action(
                "drive_velocity", {"linear": linear, "angular": angular}, priority=priority, timeout_s=0, source="ui"
            )
            self._drive = h
        else:
            await self.send(
                "action.request",
                m.ActionRequest(
                    action_id=h.action_id,
                    type="drive_velocity",
                    args={"linear": linear, "angular": angular},
                    priority=priority,
                    source="ui",
                ),
            )
        return h.action_id

    async def _ack_watch(self, h: ActionHandle) -> None:
        await asyncio.sleep(self.ack_timeout_s)
        if not h.feedback and not h.done:
            self.actions.pop(h.action_id, None)
            h.finish(m.ActionResult(action_id=h.action_id, status="timed_out", detail="no ack from the robot within 2 s"))

    async def cancel_all(self, reason: str = "") -> None:
        for h in list(self.actions.values()):
            await h.cancel(reason)
