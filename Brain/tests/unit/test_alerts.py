"""Alerts (ring until dismissed), the panel's schedule routes, and device pairing."""

import time
from typing import Any

import httpx
import pytest
from starlette.testclient import TestClient
from starlette.websockets import WebSocketDisconnect

from percy import alerts
from percy.protocol import models as m
from percy.web.server import create_app
from tests.unit.test_dialogue import _percy


def _modes(p: Any) -> list[tuple[Any, Any]]:
    return [(f.get("mode"), f.get("args")) for t, f in p.hal.sent if t == "face" and f["op"] == "mode"]


async def _client(tmp_path, host: str = "127.0.0.1", token: str = ""):  # type: ignore[no-untyped-def]
    p, d, replies = await _percy(tmp_path)
    p.cfg.web.token = token
    c = httpx.AsyncClient(transport=httpx.ASGITransport(app=create_app(p), client=(host, 5555)), base_url="http://t")
    return p, d, replies, c


async def test_alerts_queue_dismiss_and_stale_id(tmp_path) -> None:  # type: ignore[no-untyped-def]
    p, _, _ = await _percy(tmp_path)
    a = await p.alerts.add("timer", "Time's up", "tea | green")
    b = await p.alerts.add("reminder", "call mum")
    assert _modes(p) == [("alert", "timer|Time's up|tea / green")]
    assert p.alerts.view()["waiting"] == 1
    assert await p.alerts.dismiss(a.id)
    assert _modes(p)[-1] == ("alert", "reminder|call mum|")
    assert not await p.alerts.dismiss(a.id) and p.alerts.current is b  # a stale tap doesn't clear the next alert
    await p.bus.publish("robot.event", m.Event(kind="touch.pat"))
    assert p.alerts.current is None and _modes(p)[-1][0] == "eyes"


async def test_alert_refreshes_rings_and_times_out(tmp_path, monkeypatch) -> None:  # type: ignore[no-untyped-def]
    p, _, _ = await _percy(tmp_path)
    a = await p.alerts.add("alarm", "07:30")
    now = time.monotonic()
    p.hal.sent.clear()
    monkeypatch.setattr(alerts.time, "monotonic", lambda: now + 5)
    await p.alerts.tick()
    assert _modes(p) == [("alert", "alarm|07:30|")] and ("sound", "Alert") in p.hal.sent
    monkeypatch.setattr(alerts.time, "monotonic", lambda: a.shown + alerts.SHOW_S["alarm"] + 1)
    await p.alerts.tick()
    assert p.alerts.current is None and p.events[-1]["kind"] == "alert.missed"


async def test_voice_dismiss_and_snooze(tmp_path) -> None:  # type: ignore[no-untyped-def]
    p, d, replies = await _percy(tmp_path)
    alarms = next(s for s in p.skills.skills if s.name == "alarms")
    await p.skills.call("set_alarm", {"time": "07:30"})
    p.store.x("UPDATE alarms SET next=?", (time.time() - 1,))
    await alarms.tick(0)
    assert p.alerts.current.kind == "alarm"
    assert p.store.q("SELECT enabled FROM alarms")[0]["enabled"] == 0
    await d.on_transcript({"text": "snooze", "source": "typed"})
    r = p.store.q("SELECT enabled, next FROM alarms")[0]
    assert r["enabled"] == 1 and 530 < r["next"] - time.time() < 545 and p.alerts.current is None
    assert "9 minutes" in replies[-1]["text"]
    await p.alerts.add("timer", "Time's up")
    await d.on_transcript({"text": "turn it off", "source": "typed"})
    assert p.alerts.current is None and replies[-1]["text"] == "Okay."


