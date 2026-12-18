"""People the robot knows (names, face/voice templates). Face templates come from vision (P10)."""

from __future__ import annotations

import time

import numpy as np

from percy.memory.store import Store


class People:
    def __init__(self, store: Store) -> None:
        self.s = store
        self.present: str | None = None

    def enrol(self, name: str, face: np.ndarray | None = None) -> int:
        row = self.s.q("SELECT id FROM people WHERE name=?", (name,))
        blob = face.astype(np.float32).tobytes() if face is not None else None
        if row:
            if blob is not None:
                self.s.x("UPDATE people SET face_template=? WHERE id=?", (blob, row[0]["id"]))
            return int(row[0]["id"])
        return self.s.x(
            "INSERT INTO people(name, face_template, created, last_seen) VALUES (?,?,?,?)", (name, blob, time.time(), time.time())
        )

    def faces(self) -> list[tuple[str, np.ndarray]]:
        return [
            (r["name"], np.frombuffer(r["face_template"], np.float32))
            for r in self.s.q("SELECT name, face_template FROM people WHERE face_template IS NOT NULL")
        ]

    def seen(self, name: str) -> None:
        self.present = name
        self.s.x("UPDATE people SET last_seen=? WHERE name=?", (time.time(), name))

    def names(self) -> list[str]:
        return [r["name"] for r in self.s.q("SELECT name FROM people ORDER BY last_seen DESC")]
