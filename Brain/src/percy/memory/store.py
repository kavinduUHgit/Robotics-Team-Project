"""SQLite memory store (Brain/data/memory.db, git-ignored).

Tables: people, facts (embedding, importance, created, last_used), events, reminders, timers, alarms, todos, notes,
photos, conversations, summaries. Retrieval score = cosine × recency × importance → top 5. Retention: raw
conversations and events older than 30 days are deleted; summaries are kept.
"""

from __future__ import annotations

import json
import math
import sqlite3
import time
from pathlib import Path
from typing import Any

import numpy as np

from percy.memory.vectors import Embedder

SCHEMA = """
CREATE TABLE IF NOT EXISTS people (id INTEGER PRIMARY KEY, name TEXT UNIQUE, face_template BLOB, voice_template BLOB,
    created REAL, last_seen REAL, notes TEXT DEFAULT '');
CREATE TABLE IF NOT EXISTS facts (id INTEGER PRIMARY KEY, text TEXT, about TEXT, embedding BLOB, importance REAL,
    created REAL, last_used REAL, source TEXT DEFAULT 'conversation');
CREATE TABLE IF NOT EXISTS events (id INTEGER PRIMARY KEY, kind TEXT, detail TEXT, t REAL);
CREATE TABLE IF NOT EXISTS timers (id INTEGER PRIMARY KEY, label TEXT, ends REAL, seconds REAL, state TEXT);
CREATE TABLE IF NOT EXISTS alarms (id INTEGER PRIMARY KEY, label TEXT, hhmm TEXT, repeat TEXT, next REAL, enabled INTEGER);
CREATE TABLE IF NOT EXISTS reminders (id INTEGER PRIMARY KEY, text TEXT, due REAL, trigger TEXT, state TEXT, created REAL);
CREATE TABLE IF NOT EXISTS todos (id INTEGER PRIMARY KEY, text TEXT, done INTEGER, created REAL);
CREATE TABLE IF NOT EXISTS notes (id INTEGER PRIMARY KEY, text TEXT, created REAL);
CREATE TABLE IF NOT EXISTS photos (id TEXT PRIMARY KEY, path TEXT, w INTEGER, h INTEGER, created REAL, people TEXT);
CREATE TABLE IF NOT EXISTS conversations (id INTEGER PRIMARY KEY, session TEXT, role TEXT, text TEXT, t REAL);
CREATE TABLE IF NOT EXISTS scores (id INTEGER PRIMARY KEY, game TEXT, score REAL, who TEXT, t REAL);
CREATE TABLE IF NOT EXISTS summaries (id INTEGER PRIMARY KEY, day TEXT, text TEXT, created REAL);
"""
RETENTION_S = 30 * 86400


