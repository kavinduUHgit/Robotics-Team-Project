"""On-demand VLM "what is this?" (spec 16): Ollama moondream (laptop: qwen2.5vl:3b if pulled). Child-friendly,
short, and the answer is treated as untrusted text."""

from __future__ import annotations

import base64

import httpx

PROMPT = "Describe what is in the centre of this picture in one short, friendly sentence a child would understand."
CANDIDATES = ("qwen2.5vl:3b", "moondream", "moondream:latest", "llava:7b")


async def pick_model(url: str) -> str | None:
    try:
        async with httpx.AsyncClient(timeout=2) as c:
            have = [m["name"] for m in (await c.get(f"{url}/api/tags")).json().get("models", [])]
    except Exception:
        return None
    return next((m for m in CANDIDATES if m in have or f"{m}:latest" in have), None)


async def describe(url: str, model: str, jpeg: bytes, prompt: str = PROMPT, timeout: float = 30.0) -> str:
    async with httpx.AsyncClient(timeout=timeout) as c:
        r = await c.post(
            f"{url}/api/generate",
            json={
                "model": model,
                "prompt": prompt,
                "stream": False,
                "images": [base64.b64encode(jpeg).decode()],
                "options": {"num_predict": 60},
            },
        )
        r.raise_for_status()
        return str(r.json().get("response", "")).strip()
