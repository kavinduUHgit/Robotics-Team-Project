"""Dashboard v2 routes (spec 17): skills, schedule, memory, settings, metrics, logs, face stream, chat history.

Settings only reach a whitelist of brain options (voice, privacy, online, vision source, LLM model); nothing here can
touch the robot's safety (that lives in Unity firmware and `config.set` has its own whitelist there).
"""

from __future__ import annotations

import asyncio
import time
from typing import TYPE_CHECKING, Any

import numpy as np
from fastapi import FastAPI, Request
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


VOICE_RATE = 16000
VOICE_MAX_S = 30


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

    @app.post("/api/voice")
    async def voice(request: Request) -> dict[str, Any]:
        """Push-to-talk from a browser: the body is 16 kHz mono PCM16. Transcribed here, locally; never stored."""
        v = percy.voice
        if v is None:
            return {"error": "the voice module isn't running"}
        body = await request.body()
        if len(body) < 2 or len(body) > VOICE_RATE * 2 * VOICE_MAX_S:
            return {"error": f"no audio, or longer than {VOICE_MAX_S} s"}
        audio = np.frombuffer(body[: len(body) // 2 * 2], dtype="<i2").astype(np.float32) / 32768.0
        return await v.web_utterance(audio)  # type: ignore[no-any-return]

    @app.post("/api/voice/ptt")
    async def voice_ptt(down: bool = True) -> dict[str, Any]:
        """Hold-to-talk on the robot's own microphone (for phones whose browser can't use the mic over plain http)."""
        if percy.voice is None:
            return {"error": "the voice module isn't running"}
        await percy.voice.robot_ptt(down)
        return {"ok": True, "down": down}

    @app.post("/api/phone/{what}")
    async def phone(what: str, seconds: float = 15.0) -> dict[str, Any]:
        """Simulation: ring (or silence) the phone on the desk. Percy isn't told: it has to hear and find it."""
        if what not in ("ring", "silence"):
            return {"error": "ring or silence"}
        if percy.hal.__class__.__name__ != "SimHAL":
            return {"error": "on the real robot just call your phone: Percy listens for the ringtone"}
        if not percy.hal.connected:
            return {"error": "the robot (Unity) isn't connected"}
        msg = m.SimWorld(event="phone_ring" if what == "ring" else "phone_silence", seconds=max(1.0, min(seconds, 120.0)))
        return {"ok": await percy.hal.send("sim.world", msg), "event": msg.event}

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

    async def on_ui_input(u: m.UiInput) -> None:
        if u.panel == "sensors":  # Unity says whether its sensor view is showing
            percy.sensor_view = u.value == "on"

    percy.bus.on("ui.input", on_ui_input)

    @app.post("/api/sensor_view")
    async def sensor_view(on: bool) -> dict[str, Any]:
        """Show or hide the sensor view on the Unity screen (simulation only; display only)."""
        if percy.hal.__class__.__name__ != "SimHAL" or not percy.hal.connected:
            return {"error": "the robot (Unity) isn't connected"}
        return {"ok": await percy.hal.send("config.set", m.ConfigSet(key="ui.sensors", value=on)), "on": on}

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

    viewers = 0

    @app.get("/face/stream")
    async def face_stream() -> StreamingResponse:
        """The robot's face as it is now (PNG frames from Unity's OLED), multipart for an <img>."""
        hal = percy.hal

        async def gen():  # type: ignore[no-untyped-def]
            nonlocal viewers
            last, subscribed = -1, 0.0
            viewers += 1
            try:
                while True:
                    if time.monotonic() - subscribed > 5.0:  # also after the robot reconnects
                        subscribed = time.monotonic()
                        await hal.send("subscribe", m.Subscribe(stream="face", enabled=True, fps=10))
                    seq = getattr(hal, "face_seq", 0)
                    png = getattr(hal, "face_png", None)
                    if png and seq != last:
                        last = seq
                        yield b"--frame\r\nContent-Type: image/png\r\n\r\n" + png + b"\r\n"
                    await asyncio.sleep(0.1)
            finally:
                viewers -= 1
                if viewers == 0:  # other devices may still be watching
                    await hal.send("subscribe", m.Subscribe(stream="face", enabled=False))

        return StreamingResponse(gen(), media_type="multipart/x-mixed-replace; boundary=frame")
