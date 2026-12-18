"""Face enrolment tool ("remember my face", F13)."""

from __future__ import annotations

from pydantic import BaseModel, Field

from percy.skills.base import Skill, Tool


class Enrol(BaseModel):
    name: str = Field(..., description="the person's name")


class FacesSkill(Skill):
    name = "faces"

    def tools(self) -> list[Tool]:
        return [
            Tool(
                "enrol_face",
                "Learn a person's face so you can greet them by name",
                Enrol,
                self.enrol,
                ["remember my face, I'm Sam", "learn who I am", "this is my friend Alex, remember her"],
            )
        ]

    async def enrol(self, a: Enrol) -> str:
        vis = getattr(self.p, "vision", None)
        if vis is None:
            return "error: vision is not running"
        return str(await vis.begin_enrolment(a.name.strip().title()))
