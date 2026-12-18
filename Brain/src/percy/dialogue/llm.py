"""Ollama client (spec 14): model check + fallback chain, warm-up, keep_alive 30m, streaming chat with tools.

temperature 0.6, top_p 0.9, max 160 tokens; `pi_realistic_tok_s` throttles streaming to Pi-like speed (labelled).
"""

from __future__ import annotations

import asyncio
import json
import os
import shutil
import time
from collections.abc import AsyncIterator
from dataclasses import dataclass, field
from typing import Any

import httpx
import structlog

_log = structlog.get_logger("llm")


@dataclass
class Chunk:
    text: str = ""
    tool_calls: list[dict[str, Any]] = field(default_factory=list)
    done: bool = False
    stats: dict[str, Any] = field(default_factory=dict)


def ollama_binary() -> str | None:
    return shutil.which("ollama") or next((p for p in ("/opt/homebrew/bin/ollama", "/usr/local/bin/ollama") if os.path.exists(p)), None)


class Llm:
    def __init__(
        self,
        url: str,
        model: str,
        fallbacks: list[str],
        temperature: float = 0.6,
        top_p: float = 0.9,
        max_tokens: int = 160,
        keep_alive: str = "30m",
        timeout_s: float = 20.0,
        pi_tok_s: float = 0.0,
    ) -> None:
        self.url, self.wanted, self.fallbacks = url.rstrip("/"), model, fallbacks
        self.model: str | None = None
        self.opts = {"temperature": temperature, "top_p": top_p, "num_predict": max_tokens, "stop": ["\nUser:", "\nuser:"]}
        self.keep_alive, self.timeout, self.pi_tok_s = keep_alive, timeout_s, pi_tok_s
        self.client = httpx.AsyncClient(timeout=httpx.Timeout(timeout_s, connect=2.0))

    async def available_models(self) -> list[str]:
        r = await self.client.get(f"{self.url}/api/tags")
        r.raise_for_status()
        return [m["name"] for m in r.json().get("models", [])]

    async def connect(self) -> str | None:
        """Pick the first pulled model of wanted + fallbacks; warm it up. None if Ollama is down."""
        try:
            have = await self.available_models()
        except Exception as e:
            _log.info("llm.unreachable", url=self.url, error=str(e)[:100])
            return None
        names = set(have) | {h.split(":")[0] for h in have if h.endswith(":latest")}
        for cand in [self.wanted, *self.fallbacks]:
            if cand in names or f"{cand}:latest" in have:
                self.model = cand if cand in have else f"{cand}:latest" if f"{cand}:latest" in have else cand
                break
        if self.model is None:
            _log.warning("llm.no_model", wanted=self.wanted, have=have)
            return None
        t0 = time.monotonic()
        try:
            await self.client.post(
                f"{self.url}/api/generate", json={"model": self.model, "prompt": "", "keep_alive": self.keep_alive}, timeout=120
            )
        except Exception as e:
            _log.warning("llm.warmup_failed", error=str(e)[:100])
        _log.info("llm.ready", model=self.model, warmup_ms=round((time.monotonic() - t0) * 1000))
        return self.model

    async def chat(self, messages: list[dict[str, Any]], tools: list[dict[str, Any]] | None = None) -> AsyncIterator[Chunk]:
        assert self.model is not None
        body: dict[str, Any] = {
            "model": self.model,
            "messages": messages,
            "stream": True,
            "options": self.opts,
            "keep_alive": self.keep_alive,
        }
        if tools:
            body["tools"] = tools
        t_last = time.monotonic()
        async with self.client.stream("POST", f"{self.url}/api/chat", json=body) as r:
            r.raise_for_status()
            async for line in r.aiter_lines():
                if not line:
                    continue
                d = json.loads(line)
                msg = d.get("message", {})
                ch = Chunk(text=msg.get("content", ""), tool_calls=msg.get("tool_calls") or [], done=bool(d.get("done")))
                if ch.done:
                    ch.stats = {k: d.get(k) for k in ("eval_count", "eval_duration", "prompt_eval_count", "total_duration")}
                if self.pi_tok_s > 0 and ch.text:
                    # Labelled simulation of a Pi 5 generating at pi_tok_s tokens/s.
                    wait = 1.0 / self.pi_tok_s - (time.monotonic() - t_last)
                    if wait > 0:
                        await asyncio.sleep(wait)
                    t_last = time.monotonic()
                yield ch

    async def complete(self, messages: list[dict[str, Any]]) -> str:
        """Non-streaming helper (summaries, fact extraction)."""
        out = []
        async for ch in self.chat(messages):
            out.append(ch.text)
        return "".join(out)

    async def close(self) -> None:
        await self.client.aclose()
