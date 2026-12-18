"""Word games (F34): trivia and riddles from a small built-in bank, and 20 questions driven by the LLM.

Answers are matched loosely; the robot nods or shakes with each verdict.
"""

from __future__ import annotations

import random
import re

from percy.skills.games.base import Game

TRIVIA = [
    ("What planet is known as the red planet?", ["mars"]),
    ("How many legs does a spider have?", ["eight", "8"]),
    ("What is the largest ocean on Earth?", ["pacific"]),
    ("What gas do plants breathe in?", ["carbon dioxide", "co2"]),
    ("How many sides does a hexagon have?", ["six", "6"]),
    ("What is the capital of Japan?", ["tokyo"]),
    ("Which animal is the tallest in the world?", ["giraffe"]),
    ("What do bees make?", ["honey"]),
    ("How many minutes are in an hour?", ["sixty", "60"]),
    ("What is frozen water called?", ["ice"]),
]
RIDDLES = [
    ("What has keys but can't open locks?", ["piano", "keyboard"]),
    ("What gets wetter the more it dries?", ["towel"]),
    ("What has hands but can't clap?", ["clock"]),
    ("What has a neck but no head?", ["bottle"]),
    ("What can you catch but not throw?", ["cold"]),
    ("What goes up but never comes down?", ["age"]),
]


class Quiz(Game):
    name, title = "trivia", "trivia"

    def __init__(self, percy, bank: list[tuple[str, list[str]]] | None = None, name: str = "trivia", n: int = 5):  # type: ignore[no-untyped-def]
        super().__init__(percy)
        self.name = self.title = name
        self.items = random.sample(bank or TRIVIA, min(n, len(bank or TRIVIA)))
        self.i, self.points = 0, 0

    async def start(self) -> None:
        await self.say(f"{self.name.capitalize()} time! {self.items[0][0]}", "curious")

    async def on_text(self, text: str) -> bool:
        if self.done:
            return False
        q, answers = self.items[self.i]
        t = text.lower()
        if re.search(r"\b(give up|don't know|pass|skip)\b", t):
            await self.say(f"It was {answers[0]}.", "neutral")
        elif any(a in t for a in answers):
            self.points += 1
            await self.p.hal.request_action("play_clip", {"name": "nod_yes"}, priority=60, source="skill")
            await self.say("Correct!", "happy")
        else:
            await self.p.hal.request_action("play_clip", {"name": "shake_no"}, priority=60, source="skill")
            await self.say(f"Not quite, it was {answers[0]}.", "sad")
        self.i += 1
        if self.i >= len(self.items):
            self.done = True
            self.save_score(self.points)
            await self.say(f"You scored {self.points} out of {len(self.items)}!", "proud")
        else:
            await self.say(self.items[self.i][0], "curious")
        return True


class TwentyQuestions(Game):
    """The robot thinks of a thing; the user asks yes/no questions; the LLM answers truthfully about the secret."""

    name, title = "twenty_questions", "20 questions"
    THINGS = ["a banana", "a cat", "the moon", "a pencil", "a bicycle", "an elephant", "a teapot", "a rainbow", "a guitar", "a snowman"]

    def __init__(self, percy):  # type: ignore[no-untyped-def]
        super().__init__(percy)
        self.secret = random.choice(self.THINGS)
        self.asked = 0

    async def start(self) -> None:
        await self.say("I'm thinking of something. Ask me yes or no questions, you've got twenty!", "excited")

    async def on_text(self, text: str) -> bool:
        if self.done:
            return False
        t = text.lower()
        word = self.secret.split(" ", 1)[1]
        if word in t:
            self.done = True
            self.save_score(20 - self.asked)
            await self.p.hal.face("clip", name="celebrate")
            await self.say(f"Yes! It was {self.secret}, in {self.asked + 1} questions!", "excited")
            return True
        self.asked += 1
        llm = getattr(self.p.brain, "llm", None) if self.p.brain else None
        verdict = "maybe"
        if llm is not None and llm.model:
            ans = await llm.complete(
                [
                    {
                        "role": "user",
                        "content": f"The secret thing is {self.secret}. Answer the question about it with only yes, no or maybe.\nQuestion: {text}",  # noqa: E501
                    }
                ]
            )
            verdict = "yes" if "yes" in ans.lower() else "no" if "no" in ans.lower() else "maybe"
        clip = {"yes": "nod_yes", "no": "shake_no"}.get(verdict, "maybe")
        await self.p.hal.request_action("play_clip", {"name": clip}, priority=60, source="skill")
        left = 20 - self.asked
        if left <= 0:
            self.done = True
            await self.say(f"{verdict.capitalize()}. That's twenty! It was {self.secret}.", "proud")
        else:
            await self.say(f"{verdict.capitalize()}." + (f" {left} left." if left <= 5 else ""), "neutral")
        return True
