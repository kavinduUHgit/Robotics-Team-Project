"""Golden conversations (26) against a real Percy and a FakeUnity body.

Deterministic cases always run. LLM cases need Ollama with a usable model and are skipped otherwise.
Run: `cd Brain && uv run pytest tests/evals -q` (with `ollama serve` running for the LLM ones).
"""

from typing import Any

import httpx
import pytest

from percy.evals.golden import load_cases, run_case

CASES = load_cases()


def _ollama_up() -> bool:
    try:
        return httpx.get("http://127.0.0.1:11434/api/tags", timeout=1).status_code == 200
    except Exception:
        return False


OLLAMA = _ollama_up()


def test_there_are_26_cases() -> None:
    assert len(CASES) == 26
    assert len({c["name"] for c in CASES}) == 26


@pytest.mark.parametrize("case", [c for c in CASES if not c["llm"]], ids=lambda c: c["name"])
async def test_deterministic(case: dict[str, Any], tmp_path) -> None:  # type: ignore[no-untyped-def]
    fails = await run_case(case, tmp_path, use_llm=False)
    assert not fails, "\n".join(fails)


@pytest.mark.skipif(not OLLAMA, reason="Ollama not running")
@pytest.mark.parametrize("case", [c for c in CASES if c["llm"]], ids=lambda c: c["name"])
async def test_llm(case: dict[str, Any], tmp_path) -> None:  # type: ignore[no-untyped-def]
    fails = await run_case(case, tmp_path, use_llm=True)
    assert not fails, "\n".join(fails)
