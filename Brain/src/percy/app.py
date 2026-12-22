"""percy entry point: `percy run --profile laptop` starts the PBP server (SimHAL), the dashboard and the modules.

One asyncio process (spec 12). Modules register on the bus and report their health; heavy inference runs in
thread/process pools inside each module. Later phases plug in voice (P8), dialogue (P9), vision (P10) and
companion skills (P11) through `Percy.add_module`.
"""

from __future__ import annotations

import asyncio
import contextlib
import signal
import time
from collections import deque
from typing import Any, Protocol

import structlog
import typer
import uvicorn

from percy import __version__
from percy import config as config_mod
from percy import logging as plog
from percy.alerts import AlertCenter
from percy.bus import Bus
from percy.hal.sim_hal import SimHAL
from percy.metrics.latency import LatencyRecorder
from percy.modules import Modules
from percy.protocol import models as m

_log = structlog.get_logger("percy")
SHUTDOWN_S = 2  # open panels hold streams and WebSockets that never end by themselves
cli = typer.Typer(add_completion=False, help="percy: the PerceptBot D3 brain")


class Module(Protocol):
    """A brain module (voice, dialogue, vision...)."""

    name: str

    async def start(self, percy: Percy) -> None: ...

    async def stop(self) -> None: ...


class Percy:
    def __init__(self, cfg: config_mod.Config) -> None:
        self.cfg = cfg
        self.bus = Bus()
        self.modules = Modules()
        self.hal: Any
        if cfg.hal.kind == "real":
            from percy.hal.real_hal import RealHAL

            self.hal = RealHAL(self.bus, self.modules, cfg.hal.serial_port, cfg.hal.baud)
        else:
            self.hal = SimHAL(
                self.bus,
                self.modules,
                cfg.pbp.host,
                cfg.pbp.port,
                cfg.pbp.path,
                cfg.pbp.token,
                cfg.pbp.heartbeat_hz,
                cfg.pbp.action_ack_timeout_s,
                f"percy {__version__}",
            )
        self.latency = LatencyRecorder(cfg.data_dir)
        self.events: deque[dict[str, Any]] = deque(maxlen=60)
        self.started = time.time()
        self._mods: list[Module] = []
        # Filled by the dialogue layer (P9) when installed.
        self.store: Any = None
        self.people: Any = None
        self.skills: Any = None
        self.brain: Any = None
        self.vision: Any = None
        self.voice: Any = None
        self.alerts = AlertCenter(self)
        self.sensor_view: bool | None = None  # is Unity showing its sensor view? (it reports by ui.input)
        self.bus.on("robot.event", self._on_event)
        self.bus.on("robot.link", self._on_link)

    def add_module(self, mod: Module) -> None:
        self._mods.append(mod)

    async def start(self) -> None:
        self.cfg.data_dir.mkdir(parents=True, exist_ok=True)
        self.modules.set("pbp", "available")
        await self.hal.start()
        for mod in self._mods:
            try:
                await mod.start(self)
            except Exception as e:  # a broken optional module never stops the brain
                self.modules.set(mod.name, "off", f"failed to start: {e}")
                _log.exception("module.start_failed", module=mod.name)

    async def stop(self) -> None:
        for mod in reversed(self._mods):
            with contextlib.suppress(Exception):
                await mod.stop()
        await self.hal.stop()

    async def _on_event(self, e: m.Event) -> None:
        self.events.append({"time": time.strftime("%H:%M:%S"), "kind": e.kind, "detail": e.detail})

    async def _on_link(self, info: dict[str, Any]) -> None:
        self.events.append(
            {"time": time.strftime("%H:%M:%S"), "kind": "link", "detail": "connected" if info.get("connected") else "disconnected"}
        )

    def health(self) -> dict[str, Any]:
        mods = self.modules.details()
        down = [k for k, v in mods.items() if v["state"] == "off"]
        status = "ok" if not down else "degraded"
        return {
            "status": status,
            "robot_connected": self.hal.connected,
            "uptime_s": round(time.time() - self.started, 1),
            "version": __version__,
            "profile": self.cfg.profile,
            "modules": mods,
        }

    def state(self) -> dict[str, Any]:
        t = self.hal.telemetry
        return {
            "robot": {"connected": self.hal.connected, "name": self.hal.hello.robot if self.hal.hello else None, "stats": self.hal.stats},
            "telemetry": t.model_dump(mode="json") if t and self.hal.connected else None,
            "modules": self.modules.details(),
            "events": list(self.events)[-30:],
            "latency": self.latency.summary(),
            "panel": self.bus.last.get("ui.panel"),
            "alert": self.alerts.view(),
            "sensor_view": self.sensor_view if self.hal.connected else None,
            "brain": {
                "version": __version__,
                "profile": self.cfg.profile,
                "uptime_s": round(time.time() - self.started, 1),
                "llm": self.cfg.llm.model,
                "voice": getattr(self.voice, "state", "off") if self.voice is not None else "off",
                "online": bool(self.cfg.online.enabled),
                "sim": self.hal.__class__.__name__ == "SimHAL",
            },
        }