async def test_schedule_items_by_id(tmp_path) -> None:  # type: ignore[no-untyped-def]
    p, _, _, c = await _client(tmp_path)
    async with c:
        ids = [(await c.post("/api/items/alarm", json={"time": "07:00"})).json()["id"] for _ in range(2)]
        assert (await c.delete(f"/api/items/alarm/{ids[0]}")).json() == {"ok": True}
        assert [r["id"] for r in p.store.q("SELECT id FROM alarms WHERE enabled=1")] == [ids[1]]  # same name, only one gone
        assert (await c.delete(f"/api/items/alarm/{ids[0]}")).status_code == 404
        assert (await c.post(f"/api/items/alarm/{ids[0]}/restore")).json() == {"ok": True}
        assert (await c.put(f"/api/items/alarm/{ids[0]}", json={"time": "08:15", "label": "gym", "repeat": "daily"})).status_code == 200
        r = p.store.q("SELECT * FROM alarms WHERE id=?", (ids[0],))[0]
        assert (r["hhmm"], r["label"], r["repeat"]) == ("08:15", "gym", "daily") and r["next"] > time.time()
        assert (await c.post("/api/items/alarm", json={"time": "25:00"})).status_code == 422
        for _ in range(2):  # two unnamed timers can run side by side
            assert (await c.post("/api/items/timer", json={"seconds": 60})).status_code == 200
        assert len(p.store.q("SELECT id FROM timers WHERE state='running'")) == 2
        past = await c.post("/api/items/reminder", json={"text": "x", "due": time.time() - 3600})
        assert past.status_code == 422 and "already passed" in past.json()["detail"]
        assert (await c.post("/api/items/reminder", json={"text": "water the plant"})).status_code == 200
        assert p.store.q("SELECT trigger FROM reminders")[0]["trigger"] == "on_return"
        tid = (await c.post("/api/items/task", json={"text": "buy stamps"})).json()["id"]
        assert (await c.post(f"/api/items/task/{tid}/done")).status_code == 200
        assert (await c.post(f"/api/items/task/{tid}/restore")).status_code == 200
        assert p.store.q("SELECT done FROM todos")[0]["done"] == 0
        assert (await c.post("/api/items/people", json={"text": "x"})).status_code == 404
        a = await p.alerts.add("message", "Sam")
        assert (await c.post("/api/alert/snooze", json={"id": a.id})).json()["ok"] is False
        assert (await c.post("/api/alert/dismiss", json={"id": a.id})).json() == {"ok": True}


async def test_pairing_link_sets_cookie_and_reset_unpairs(tmp_path) -> None:  # type: ignore[no-untyped-def]
    p, _, _ = await _percy(tmp_path)
    p.cfg.web.host = "0.0.0.0"
    app = create_app(p)
    here = httpx.AsyncClient(transport=httpx.ASGITransport(app=app, client=("127.0.0.1", 1)), base_url="http://t")
    phone = httpx.AsyncClient(transport=httpx.ASGITransport(app=app, client=("192.168.1.50", 1)), base_url="http://t")
    token = (tmp_path / "web_token").read_text()
    assert (tmp_path / "web_token").stat().st_mode & 0o077 == 0
    async with here, phone:
        r = await phone.get("/", headers={"accept": "text/html"})
        assert r.status_code == 401 and "isn't paired" in r.text
        r = await phone.get(f"/?token={token}")
        assert r.status_code == 303 and r.headers["location"] == "/"
        assert (await phone.get("/api/skills")).status_code == 200  # the cookie
        assert (await phone.get("/api/pair")).status_code == 403
        assert (await here.post("/api/pair/reset")).status_code == 200
        assert (await phone.get("/api/skills")).status_code == 401
        assert (await here.post("/api/alert/dismiss", json={"id": 1}, headers={"origin": "http://evil.test"})).status_code == 403


async def test_websockets_need_pairing(tmp_path) -> None:  # type: ignore[no-untyped-def]
    p, _, _ = await _percy(tmp_path)
    p.cfg.web.token = "s3cret"
    for k, v in {"hello": None, "stats": {}}.items():
        setattr(p.hal, k, v)
    driven: list[float] = []

    async def drive(linear: float, angular: float) -> None:
        driven.append(linear)

    p.hal.drive = drive
    app = create_app(p)
    phone = TestClient(app, client=("192.168.1.50", 1))
    for path in ("/ws", "/ws/drive"):
        with pytest.raises(WebSocketDisconnect), phone.websocket_connect(path):
            pass
        with pytest.raises(WebSocketDisconnect), TestClient(app).websocket_connect(path, headers={"origin": "http://evil.test"}):
            pass
    assert driven == []
    with phone.websocket_connect("/ws/drive", headers={"x-percy-token": "s3cret"}) as ws:
        ws.send_json({"linear": 0.05, "angular": 0})
    assert driven[0] == 0.05