class Store:
    def __init__(self, path: Path | str, embedder: Embedder | None = None) -> None:
        if str(path) != ":memory:":
            Path(path).parent.mkdir(parents=True, exist_ok=True)
        self.db = sqlite3.connect(str(path), check_same_thread=False)
        self.db.row_factory = sqlite3.Row
        self.db.executescript(SCHEMA)
        self.emb = embedder or Embedder(allow_download=False)

    # ------------------------------------------------------------------ generic
    def q(self, sql: str, args: tuple[Any, ...] = ()) -> list[sqlite3.Row]:
        return list(self.db.execute(sql, args))

    def x(self, sql: str, args: tuple[Any, ...] = ()) -> int:
        cur = self.db.execute(sql, args)
        self.db.commit()
        return int(cur.lastrowid or 0)

    # ------------------------------------------------------------------ facts
    def add_fact(
        self, text: str, about: str = "user", importance: float = 0.5, source: str = "conversation", dedupe: float = 0.9
    ) -> int | None:
        """Store a fact unless a near duplicate (cosine ≥ dedupe) exists; returns its id or None."""
        v = self.emb.one(text)
        for r in self.q("SELECT id, embedding FROM facts"):
            e = np.frombuffer(r["embedding"], np.float32)
            if len(e) == len(v) and float(e @ v) >= dedupe:
                self.x("UPDATE facts SET last_used=?, importance=MIN(1, importance+0.1) WHERE id=?", (time.time(), r["id"]))
                return None
        now = time.time()
        return self.x(
            "INSERT INTO facts(text, about, embedding, importance, created, last_used, source) VALUES (?,?,?,?,?,?,?)",
            (text, about, v.astype(np.float32).tobytes(), importance, now, now, source),
        )

    def recall(self, query: str, k: int = 5, half_life_days: float = 14.0) -> list[dict[str, Any]]:
        """Top-k facts by cosine × recency × importance."""
        rows = self.q("SELECT id, text, about, embedding, importance, last_used FROM facts")
        if not rows:
            return []
        v = self.emb.one(query)
        now = time.time()
        scored = []
        for r in rows:
            e = np.frombuffer(r["embedding"], np.float32)
            if len(e) != len(v):
                continue
            cos = max(0.0, float(e @ v))
            rec = math.exp(-(now - r["last_used"]) / (half_life_days * 86400) * math.log(2))
            scored.append((cos * (0.5 + 0.5 * rec) * (0.5 + r["importance"]), r))
        scored.sort(key=lambda s: s[0], reverse=True)
        out = []
        for score, r in scored[:k]:
            self.db.execute("UPDATE facts SET last_used=? WHERE id=?", (now, r["id"]))
            out.append({"id": r["id"], "text": r["text"], "about": r["about"], "score": round(score, 3)})
        self.db.commit()
        return out

    def forget(self, what: str, threshold: float = 0.6) -> int:
        """Delete facts similar to `what` (or all facts about a person when `what` is 'about:<name>')."""
        if what.startswith("about:"):
            return self.db.execute("DELETE FROM facts WHERE about=?", (what[6:],)).rowcount + self._commit()
        v = self.emb.one(what)
        ids = [
            r["id"]
            for r in self.q("SELECT id, embedding FROM facts")
            if len(np.frombuffer(r["embedding"], np.float32)) == len(v)
            and float(np.frombuffer(r["embedding"], np.float32) @ v) >= threshold
        ]
        for i in ids:
            self.db.execute("DELETE FROM facts WHERE id=?", (i,))
        self.db.commit()
        return len(ids)

    def _commit(self) -> int:
        self.db.commit()
        return 0

    # ------------------------------------------------------------------ conversation + retention
    def log_turn(self, session: str, role: str, text: str) -> None:
        self.x("INSERT INTO conversations(session, role, text, t) VALUES (?,?,?,?)", (session, role, text, time.time()))

    def log_event(self, kind: str, detail: str = "") -> None:
        self.x("INSERT INTO events(kind, detail, t) VALUES (?,?,?)", (kind, detail, time.time()))

    def apply_retention(self, now: float | None = None) -> int:
        cutoff = (now or time.time()) - RETENTION_S
        n = self.db.execute("DELETE FROM conversations WHERE t < ?", (cutoff,)).rowcount
        n += self.db.execute("DELETE FROM events WHERE t < ?", (cutoff,)).rowcount
        self.db.commit()
        return n

    # ------------------------------------------------------------------ privacy
    def what_do_you_know(self, about: str = "user") -> list[str]:
        return [r["text"] for r in self.q("SELECT text FROM facts WHERE about=? ORDER BY importance DESC LIMIT 20", (about,))]

    def forget_person(self, name: str, face_only: bool = False) -> None:
        if face_only:
            self.x("UPDATE people SET face_template=NULL WHERE name=?", (name,))
            return
        self.db.execute("DELETE FROM facts WHERE about=?", (name,))
        self.db.execute("DELETE FROM people WHERE name=?", (name,))
        self.db.commit()

    def forget_everything(self) -> None:
        for t in ("facts", "people", "events", "conversations", "summaries", "photos"):
            self.db.execute(f"DELETE FROM {t}")  # noqa: S608 - fixed table names
        self.db.commit()

    def export_json(self) -> dict[str, Any]:
        out: dict[str, Any] = {}
        for t in ("people", "facts", "events", "timers", "alarms", "reminders", "todos", "notes", "photos", "summaries"):
            rows = self.q(f"SELECT * FROM {t}")  # noqa: S608 - fixed table names
            out[t] = [{k: (None if isinstance(r[k], bytes) else r[k]) for k in r.keys()} for r in rows]  # noqa: SIM118 - sqlite3.Row has no __iter__ over keys
        return out

    def export_to(self, path: Path) -> Path:
        path.write_text(json.dumps(self.export_json(), indent=1))
        return path
