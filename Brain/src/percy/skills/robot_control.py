"""Robot control tools: move, look_at, gesture, express. Motion only through the robot's action server."""

from __future__ import annotations

from typing import Any, Literal

from pydantic import BaseModel, Field

from percy.dialogue.places import KNOWN, find_place
from percy.skills.base import Skill, Tool

MOVES = ("move_distance", "turn_angle", "spin", "dock", "undock", "come_here", "explore", "stop")
GESTURES = {
    "nod": "nod_yes",
    "shake": "shake_no",
    "bow": "bow",
    "stretch": "stretch",
    "shy": "shy_turn",
    "dance": "dance_short",
    "wiggle": "wiggle",
    "look_around": "look_around",
    "celebrate": "celebrate",
}
EMOTIONS = (
    "happy",
    "curious",
    "listening",
    "thinking",
    "surprised",
    "scared",
    "sleepy",
    "sad",
    "annoyed",
    "love",
    "excited",
    "confused",
    "proud",
    "focused",
    "neutral",
    "bored",
    "shy",
    "determined",
)


class Move(BaseModel):
    action: Literal["move_distance", "turn_angle", "spin", "dock", "undock", "come_here", "explore", "stop"]
    metres: float | None = Field(None, ge=-0.5, le=0.5, description="for move_distance; negative = backwards")
    degrees: float | None = Field(None, ge=-360, le=360, description="for turn_angle/spin; negative = left")


class GoTo(BaseModel):
    place: str = Field(..., description="an object or spot on the desk, e.g. 'mug', 'plant', 'middle'")


class LookAt(BaseModel):
    target: Literal["user", "left", "right", "up", "down", "desk", "ahead"] = "user"


class Gesture(BaseModel):
    name: Literal["nod", "shake", "bow", "stretch", "shy", "dance", "wiggle", "look_around", "celebrate"]


class Express(BaseModel):
    emotion: Literal[
        "happy",
        "curious",
        "listening",
        "thinking",
        "surprised",
        "scared",
        "sleepy",
        "sad",
        "annoyed",
        "love",
        "excited",
        "confused",
        "proud",
        "focused",
        "neutral",
        "bored",
        "shy",
        "determined",
    ]
    intensity: float = Field(0.8, ge=0.0, le=1.0)


LOOKS = {"left": (-45.0, 0.0), "right": (45.0, 0.0), "up": (0.0, 25.0), "down": (0.0, -20.0), "desk": (0.0, -30.0), "ahead": (0.0, 0.0)}


class RobotControlSkill(Skill):
    name = "robot_control"

    def tools(self) -> list[Tool]:
        return [
            Tool(
                "move",
                "Drive the robot: move_distance (metres), turn_angle (degrees), spin, dock, undock, come_here, explore, stop",
                Move,
                self.move,
                ["drive forward a bit", "turn around", "go back to your charger", "come over here"],
            ),
            Tool("go_to", "Drive to an object or spot on the desk", GoTo, self.go_to, ["go near the mug", "drive over to the plant"]),
            Tool("look_at", "Point the head and eyes at something", LookAt, self.look_at, ["look at me", "look left", "look at the desk"]),
            Tool(
                "gesture",
                "Do a body-language gesture (nod, shake, bow, dance...)",
                Gesture,
                self.gesture,
                ["nod", "show me a dance", "take a bow"],
            ),
            Tool("express", "Show an emotion on the face", Express, self.express, ["look happy", "be surprised"]),
        ]

    async def move(self, a: Move) -> str:
        args: dict[str, Any] = {}
        if a.action == "move_distance":
            args["metres"] = a.metres if a.metres is not None else 0.1
        elif a.action in ("turn_angle", "spin"):
            args["degrees"] = a.degrees if a.degrees is not None else (90.0 if a.action == "turn_angle" else 360.0)
        h = await self.p.hal.request_action(a.action, args, priority=65, source="llm")
        if h.status == "rejected":
            return f"error: the robot refused ({h.detail})"
        return f"started {a.action} (it may still be stopped by safety; don't claim it finished)"

    async def go_to(self, a: GoTo) -> str:
        place = find_place(a.place)
        if place is None:
            return f"error: I don't know '{a.place}'; I can go to: {KNOWN}"
        h = await self.p.hal.request_action(place.action, dict(place.args), priority=65, timeout_s=120.0, source="llm")
        if h.status == "rejected":
            return f"error: the robot refused ({h.detail})"
        return f"started driving to {place.spoken} (it may have to look for it first; don't claim it arrived)"

    async def look_at(self, a: LookAt) -> str:
        if a.target == "user":
            await self.p.hal.request_action("track_face", {"seconds": 6}, priority=60, source="llm")
        else:
            pan, tilt = LOOKS[a.target]
            await self.p.hal.request_action("look_at", {"pan_deg": pan, "tilt_deg": tilt, "seconds": 3}, priority=60, source="llm")
        return f"looking {a.target}"

    async def gesture(self, a: Gesture) -> str:
        await self.p.hal.request_action("play_clip", {"name": GESTURES[a.name]}, priority=60, source="llm")
        return f"doing {a.name}"

    async def express(self, a: Express) -> str:
        await self.p.hal.face("emotion", name=a.emotion, intensity=a.intensity, duration_s=3.0)
        return f"showing {a.emotion}"
