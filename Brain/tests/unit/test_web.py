import httpx

from percy.web.server import create_app
from tests.unit.test_dialogue import _percy


async def _client(tmp_path, token: str = "", host: str = "127.0.0.1"):  # type: ignore[no-untyped-def]
    p, d, _ = await _percy(tmp_path)
    p.cfg.web.token = token
    app = create_app(p)
    return p, httpx.AsyncClient(transport=httpx.ASGITransport(app=app, client=(host, 5555)), base_url="http://t")


async def test_skills_settings_and_memory(tmp_path) -> None:  # type: ignore[no-untyped-def]
    p, c = await _client(tmp_path)
    async with c:
        skills = (await c.get("/api/skills")).json()
        assert any(s["name"] == "set_timer" for s in skills)
        r = (await c.post("/api/settings", json={"key": "privacy.camera", "value": False})).json()
        assert r == {"key": "privacy.camera", "value": False} and p.cfg.privacy.camera is False
        bad = (await c.post("/api/settings", json={"key": "safety.cliff_veto", "value": False})).json()
        assert "error" in bad
        r = (await c.post("/api/tool", json={"name": "set_timer", "args": {"seconds": 180, "label": "tea"}})).json()
        assert r["result"].startswith("ok")
        p.store.add_fact("likes green tea", "user")
        mem = (await c.get("/api/memory")).json()
        fid = mem["facts"][0]["id"]
        assert (await c.post("/api/memory/forget", json={"kind": "fact", "id": fid})).json() == {"ok": True}
        assert (await c.get("/api/memory")).json()["facts"] == []
        assert (await c.get("/api/memory/export")).status_code == 200


async def test_lan_token(tmp_path) -> None:  # type: ignore[no-untyped-def]
    _, c = await _client(tmp_path, token="s3cret", host="192.168.1.50")
    async with c:
        assert (await c.get("/api/skills")).status_code == 401
        r = await c.get("/api/skills?token=s3cret")
        assert r.status_code == 200 and "percy_token" in r.headers.get("set-cookie", "")
        assert (await c.get("/api/skills", headers={"X-Percy-Token": "s3cret"})).status_code == 200
    _, local = await _client(tmp_path / "b", token="s3cret")
    async with local:
        assert (await local.get("/api/skills")).status_code == 200  # loopback is trusted


class _Voice:
    def __init__(self) -> None:
        self.got: list[int] = []
        self.ptt: list[bool] = []

    async def web_utterance(self, audio):  # type: ignore[no-untyped-def]
        self.got.append(len(audio))
        return {"text": "hello percy"}

    async def robot_ptt(self, down: bool) -> None:
        self.ptt.append(down)


async def test_control_panel_page_voice_phone_and_reminders(tmp_path) -> None:  # type: ignore[no-untyped-def]
    p, c = await _client(tmp_path)
    async with c:
        page = (await c.get("/")).text
        assert "Hold to talk" in page and "Ring my phone" in page
        assert "error" in (await c.post("/api/voice", content=b"\x00\x00" * 1600)).json()  # no voice module yet
        p.voice = _Voice()
        r = (await c.post("/api/voice", content=b"\x00\x00" * 8000)).json()
        assert r == {"text": "hello percy"} and p.voice.got == [8000]
        assert "error" in (await c.post("/api/voice", content=b"")).json()
        assert (await c.post("/api/voice/ptt?down=true")).json()["ok"] and p.voice.ptt == [True]
        # The fake HAL isn't the simulator: ringing a real phone is the user's job.
        assert "real robot" in (await c.post("/api/phone/ring")).json()["error"]
        assert "error" in (await c.post("/api/phone/explode")).json()
        await c.post("/api/tool", json={"name": "set_reminder", "args": {"text": "call mum", "on_return": True}})
        rid = p.store.q("SELECT id FROM reminders")[0]["id"]
        r = (await c.post("/api/tool", json={"name": "cancel_reminder", "args": {"id": rid}})).json()
        assert r["result"].startswith("ok") and p.store.q("SELECT state FROM reminders")[0]["state"] == "cancelled"
        for k, v in {"hello": None, "stats": {}, "telemetry": None, "connected": False}.items():
            setattr(p.hal, k, v)
        st = (await c.get("/api/state")).json()
        assert st["brain"]["llm"] and st["brain"]["sim"] is False


async def test_sensor_view_switch(tmp_path) -> None:  # type: ignore[no-untyped-def]
    from percy.protocol import models as m

    p, c = await _client(tmp_path)
    async with c:
        assert "error" in (await c.post("/api/sensor_view?on=true")).json()  # no Unity connected
    await p.bus.publish("ui.input", m.UiInput(kind="button", panel="sensors", value="on"))
    assert p.sensor_view is True
