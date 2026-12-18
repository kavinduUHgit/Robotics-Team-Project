import asyncio
import os

from percy import config
from percy.bus import Bus
from percy.metrics.latency import LatencyRecorder


async def test_bus_publish_stream_wildcard() -> None:
    bus = Bus()
    seen: list[object] = []
    every: list[object] = []
    bus.on("a", seen.append)
    bus.on("*", every.append)

    async def boom(_: object) -> None:
        raise RuntimeError("handler errors are contained")

    bus.on("a", boom)
    await bus.publish("a", 1)
    assert seen == [1] and every == [("a", 1)]
    waiter = asyncio.create_task(bus.wait_for("b", lambda p: p == 2, timeout=1))
    await asyncio.sleep(0)
    await bus.publish("b", 1)
    await bus.publish("b", 2)
    assert await waiter == 2


def test_config_profiles_and_env(monkeypatch) -> None:  # type: ignore[no-untyped-def]
    c = config.load("laptop")
    assert c.web.port == 8081 and c.pbp.port == 8765 and c.debug.record_audio is False
    ci = config.load("ci")
    assert ci.audio.stt == "off" and ci.vision.enabled is False
    monkeypatch.setenv("PERCY__LLM__MODEL", "tiny")
    assert config.load("laptop").llm.model == "tiny"
    os.environ.pop("PERCY__LLM__MODEL", None)


def test_latency_summary(tmp_path) -> None:  # type: ignore[no-untyped-def]
    rec = LatencyRecorder(tmp_path)
    for i in range(5):
        t = rec.start()
        t.marks["stt"] = 100.0 + i
        rec.finish(t)
    assert rec.summary()["stt"]["p50"] == 102.0
    assert (tmp_path / "metrics" / "latency.jsonl").read_text().count("\n") == 5