async def _serve(cfg: config_mod.Config, dev: bool) -> None:
    from percy.web.server import create_app

    percy = Percy(cfg)
    _install_modules(percy)
    await percy.start()
    server = uvicorn.Server(
        uvicorn.Config(
            create_app(percy),
            host=cfg.web.host,
            port=cfg.web.port,
            log_level="info" if dev else "warning",
            lifespan="off",
            timeout_graceful_shutdown=SHUTDOWN_S,
        )
    )
    stop = asyncio.Event()
    loop = asyncio.get_running_loop()
    for sig in (signal.SIGINT, signal.SIGTERM):
        with contextlib.suppress(NotImplementedError):
            loop.add_signal_handler(sig, stop.set)
    web = asyncio.create_task(server.serve())
    _log.info("percy.ready", dashboard=f"http://localhost:{cfg.web.port}", pbp=f"ws://{cfg.pbp.host}:{cfg.pbp.port}{cfg.pbp.path}")
    await stop.wait()
    server.should_exit = True
    await web
    await percy.stop()


def _install_modules(percy: Percy) -> None:
    """Optional modules (added by later phases); each import is guarded so a missing extra only degrades."""
    import importlib

    for path in (
        "percy.audio.pipeline:VoiceModule",
        "percy.dialogue.manager:DialogueModule",
        "percy.vision.pipeline:VisionModule",
        "percy.companion:CompanionModule",
    ):
        mod_name, cls_name = path.split(":")
        try:
            cls = getattr(importlib.import_module(mod_name), cls_name)
        except ImportError as e:
            if not (e.name or "").startswith("percy."):
                percy.modules.set(cls_name.replace("Module", "").lower(), "off", f"missing dependency: {e.name}")
            continue
        percy.add_module(cls())


@cli.command()
def run(
    profile: str = typer.Option("laptop", help="config/profiles/<name>.yaml"), dev: bool = typer.Option(False, help="debug logs")
) -> None:
    """Run the brain: PBP server + dashboard + modules."""
    cfg = config_mod.load(profile)
    plog.setup(cfg.data_dir, dev)
    asyncio.run(_serve(cfg, dev))


@cli.command()
def models(profile: str = typer.Option("laptop"), voices: str = typer.Option("", help="comma list; default all three")) -> None:
    """Download runtime models (Piper voices, Silero VAD, wake word, the Ollama LLM) into Brain/models."""
    from percy.models_dl import fetch_all

    cfg = config_mod.load(profile)
    plog.setup(None)
    done = fetch_all(cfg.models_dir, cfg.llm.model, [v for v in voices.split(",") if v] or None)
    print("ready:", ", ".join(done))


@cli.command()
def health(port: int = 8081) -> None:
    """Print /health of a running brain."""
    import json
    import urllib.request

    with urllib.request.urlopen(f"http://127.0.0.1:{port}/health", timeout=3) as r:  # noqa: S310 - localhost only
        print(json.dumps(json.loads(r.read()), indent=1))


def main() -> None:
    cli()


if __name__ == "__main__":
    main()
