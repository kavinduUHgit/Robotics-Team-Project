"""To-do list and notes (F9): CRUD by voice and from the dashboard."""

from __future__ import annotations

import time
from typing import Any

from pydantic import BaseModel, Field

from percy.skills.base import NoArgs, Skill, Tool


class TodoAdd(BaseModel):
    text: str = Field(..., description="the task")


class TodoDone(BaseModel):
    item: str = Field(..., description="task text or its number in the list")


class NoteAdd(BaseModel):
    text: str


class TodoSkill(Skill):
    name = "todo"

    def tools(self) -> list[Tool]:
        return [
            Tool("todo_add", "Add a task to the to-do list", TodoAdd, self.add, ["add milk to my list", "put buy stamps on my to do list"]),
            Tool("todo_list", "Read the to-do list", NoArgs, self.list, ["what's on my to do list", "my tasks"]),
            Tool("todo_done", "Tick off a task", TodoDone, self.done, ["I bought the milk", "mark task two done"]),
            Tool("note_add", "Save a quick note", NoteAdd, self.note, ["take a note", "note that the wifi password is"]),
        ]

    async def add(self, a: TodoAdd) -> str:
        self.store.x("INSERT INTO todos(text, done, created) VALUES (?,0,?)", (a.text.strip(), time.time()))
        return f"ok: added '{a.text}'"

    def panel(self) -> dict[str, Any]:
        rows = self.store.q("SELECT id, text FROM todos WHERE done=0 ORDER BY created LIMIT 20")
        return {"todos": [{"id": r["id"], "text": r["text"], "done": False} for r in rows]}

    def open_items(self) -> list[str]:
        return [r["text"] for r in self.store.q("SELECT text FROM todos WHERE done=0 ORDER BY created")]

    async def list(self, _: NoArgs) -> str:
        items = self.open_items()
        return "; ".join(f"{i + 1}. {t}" for i, t in enumerate(items)) or "the list is empty"

    async def done(self, a: TodoDone) -> str:
        rows = self.store.q("SELECT id, text FROM todos WHERE done=0 ORDER BY created")
        hit = None
        if a.item.strip().isdigit() and 0 < int(a.item) <= len(rows):
            hit = rows[int(a.item) - 1]
        else:
            hit = next((r for r in rows if a.item.lower() in r["text"].lower() or r["text"].lower() in a.item.lower()), None)
        if hit is None:
            return f"error: no task matching '{a.item}'"
        self.store.x("UPDATE todos SET done=1 WHERE id=?", (hit["id"],))
        return f"ok: ticked off '{hit['text']}'"

    async def note(self, a: NoteAdd) -> str:
        self.store.x("INSERT INTO notes(text, created) VALUES (?,?)", (a.text, time.time()))
        return "ok: noted"
