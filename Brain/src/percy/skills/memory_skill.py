"""remember / recall / forget (spec 14)."""

from __future__ import annotations

from pydantic import BaseModel, Field

from percy.skills.base import Skill, Tool


class Remember(BaseModel):
    fact: str = Field(..., description="a short fact worth keeping, in third person, e.g. 'Sam likes green tea'")
    about: str = Field("user", description="who it is about")


class Recall(BaseModel):
    query: str


class Forget(BaseModel):
    what: str = Field(..., description="what to forget; 'everything about me' clears the user's facts")


class MemorySkill(Skill):
    name = "memory"

    def tools(self) -> list[Tool]:
        return [
            Tool(
                "remember",
                "Store a lasting fact about the user or the world",
                Remember,
                self.remember,
                ["remember that my favourite colour is green", "my name is Sam", "I'm allergic to nuts"],
            ),
            Tool("recall", "Look up what you remember", Recall, self.recall, ["what's my favourite colour", "do you remember my name"]),
            Tool("forget", "Delete remembered facts", Forget, self.forget, ["forget that", "forget my birthday"]),
        ]

    async def remember(self, a: Remember) -> str:
        if not self.p.cfg.privacy.memory:
            return "error: memory is switched off (privacy)"
        fid = self.store.add_fact(a.fact, a.about, importance=0.6, source="tool")
        return "ok: remembered" if fid else "ok: I already knew that"

    async def recall(self, a: Recall) -> str:
        hits = self.store.recall(a.query, k=3)
        return "; ".join(h["text"] for h in hits if h["score"] > 0.15) or "nothing remembered about that"

    async def forget(self, a: Forget) -> str:
        if "everything" in a.what.lower():
            n = self.store.forget("about:user")
            return f"ok: forgot everything about you ({n} facts)"
        n = self.store.forget(a.what)
        return f"ok: forgot {n} fact(s)" if n else "nothing matched"
