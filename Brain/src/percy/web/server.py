"""Web dashboard (port 8081): GET /health, GET /api/state, WS /ws (live state at 5 Hz), POST /api/action, static UI.

P7 shows link, telemetry, modules, events and latency; P12 grows it into the full dashboard.
"""

from __future__ import annotations

import asyncio
import contextlib
from pathlib import Path
from typing import TYPE_CHECKING, Any

from fastapi import FastAPI, WebSocket, WebSocketDisconnect
from fastapi.responses import FileResponse, JSONResponse
from fastapi.staticfiles import StaticFiles
from pydantic import BaseModel

if TYPE_CHECKING:
    from percy.app import Percy

STATIC = Path(__file__).parent / "static"


class ActionBody(BaseModel):
    type: str
    args: dict[str, Any] = {}
    priority: int = 60


class SayBody(BaseModel):
    text: str


def create_app(percy: Percy) -> FastAPI:
    app = FastAPI(title="percy", docs_url="/api/docs")
    app.mount("/static", StaticFiles(directory=STATIC), name="static")

    @app.get("/")
    async def index() -> FileResponse:
        return FileResponse(STATIC / "index.html")

    @app.get("/health")
    async def health() -> JSONResponse:
        st = percy.health()
        return JSONResponse(st, status_code=200 if st["status"] != "down" else 503)

    @app.get("/api/state")
    async def state() -> dict[str, Any]:
        return percy.state()

    @app.post("/api/action")
    async def action(body: ActionBody) -> dict[str, Any]:
        h = await percy.hal.request_action(body.type, body.args, priority=body.priority, source="ui")
        return {"action_id": h.action_id, "status": h.status}

    @app.post("/api/cancel_all")
    async def cancel_all() -> dict[str, str]:
        await percy.hal.cancel_all("dashboard")
        return {"ok": "cancelled"}

    @app.post("/api/heartbeat_pause")
    async def heartbeat_pause(seconds: float = 3.0) -> dict[str, float]:
        """Watchdog demo: drive with a brain action, pause the heartbeat, watch the robot stop."""
        percy.hal.pause_heartbeat(min(seconds, 30.0))
        return {"paused_s": seconds}

    @app.post("/api/text")
    async def text(body: SayBody) -> dict[str, Any]:
        """Typed input (the fallback when STT is down): goes through the same dialogue path as speech."""
        await percy.bus.publish("audio.transcript", {"text": body.text, "source": "typed"})
        return {"ok": True}

    @app.post("/api/vision_source")
    async def vision_source(source: str = "robotcam") -> dict[str, str]:
        """Switch frames between the robot camera and the laptop webcam (webcam drives the avatar's head)."""
        if percy.vision is None or source not in ("robotcam", "webcam"):
            return {"error": "vision not running or bad source"}
        await percy.vision.set_source(source)
        return {"source": source}

    @app.get("/photos")
    async def photos() -> list[dict[str, Any]]:
        if percy.store is None:
            return []
        return [dict(r) for r in percy.store.q("SELECT id, w, h, created, people FROM photos ORDER BY created DESC LIMIT 200")]

    @app.get("/photos/{photo_id}", response_model=None)
    async def photo(photo_id: str) -> FileResponse | JSONResponse:
        """Gallery link from the QR code on the robot's face (F12)."""
        if percy.store is None or not photo_id.replace("-", "").isalnum():
            return JSONResponse({"error": "not found"}, status_code=404)
        rows = percy.store.q("SELECT path FROM photos WHERE id=?", (photo_id,))
        path = Path(rows[0]["path"]) if rows else None
        if path is None or not path.exists() or percy.cfg.data_dir not in path.resolve().parents:
            return JSONResponse({"error": "not found"}, status_code=404)
        return FileResponse(path, media_type="image/jpeg")

    @app.websocket("/ws")
    async def ws(sock: WebSocket) -> None:
        await sock.accept()
        try:
            while True:
                await sock.send_json(percy.state())
                with contextlib.suppress(asyncio.TimeoutError):
                    msg = await asyncio.wait_for(sock.receive_json(), timeout=0.2)
                    if msg.get("op") == "action":
                        await percy.hal.request_action(msg["type"], msg.get("args", {}), priority=60, source="ui")
                    elif msg.get("op") == "text":
                        await percy.bus.publish("audio.transcript", {"text": msg.get("text", ""), "source": "typed"})
        except (WebSocketDisconnect, RuntimeError):
            return

    return app
