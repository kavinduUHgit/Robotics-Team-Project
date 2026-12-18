"""Dashboard v2 routes (spec 17): skills, schedule, memory, settings, metrics, logs, face stream, chat history.

Settings only reach a whitelist of brain options (voice, privacy, online, vision source, LLM model); nothing here can
touch the robot's safety (that lives in Unity firmware and `config.set` has its own whitelist there).
"""

from __future__ import annotations

import asyncio
import time
from typing import TYPE_CHECKING, Any

from fastapi import FastAPI
from fastapi.responses import JSONResponse, StreamingResponse
from pydantic import BaseModel

from percy.logging import RECENT
from percy.protocol import models as m

if TYPE_CHECKING:
    from percy.app import Percy

SETTINGS: dict[str, type] = {
    "privacy.camera": bool,
    "privacy.mic": bool,
    "privacy.memory": bool,
    "online.enabled": bool,
    "vision.source": str,
    "vision.fps": float,
    "audio.wake_threshold": float,
    "audio.tts_voice": str,
    "llm.model": str,
    "llm.temperature": float,
}


class SettingBody(BaseModel):
    key: str
    value: Any


class ForgetBody(BaseModel):
    kind: str  # fact | person | face | everything
    id: int | None = None
    name: str | None = None


class ToolBody(BaseModel):
    name: str
    args: dict[str, Any] = {}


class CancelBody(BaseModel):
    kind: str  # timer | alarm
    label: str | None = None


def _get(cfg: Any, key: str) -> Any:
    sec, name = key.split(".", 1)
    return getattr(getattr(cfg, sec), name)


def register(app: FastAPI, percy: Percy) -> None:
    @app.get("/api/skills")
    async def skills() -> list[dict[str, Any]]:
        reg = percy.skills
        if reg is None:
            return []
        return [
            {"name": t.name, "skill": s.name, "description": t.description, "examples": t.examples, "online_only": t.online_only}
            for s in reg.skills
            for t in s.tools()
        ]

    @app.post("/api/tool")
    async def tool(b: ToolBody) -> dict[str, str]:
        """Quick-action buttons run the same skill tools the LLM uses (none of them can touch robot safety)."""
        if percy.skills is None or b.name not in percy.skills.tools:
            return {"error": f"no tool {b.name}"}
        return {"result": await percy.skills.call(b.name, b.args)}

    @app.get("/api/schedule")
    async def schedule() -> dict[str, Any]:
        return percy.bus.last.get("ui.panel") or {}

    @app.post("/api/schedule/cancel")
    async def cancel(b: CancelBody) -> dict[str, str]:
        tool = {"timer": "cancel_timer", "alarm": "cancel_alarm"}.get(b.kind)
        if percy.skills is None or tool is None:
            return {"error": "unavailable"}
        return {"result": await percy.skills.call(tool, {"label": b.label})}

    @app.get("/api/memory")
    async def memory() -> dict[str, Any]:
        st = percy.store
        if st is None:
            return {"people": [], "facts": []}
        people = [
            {"id": r["id"], "name": r["name"], "has_face": r["face_template"] is not None, "last_seen": r["last_seen"]}
            for r in st.q("SELECT * FROM people ORDER BY name")
        ]
        facts = [
            {"id": r["id"], "text": r["text"], "about": r["about"], "importance": r["importance"]}
            for r in st.q("SELECT id, text, about, importance FROM facts ORDER BY id DESC LIMIT 300")
        ]
        return {"people": people, "facts": facts}

    @app.get("/api/memory/export")
    async def export() -> JSONResponse:
        data = percy.store.export_json() if percy.store else {}
        return JSONResponse(data, headers={"Content-Disposition": "attachment; filename=percy-memory.json"})

    @app.post("/api/memory/forget")
    async def forget(b: ForgetBody) -> dict[str, Any]:
        st = percy.store
        if st is None:
            return {"error": "memory off"}
        if b.kind == "fact" and b.id is not None:
            st.x("DELETE FROM facts WHERE id=?", (b.id,))
        elif b.kind in ("person", "face") and b.name:
            st.forget_person(b.name, face_only=b.kind == "face")
            await percy.bus.publish("vision.forget_faces", None)
            vis = percy.vision
            if vis is not None and vis.faces is not None and percy.people is not None:
                vis.faces.known = percy.people.faces()
        elif b.kind == "everything":
            st.forget_everything()
            await percy.bus.publish("vision.forget_faces", None)
        else:
            return {"error": "bad request"}
        return {"ok": True}

    @app.get("/api/settings")
    async def settings() -> dict[str, Any]:
        return {k: _get(percy.cfg, k) for k in SETTINGS}

    @app.post("/api/settings")
    async def set_setting(b: SettingBody) -> dict[str, Any]:
        if b.key not in SETTINGS:
            return {"error": f"{b.key} is not a dashboard setting"}
        try:
            value = SETTINGS[b.key](b.value) if SETTINGS[b.key] is not bool else b.value in (True, "true", 1, "1", "on")
        except (TypeError, ValueError):
            return {"error": "bad value"}
        sec, name = b.key.split(".", 1)
        setattr(getattr(percy.cfg, sec), name, value)
        if b.key == "vision.source" and percy.vision is not None and value in ("robotcam", "webcam"):
            await percy.vision.set_source(value)
        if b.key == "privacy.mic":
            await percy.bus.publish("voice.control", "unmute" if value else "mute")
        if b.key == "online.enabled" and percy.skills is not None and not value:
            percy.skills.online = False
        return {"key": b.key, "value": value}

    @app.get("/api/metrics")
    async def metrics() -> dict[str, Any]:
        vis = percy.vision
        return {
            "latency": percy.latency.summary(),
            "modules": percy.modules.snapshot(),
            "vision": vis.stats if vis else None,
            "uptime_s": round(time.time() - percy.started, 1),
        }

    @app.get("/api/logs")
    async def logs(n: int = 200, level: str = "") -> list[dict[str, Any]]:
        rows = [r for r in RECENT if not level or r.get("level") == level]
        return rows[-max(1, min(n, 500)) :]

    @app.get("/api/chat")
    async def chat(n: int = 40) -> list[dict[str, Any]]:
        if percy.store is None:
            return []
        rows = percy.store.q("SELECT role, text, t FROM conversations ORDER BY id DESC LIMIT ?", (max(1, min(n, 200)),))
        return [dict(r) for r in reversed(rows)]

    @app.get("/face/stream")
    async def face_stream() -> StreamingResponse:
        """The robot's face as it is now (PNG frames from Unity's OLED), multipart for an <img>."""
        hal = percy.hal
        await hal.send("subscribe", m.Subscribe(stream="face", enabled=True, fps=5))

        async def gen():  # type: ignore[no-untyped-def]
            last = -1
            try:
                while True:
                    seq = getattr(hal, "face_seq", 0)
                    png = getattr(hal, "face_png", None)
                    if png and seq != last:
                        last = seq
                        yield b"--frame\r\nContent-Type: image/png\r\n\r\n" + png + b"\r\n"
                    await asyncio.sleep(0.1)
            finally:
                await hal.send("subscribe", m.Subscribe(stream="face", enabled=False))

        return StreamingResponse(gen(), media_type="multipart/x-mixed-replace; boundary=frame")
