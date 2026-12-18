"""Hardware abstraction layer: the brain talks to a robot only through this interface (spec 12).

SimHAL speaks PBP to Unity; RealHAL (P16) will speak the same high-level language to the Pi's motion stack. The brain
only ever sends high-level actions, never PWM (ADR 001/008).
"""

from __future__ import annotations

import abc
import asyncio
from collections.abc import Callable
from dataclasses import dataclass, field
from typing import Any

from percy.protocol import models as m

TERMINAL = {"succeeded", "failed", "cancelled", "preempted", "rejected", "timed_out"}


@dataclass
class ActionHandle:
    """A running robot action: await `result()`, watch `feedback`, call `cancel()`."""

    action_id: str
    type: str
    args: dict[str, Any]
    status: str = "pending"
    progress: float = 0.0
    detail: str = ""
    feedback: list[m.ActionFeedback] = field(default_factory=list)
    _done: asyncio.Future[m.ActionResult] | None = None
    _cancel: Callable[[str], Any] | None = None

    def __post_init__(self) -> None:
        self._done = asyncio.get_running_loop().create_future()

    @property
    def done(self) -> bool:
        return self._done is not None and self._done.done()

    def on_feedback(self, fb: m.ActionFeedback) -> None:
        self.status, self.progress, self.detail = fb.status, fb.progress, fb.detail
        self.feedback.append(fb)

    def finish(self, r: m.ActionResult) -> None:
        self.status, self.detail = r.status, r.detail
        if self._done is not None and not self._done.done():
            self._done.set_result(r)

    async def result(self, timeout: float | None = None) -> m.ActionResult:
        assert self._done is not None
        return await asyncio.wait_for(asyncio.shield(self._done), timeout)

    async def cancel(self, reason: str = "") -> None:
        if self._cancel is not None and not self.done:
            r = self._cancel(reason)
            if asyncio.iscoroutine(r):
                await r


class HAL(abc.ABC):
    """What the brain may do with a robot."""

    telemetry: m.Telemetry | None = None
    sensors: m.Sensors | None = None
    hello: m.Hello | None = None

    @property
    @abc.abstractmethod
    def connected(self) -> bool: ...

    @abc.abstractmethod
    async def start(self) -> None: ...

    @abc.abstractmethod
    async def stop(self) -> None: ...

    @abc.abstractmethod
    async def request_action(self, type_: str, args: dict[str, Any] | None = None, priority: int = 50,
                             timeout_s: float = 30.0, source: m.ActionSource = "skill") -> ActionHandle: ...

    @abc.abstractmethod
    async def cancel_all(self, reason: str = "") -> None: ...

    @abc.abstractmethod
    async def send(self, t: str, payload: m.Msg) -> bool: ...

    @abc.abstractmethod
    async def send_binary(self, t: str, header: m.Msg, data: bytes) -> bool: ...

    # Convenience wrappers ---------------------------------------------------------------------------------------
    async def face(self, op: str, **kw: Any) -> bool:
        return await self.send("face", m.Face(op=op, **kw))  # type: ignore[arg-type]

    async def led(self, pattern: str, colour: str = "#33aaff", **kw: Any) -> bool:
        return await self.send("led", m.Led(pattern=pattern, colour=colour, **kw))  # type: ignore[arg-type]

    async def speak(self, utterance_id: str, text: str, wav: bytes, emotion: str = "neutral", sample_rate: int = 22050) -> bool:
        return await self.send_binary("speak", m.SpeakHeader(utterance_id=utterance_id, text=text, emotion=emotion,
                                                              sample_rate=sample_rate), wav)

    async def sound(self, name: str, volume: float = 1.0) -> bool:
        return await self.send("sound", m.Sound(name=name, volume=volume))

    async def subscribe_camera(self, fps: float = 5.0, w: int = 640, h: int = 480, enabled: bool = True) -> bool:
        return await self.send("subscribe", m.Subscribe(fps=fps, w=w, h=h, enabled=enabled))

    async def toast(self, text: str, seconds: float = 3.0) -> bool:
        return await self.send("ui", m.Ui(kind="toast", toast=m.Toast(text=text, seconds=seconds)))
