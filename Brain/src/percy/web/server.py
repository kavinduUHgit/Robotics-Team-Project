"""Web dashboard (port 8081): GET /health, GET /api/state, WS /ws (live state at 5 Hz), POST /api/action, static UI.

P12 dashboard v2 (spec 17): Live, Skills, Timers & Alarms, Memory, Photos, Settings, Metrics, Logs (routes in api.py);
other devices pair with the token (auth.py, pairing.py); schedule items and alerts are in schedule.py.
"""

from __future__ import annotations

import asyncio
import contextlib
from pathlib import Path
from typing import TYPE_CHECKING, Any

from fastapi import FastAPI, WebSocket, WebSocketDisconnect
from fastapi.responses import FileResponse, JSONResponse, StreamingResponse
from fastapi.staticfiles import StaticFiles
from pydantic import BaseModel

from percy.web import api, pairing, schedule
from percy.web.auth import PairingMiddleware, PairingToken

if TYPE_CHECKING:
    from percy.app import Percy

STATIC = Path(__file__).parent / "static"


class ActionBody(BaseModel):
    type: str
    args: dict[str, Any] = {}
    priority: int = 60


class SayBody(BaseModel):
    text: str


class NotifyBody(BaseModel):
    app: str = "phone"
    title: str = ""
    body: str = ""


def create_app(percy: Percy) -> FastAPI:
    app = FastAPI(title="percy", docs_url="/api/docs")
    token = PairingToken(percy.cfg.web.token, percy.cfg.data_dir / "web_token")
    app.add_middleware(PairingMiddleware, token=token)
    app.mount("/static", StaticFiles(directory=STATIC), name="static")
    api.register(app, percy)
    schedule.register(app, percy)
    pairing.register(app, percy, token)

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

    @app.post("/notify")
    async def notify(n: NotifyBody) -> dict[str, Any]:
        """F26 notifications bridge: the robot turns to you and says who it's from; content only when asked."""
        comp = getattr(percy, "companion", None)
        if comp is None:
            return {"error": "companion module not running"}
        return await comp.notify(n.app, n.title, n.body)  # type: ignore[no-any-return]

    @app.get("/drive")
    async def drive_page() -> FileResponse:
        return FileResponse(STATIC / "drive.html")

    @app.get("/drive/stream")
    async def drive_stream() -> StreamingResponse:
        """MJPEG of the robot camera (the frames vision already receives)."""

        async def gen():  # type: ignore[no-untyped-def]
            last = -1
            while True:
                vis = percy.vision
                f = vis.latest_frame if vis else None
                if f is not None and f.seq != last:
                    last = f.seq
                    jpg = vis.jpeg(70)
                    if jpg:
                        yield b"--frame\r\nContent-Type: image/jpeg\r\n\r\n" + jpg + b"\r\n"
                await asyncio.sleep(0.07)

        return StreamingResponse(gen(), media_type="multipart/x-mixed-replace; boundary=frame")

    @app.websocket("/ws/drive")
    async def ws_drive(sock: WebSocket) -> None:
        await sock.accept()
        try:
            while True:
                msg = await asyncio.wait_for(sock.receive_json(), timeout=0.5)
                await percy.hal.drive(float(msg.get("linear", 0)), float(msg.get("angular", 0)))  # type: ignore[attr-defined]
        except (TimeoutError, WebSocketDisconnect, RuntimeError):
            await percy.hal.drive(0.0, 0.0)  # type: ignore[attr-defined]  # let go = stop (the deadman would anyway)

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
