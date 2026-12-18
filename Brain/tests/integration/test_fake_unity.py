"""A full Percy (dialogue + skills) driven by FakeUnity over a real PBP socket: typed line → action on the body."""

import asyncio

from percy import config
from percy.app import Percy
from percy.dialogue.manager import DialogueModule
from percy.evals.fake_unity import FakeUnity


async def test_typed_say_reaches_the_body(tmp_path) -> None:  # type: ignore[no-untyped-def]
    cfg = config.load(
        "laptop",
        extra={"paths": {"data_dir": str(tmp_path)}, "audio": {"stt": "off", "tts": "off"}, "pbp": {"port": 0}, "llm": {"provider": "off"}},
    )
    p = Percy(cfg)
    p.add_module(DialogueModule())
    await p.start()
    try:
        async with FakeUnity(f"ws://127.0.0.1:{p.hal.bound_port}{cfg.pbp.path}") as body:
            await body.say("spin around")
            for _ in range(100):
                if body.actions:
                    break
                await asyncio.sleep(0.02)
            assert body.action_types() == ["spin"]
            assert p.hal.connected and p.hal.telemetry is not None
    finally:
        await p.stop()
