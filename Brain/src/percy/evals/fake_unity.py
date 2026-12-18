"""FakeUnity: a scripted PBP client that stands in for the Unity twin in integration tests and evals.

It says hello, streams telemetry, accepts every action.request (feedback running → result succeeded after
`action_s`) and records what it received. Face/sound/voice commands are recorded too. No robot logic: it only
plays the protocol, so tests can check what the brain asked the body to do.
"""

from __future__ import annotations

import asyncio
import contextlib
import json
import time
from pathlib import Path
from typing import Any

from websockets.asyncio.client import ClientConnection, connect

from percy.protocol import codec
from percy.protocol import models as m

EXAMPLES = Path(__file__).resolve().parents[4] / "Protocol" / "examples"


class FakeUnity:
    def __init__(self, url: str, action_s: float = 0.05, fail_types: set[str] | None = None) -> None:
        self.url = url
        self.action_s = action_s
        self.fail_types = fail_types or set()
        self.received: list[dict[str, Any]] = []
        self.actions: list[dict[str, Any]] = []
        self._ws: ClientConnection | None = None
        self._task: asyncio.Task[None] | None = None
        self._tele: asyncio.Task[None] | None = None

    async def __aenter__(self) -> FakeUnity:
        self._ws = await connect(self.url)
        await self._ws.send((EXAMPLES / "hello.json").read_text())
        self._task = asyncio.create_task(self._reader())
        self._tele = asyncio.create_task(self._telemetry())
        await self.wait_for("hello.ack")
        return self

    async def __aexit__(self, *exc: object) -> None:
        for t in (self._tele, self._task):
            if t is not None:
                t.cancel()
                with contextlib.suppress(asyncio.CancelledError, Exception):
                    await t
        if self._ws is not None:
            await self._ws.close()

    def types(self) -> list[str]:
        return [d["t"] for d in self.received]

    def action_types(self) -> list[str]:
        return [a["type"] for a in self.actions]

    async def wait_for(self, t: str, timeout: float = 2.0) -> dict[str, Any]:
        async def loop() -> dict[str, Any]:
            while True:
                for d in self.received:
                    if d["t"] == t:
                        return d
                await asyncio.sleep(0.01)

        return await asyncio.wait_for(loop(), timeout)

    async def _send(self, t: str, payload: Any) -> None:
        assert self._ws is not None
        await self._ws.send(codec.encode_text(codec.make(t, payload, int(time.time() * 1000), src="unity")))

    async def say(self, text: str) -> None:
        """Type a line to the brain, as the Demo Director does (ui.input panel "say")."""
        await self._send("ui.input", m.UiInput(kind="text", panel="say", value=text))

    async def _telemetry(self) -> None:
        assert self._ws is not None
        raw = (EXAMPLES / "telemetry.json").read_text()
        while True:
            await self._ws.send(raw)
            await asyncio.sleep(0.2)

    async def _reader(self) -> None:
        assert self._ws is not None
        async for raw in self._ws:
            if isinstance(raw, bytes):
                continue
            d = json.loads(raw)
            self.received.append(d)
            if d["t"] == "action.request":
                self.actions.append(d["p"])
                asyncio.create_task(self._run_action(d["p"]))

    async def _run_action(self, p: dict[str, Any]) -> None:
        aid = p["action_id"]
        await self._send("action.feedback", m.ActionFeedback(action_id=aid, status="running", progress=0.0))
        await asyncio.sleep(self.action_s)
        status = "failed" if p["type"] in self.fail_types else "succeeded"
        await self._send("action.result", m.ActionResult(action_id=aid, status=status))
