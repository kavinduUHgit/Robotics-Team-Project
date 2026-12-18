"""In-process async pub/sub bus.

Topics: audio.wake, audio.transcript, dialogue.reply, robot.telemetry, robot.sensors, robot.event, robot.link,
vision.detections, ui.input, metrics.trace, ... Handlers are sync or async callables; a failing handler is logged and
never breaks the publisher. `stream(topic)` gives an async iterator with a bounded queue (oldest dropped).
"""

from __future__ import annotations

import asyncio
import inspect
from collections import defaultdict
from collections.abc import AsyncIterator, Awaitable, Callable
from typing import Any

import structlog

Handler = Callable[[Any], Awaitable[None] | None]
_log = structlog.get_logger("bus")


class Bus:
    def __init__(self) -> None:
        self._handlers: dict[str, list[Handler]] = defaultdict(list)
        self._queues: dict[str, list[asyncio.Queue[Any]]] = defaultdict(list)
        self.counts: dict[str, int] = defaultdict(int)
        self.last: dict[str, Any] = {}

    def on(self, topic: str, handler: Handler) -> Callable[[], None]:
        """Subscribe; returns an unsubscribe function."""
        self._handlers[topic].append(handler)

        def off() -> None:
            if handler in self._handlers[topic]:
                self._handlers[topic].remove(handler)

        return off

    async def publish(self, topic: str, payload: Any = None) -> None:
        self.counts[topic] += 1
        self.last[topic] = payload
        calls = [(h, payload) for h in self._handlers.get(topic, ())]
        calls += [(h, (topic, payload)) for h in self._handlers.get("*", ())]
        for h, arg in calls:
            try:
                r = h(arg)
                if inspect.isawaitable(r):
                    await r
            except Exception:
                _log.exception("bus.handler_failed", topic=topic)
        for q in self._queues.get(topic, ()):
            if q.full():
                q.get_nowait()
            q.put_nowait(payload)

    def publish_nowait(self, topic: str, payload: Any = None) -> None:
        """Fire and forget from sync code running inside the event loop."""
        asyncio.get_running_loop().create_task(self.publish(topic, payload))

    async def stream(self, topic: str, maxsize: int = 64) -> AsyncIterator[Any]:
        q: asyncio.Queue[Any] = asyncio.Queue(maxsize)
        self._queues[topic].append(q)
        try:
            while True:
                yield await q.get()
        finally:
            self._queues[topic].remove(q)

    async def wait_for(self, topic: str, predicate: Callable[[Any], bool] = lambda _: True, timeout: float | None = None) -> Any:
        fut: asyncio.Future[Any] = asyncio.get_running_loop().create_future()

        def h(p: Any) -> None:
            if not fut.done() and predicate(p):
                fut.set_result(p)

        off = self.on(topic, h)
        try:
            return await asyncio.wait_for(fut, timeout)
        finally:
            off()
