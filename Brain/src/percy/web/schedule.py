"""Schedule routes: create, edit, delete and restore timers, alarms, reminders and tasks by id; dismiss or snooze alerts.

The voice tools address items by name ("cancel the tea timer"). The panel uses ids, so it changes exactly the item shown.
"""

from __future__ import annotations

import datetime as dt
import time
from typing import TYPE_CHECKING, Any, Literal

from fastapi import FastAPI, HTTPException
from pydantic import BaseModel, Field, ValidationError, field_validator

from percy.skills.alarms import next_fire

if TYPE_CHECKING:
    from percy.app import Percy
    from percy.memory.store import Store

DAY_S = 86400.0


class TimerBody(BaseModel):
    label: str = Field("timer", max_length=60)
    seconds: float = Field(gt=0, le=DAY_S)


class AlarmBody(BaseModel):
    time: str = Field(pattern=r"^([01]\d|2[0-3]):[0-5]\d$")
    label: str = Field("alarm", max_length=60)
    repeat: Literal["none", "daily", "weekdays", "weekends"] = "none"


class ReminderBody(BaseModel):
    text: str = Field(min_length=1, max_length=200)
    due: float | None = None  # epoch seconds; None = when the user is back at the desk

    @field_validator("due")
    @classmethod
    def future(cls, v: float | None) -> float | None:
        if v is not None and v < time.time() - 60:
            raise ValueError("that time has already passed")
        return v


class TaskBody(BaseModel):
    text: str = Field(min_length=1, max_length=200)


class AlertBody(BaseModel):
    id: int
    minutes: float | None = Field(None, gt=0, le=720)


BODIES: dict[str, type[BaseModel]] = {"timer": TimerBody, "alarm": AlarmBody, "reminder": ReminderBody, "task": TaskBody}
TABLE = {"timer": "timers", "alarm": "alarms", "reminder": "reminders", "task": "todos"}
ACTIVE = {"timer": "state='running'", "alarm": "enabled=1", "reminder": "state='pending'", "task": "done=0"}
DELETED = {"timer": "state='cancelled'", "alarm": "enabled=0", "reminder": "state='cancelled'", "task": "done=2"}


def _columns(kind: str, b: Any) -> dict[str, Any]:
    if kind == "timer":
        return {"label": b.label.strip().lower() or "timer", "seconds": b.seconds, "ends": time.time() + b.seconds}
    if kind == "alarm":
        nxt = next_fire(b.time, b.repeat, dt.datetime.now()).timestamp()
        return {"label": b.label.strip() or "alarm", "hhmm": b.time, "repeat": b.repeat, "next": nxt}
    if kind == "reminder":
        return {"text": b.text.strip(), "due": b.due, "trigger": "on_return" if b.due is None else "time"}
    return {"text": b.text.strip()}


NEW: dict[str, dict[str, Any]] = {
    "timer": {"state": "running"},
    "alarm": {"enabled": 1},
    "reminder": {"state": "pending"},
    "task": {"done": 0},
}


def register(app: FastAPI, percy: Percy) -> None:
    def store() -> Store:
        if percy.store is None:
            raise HTTPException(503, "the schedule isn't running")
        return percy.store  # type: ignore[no-any-return]

    def parse(kind: str, raw: dict[str, Any]) -> dict[str, Any]:
        if kind not in BODIES:
            raise HTTPException(404, "unknown kind")
        try:
            return _columns(kind, BODIES[kind].model_validate(raw))
        except ValidationError as e:
            err = e.errors()[0]
            field = ".".join(str(x) for x in err["loc"])
            raise HTTPException(422, f"{field}: {err['msg'].removeprefix('Value error, ')}") from e

    def changed(n: int = 1) -> dict[str, bool]:
        if n == 0:
            raise HTTPException(404, "that item is gone")
        if percy.skills is not None:
            percy.skills.refresh_panel()
        return {"ok": True}

    def update(sql: str, args: tuple[Any, ...]) -> int:
        db = store().db
        n = db.execute(sql, args).rowcount
        db.commit()
        return n

    # Table and column names below come from the constants above, never from the request.
    @app.post("/api/items/{kind}")
    async def create(kind: str, raw: dict[str, Any]) -> dict[str, Any]:
        cols = {**parse(kind, raw), **NEW[kind]}
        if kind in ("reminder", "task"):
            cols["created"] = time.time()
        marks = ",".join("?" * len(cols))
        new_id = store().x(f"INSERT INTO {TABLE[kind]}({','.join(cols)}) VALUES ({marks})", tuple(cols.values()))  # noqa: S608
        return {**changed(), "id": new_id}

    @app.put("/api/items/{kind}/{item_id}")
    async def edit(kind: str, item_id: int, raw: dict[str, Any]) -> dict[str, Any]:
        cols = parse(kind, raw)
        sets = ",".join(f"{c}=?" for c in cols)
        return changed(update(f"UPDATE {TABLE[kind]} SET {sets} WHERE id=? AND {ACTIVE[kind]}", (*cols.values(), item_id)))  # noqa: S608

    @app.delete("/api/items/{kind}/{item_id}")
    async def delete(kind: str, item_id: int) -> dict[str, Any]:
        if kind not in TABLE:
            raise HTTPException(404, "unknown kind")
        return changed(update(f"UPDATE {TABLE[kind]} SET {DELETED[kind]} WHERE id=? AND {ACTIVE[kind]}", (item_id,)))  # noqa: S608

    @app.post("/api/items/task/{item_id}/done")
    async def done(item_id: int) -> dict[str, Any]:
        return changed(update("UPDATE todos SET done=1 WHERE id=? AND done=0", (item_id,)))

    @app.post("/api/items/{kind}/{item_id}/restore")
    async def restore(kind: str, item_id: int) -> dict[str, Any]:
        """Undo a delete (or a ticked task). An alarm whose time passed meanwhile moves to its next occurrence."""
        if kind not in TABLE:
            raise HTTPException(404, "unknown kind")
        if kind == "alarm":
            rows = store().q("SELECT hhmm, repeat, next FROM alarms WHERE id=?", (item_id,))
            if rows and rows[0]["next"] <= time.time():
                nxt = next_fire(rows[0]["hhmm"], rows[0]["repeat"], dt.datetime.now()).timestamp()
                update("UPDATE alarms SET next=? WHERE id=?", (nxt, item_id))
        was = "done IN (1, 2)" if kind == "task" else DELETED[kind]
        return changed(update(f"UPDATE {TABLE[kind]} SET {ACTIVE[kind]} WHERE id=? AND {was}", (item_id,)))  # noqa: S608

    @app.post("/api/alert/dismiss")
    async def dismiss(b: AlertBody) -> dict[str, Any]:
        return {"ok": await percy.alerts.dismiss(b.id)}

    @app.post("/api/alert/snooze")
    async def snooze(b: AlertBody) -> dict[str, Any]:
        delay = await percy.alerts.snooze(b.id, b.minutes * 60 if b.minutes else None)
        changed()
        return {"ok": delay is not None, "minutes": round((delay or 0) / 60)}
