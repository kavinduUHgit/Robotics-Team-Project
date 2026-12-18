"""play_game / stop_game: runs one game at a time and routes words, gestures and robot events to it."""

from __future__ import annotations

import asyncio
from typing import Any, Literal

from pydantic import BaseModel

from percy.protocol import models as m
from percy.skills.base import NoArgs, Skill, Tool
from percy.skills.games.base import Game
from percy.skills.games.hide_seek import HideSeek
from percy.skills.games.reaction import Reaction
from percy.skills.games.rps import Rps
from percy.skills.games.simon import Simon
from percy.skills.games.staring import Staring
from percy.skills.games.words import RIDDLES, TRIVIA, Quiz, TwentyQuestions

GameName = Literal["rps", "simon", "staring", "reaction", "trivia", "riddles", "twenty_questions", "hide_seek"]


class PlayGame(BaseModel):
    name: GameName


class GamesSkill(Skill):
    name = "games"

    def __init__(self) -> None:
        super().__init__()
        self.game: Game | None = None

    def tools(self) -> list[Tool]:
        return [
            Tool(
                "play_game",
                "Play a game: rps, simon, staring, reaction, trivia, riddles, twenty_questions, hide_seek",
                PlayGame,
                self.play,
                ["let's play rock paper scissors", "play simon says", "staring contest", "ask me a riddle", "play hide and seek", "trivia"],
            ),
            Tool("stop_game", "Stop the current game", NoArgs, self.stop, ["stop the game", "I don't want to play"]),
        ]

    async def start(self, percy: Any) -> None:
        await super().start(percy)
        percy.bus.on("vision.gesture", lambda g: self.game.on_gesture(g["name"]) if self.game and not self.game.done else None)
        percy.bus.on("robot.event", self._on_event)

    async def _on_event(self, e: m.Event) -> None:
        if self.game and not self.game.done:
            await self.game.on_event(e.kind, e.data)

    def _make(self, name: str) -> Game:
        p = self.p
        return {
            "rps": lambda: Rps(p),
            "simon": lambda: Simon(p),
            "staring": lambda: Staring(p),
            "reaction": lambda: Reaction(p),
            "trivia": lambda: Quiz(p, TRIVIA, "trivia"),
            "riddles": lambda: Quiz(p, RIDDLES, "riddles", 3),
            "twenty_questions": lambda: TwentyQuestions(p),
            "hide_seek": lambda: HideSeek(p),
        }[name]()

    async def play(self, a: PlayGame) -> str:
        if self.game and not self.game.done:
            self.game.done = True
        self.game = self._make(a.name)
        if self.p.brain is not None:
            self.p.brain.d.interceptor = self._intercept
        asyncio.create_task(self.game.start())
        return f"ok: starting {self.game.title} (the game does the talking now; reply with one short line at most)"

    async def _intercept(self, text: str) -> bool:
        if self.game is None or self.game.done:
            return False
        return await self.game.on_text(text)

    async def stop(self, _: NoArgs) -> str:
        if self.game is None or self.game.done:
            return "no game running"
        self.game.done = True
        return "ok: game stopped"

    async def tick(self, now: float) -> None:
        if self.game is not None and not self.game.done:
            await self.game.tick()
