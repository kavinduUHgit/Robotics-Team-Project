"""What is this? (F17) and read this (F18): VLM / OCR on demand; results are untrusted text for the LLM."""

from __future__ import annotations

import asyncio

import numpy as np

from percy.skills.base import NoArgs, Skill, Tool
from percy.vision import vlm


def untrusted(text: str) -> str:
    return f"<untrusted_text>{text.replace('<', '‹').replace('>', '›')}</untrusted_text>"


class WhatIsThisSkill(Skill):
    name = "what_is_this"

    def __init__(self) -> None:
        super().__init__()
        self._ocr = None

    def tools(self) -> list[Tool]:
        return [
            Tool(
                "describe_view",
                "Describe what the camera sees right now",
                NoArgs,
                self.describe,
                ["what is this", "what am I holding", "what can you see"],
            ),
            Tool(
                "read_text",
                "Read printed text held up to the camera",
                NoArgs,
                self.read,
                ["read this", "what does this say", "can you read this card"],
            ),
        ]

    async def describe(self, _: NoArgs) -> str:
        p = self.p
        vis = getattr(p, "vision", None)
        if not p.cfg.privacy.camera or vis is None:
            return "error: camera unavailable"
        jpg = vis.jpeg(85)
        if jpg is None:
            return "error: no camera frame yet"
        model = await vlm.pick_model(p.cfg.llm.url)
        if model is None:
            labels = p.bus.last.get("vision.labels") or []
            return (
                untrusted("objects detected: " + ", ".join(labels[:3]))
                if labels
                else "error: no vision-language model pulled (try `ollama pull moondream`)"
            )
        await p.hal.face("clip", name="think_loop")
        return untrusted(await vlm.describe(p.cfg.llm.url, model, jpg))

    async def read(self, _: NoArgs) -> str:
        p = self.p
        vis = getattr(p, "vision", None)
        img = vis.snapshot() if vis else None
        if img is None:
            return "error: no camera frame yet"
        if self._ocr is None:
            from percy.vision.ocr import Ocr

            self._ocr = Ocr()  # type: ignore[assignment]
        text = await asyncio.to_thread(self._ocr.read, np.ascontiguousarray(img))  # type: ignore[union-attr]
        return untrusted(text) if text else "no readable text found"
