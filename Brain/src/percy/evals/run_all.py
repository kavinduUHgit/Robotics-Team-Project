"""`make evals`: intent, tool-call, persona (golden conversations) and voice-latency evals → data/evals/latest.json.

Each block is self-contained and says why when it cannot run (no embeddings, Ollama down, no traces yet). Unity's
report imports this file (BrainEvalImport: T13 voice latency, T14 intent, T15 tool calls, T20 detector).

  python -m percy.evals.run_all [--profile laptop] [--tool-cases 60] [--skip-llm]
"""

from __future__ import annotations

import argparse
import asyncio
import json
import tempfile
import time
from pathlib import Path
from typing import Any

import yaml

from percy import config

BRAIN = Path(__file__).resolve().parents[3]
TEST_SET = BRAIN / "training" / "intent" / "test_set.yaml"
FRESH_SET = BRAIN / "training" / "intent" / "test_set_fresh.yaml"
LLM_TEST = BRAIN / "training" / "llm" / "data" / "test.jsonl"


def _pct(xs: list[float], q: float) -> float | None:
    if not xs:
        return None
    xs = sorted(xs)
    return round(xs[min(len(xs) - 1, int(q * (len(xs) - 1) + 0.5))], 1)


# ------------------------------------------------------------------ T14 intent routing
def eval_intent(cfg: config.Config, test_set: Path = TEST_SET) -> dict[str, Any]:
    """The real router on held-out phrases: rules → trained classifier (p ≥ 0.6) → else the LLM ("llm")."""
    from percy.dialogue.intent_clf import TRAINED_MIN_PROB, load_trained
    from percy.dialogue.intents import match
    from percy.memory.vectors import Embedder

    rows = yaml.safe_load(test_set.read_text())
    emb = Embedder(cache_dir=cfg.models_dir / "embed", allow_download=False)
    clf = load_trained(cfg.models_dir) if emb.name != "hash" else None
    preds: list[str] = []
    for text, _ in rows:
        hit = match(text)
        if hit is not None:
            preds.append(hit.name)
            continue
        if clf is not None:
            proba = clf.predict_proba(emb.one(text)[None, :])[0]
            i = int(proba.argmax())
            if float(proba[i]) >= TRAINED_MIN_PROB:
                preds.append(str(clf.classes_[i]))
                continue
        preds.append("llm")
    gold = [lab for _, lab in rows]
    acc = sum(p == g for p, g in zip(preds, gold, strict=True)) / len(gold)
    oos = [p == "llm" for p, g in zip(preds, gold, strict=True) if g == "llm"]
    errors = [{"text": t, "true": g, "pred": p} for (t, g), p in zip(rows, preds, strict=True) if p != g]
    wrong = sum(p != g and p != "llm" for p, g in zip(preds, gold, strict=True))
    mode = "rules + trained classifier" if clf is not None else "rules only (no trained classifier/embeddings: run make train-intent)"
    return {
        "accuracy": round(acc, 4),
        "oos_recall": round(sum(oos) / max(1, len(oos)), 4),
        "wrong_tool": wrong,  # acted on a wrong command; other misses only fall through to the LLM
        "n": len(gold),
        "mode": mode,
        "errors": errors[:40],
        "note": f"Router on {len(gold)} held-out phrases ({mode}).",
    }


# ------------------------------------------------------------------ T15 tool calls
def _ollama_models(url: str) -> list[str]:
    import httpx

    try:
        r = httpx.get(f"{url}/api/tags", timeout=2)
        return [m["name"] for m in r.json().get("models", [])]
    except Exception:
        return []


def eval_tool_calls(cfg: config.Config, n: int) -> dict[str, Any]:
    from training.llm.eval_ab import chat

    have = _ollama_models(cfg.llm.url)
    model = next((m for m in have if m.startswith(cfg.llm.model)), None)
    if not have or model is None:
        return {"tool_accuracy": None, "note": f"Ollama not running or {cfg.llm.model} not pulled (make models)."}
    if not LLM_TEST.exists():
        return {"tool_accuracy": None, "note": "No LLM test set yet: python -m training.llm.build_data"}
    rows = [json.loads(x) for x in LLM_TEST.read_text().splitlines() if x.strip()]
    rows = [r for r in rows if "tools" in r][:n]
    from percy.dialogue.task_rules import match_task

    hits, routed_hits, by_rules, ttft = 0, 0, 0, []
    for r in rows:
        want = r["messages"][2]["tool_calls"][0]["function"]
        msg, first, _ = chat(model, r["messages"][:2], r["tools"])
        ttft.append(first * 1000)
        got = (msg.get("tool_calls") or [{}])[0].get("function", {})
        args = got.get("arguments") or {}
        ok = got.get("name") == want["name"] and all(k in args for k in want["arguments"])
        hits += ok
        # What the robot really does: the task rules first, the LLM only when they don't match.
        task = match_task(str(r["messages"][1]["content"]))
        if task is not None:
            by_rules += 1
            ok = task.tool == want["name"] and all(k in task.args for k in want["arguments"])
        routed_hits += ok
    return {
        "tool_accuracy": round(hits / max(1, len(rows)), 4),
        "routed_tool_accuracy": round(routed_hits / max(1, len(rows)), 4),
        "handled_by_rules": by_rules,
        "n": len(rows),
        "model": model,
        "ttft_ms_p50": _pct(ttft, 0.5),
        "note": f"{model} alone on {len(rows)} held-out tool cases (right tool + required args); routed = task rules first, "
        f"then the LLM ({by_rules} handled by rules).",
    }


# ------------------------------------------------------------------ persona: golden conversations
def eval_golden(use_llm: bool) -> dict[str, Any]:
    from percy.evals.golden import load_cases, run_case

    cases = [c for c in load_cases() if (not c["llm"] or use_llm) and not (use_llm and c.get("offline_only"))]
    results: dict[str, list[str]] = {}

    async def go() -> None:
        for c in cases:
            with tempfile.TemporaryDirectory() as td:
                results[c["name"]] = await run_case(c, Path(td), use_llm=use_llm and c["llm"])

    asyncio.run(go())
    passed = sum(not f for f in results.values())
    return {
        "pass_rate": round(passed / max(1, len(cases)), 4),
        "passed": passed,
        "n": len(cases),
        "llm_cases": use_llm,
        "failures": {k: v for k, v in results.items() if v},
        "note": f"{passed}/{len(cases)} golden conversations against FakeUnity" + ("" if use_llm else " (deterministic only; LLM off)"),
    }


# ------------------------------------------------------------------ T13 voice latency
def eval_latency(cfg: config.Config) -> dict[str, Any]:
    """Stage latencies from recorded interaction traces (data/metrics/latency.jsonl), relative to end of speech."""
    path = cfg.data_dir / "metrics" / "latency.jsonl"
    if not path.exists():
        return {"note": "No interaction traces yet: run the brain with Unity, talk to it (or play tests/fixtures/wav), then re-run."}
    traces = [json.loads(x) for x in path.read_text().splitlines()[-500:] if x.strip()]
    traces = [t for t in traces if t.get("kind") == "voice" and "vad_end" in t.get("marks_ms", {})]
    stages = {"stt": "stt", "llm_first_token": "llm_first_token", "tts_first_audio": "tts_first_audio"}
    out: dict[str, Any] = {"n": len(traces)}
    vad = [t["marks_ms"]["vad_end"] - t["marks_ms"].get("wake", 0) for t in traces if "wake" in t["marks_ms"]]
    out["vad_ms_p50"] = _pct(vad, 0.5)
    for key, st in stages.items():
        xs = [t["marks_ms"][st] - t["marks_ms"]["vad_end"] for t in traces if st in t["marks_ms"]]
        out[f"{key}_ms_p50"] = _pct(xs, 0.5)
    e2e = [t["marks_ms"]["tts_first_audio"] - t["marks_ms"]["vad_end"] for t in traces if "tts_first_audio" in t["marks_ms"]]
    out["eos_to_first_audio_ms_p50"] = _pct(e2e, 0.5)
    out["eos_to_first_audio_ms_p95"] = _pct(e2e, 0.95)
    out["note"] = f"{len(traces)} recorded voice interactions; times from end of speech."
    return out


# ------------------------------------------------------------------ T20 detector
def eval_detector(cfg: config.Config) -> dict[str, Any]:
    reg = cfg.models_dir / "registry.yaml"
    entry = (yaml.safe_load(reg.read_text()) or {}).get("desk_yolo") if reg.exists() else None
    if not entry:
        return {"note": "No trained detector yet: capture synthetic data (F6) and run make train-vision."}
    m = entry.get("metrics", {})
    return {
        "synthetic_map50": m.get("synthetic_map50", m.get("map50")),
        "real_map50": m.get("real_map50"),
        "note": "mAP50 on the synthetic val split and (when labelled) the real desk photos (training/vision/sim2real.py).",
    }


def main(argv: list[str] | None = None) -> dict[str, Any]:
    ap = argparse.ArgumentParser()
    ap.add_argument("--profile", default="laptop")
    ap.add_argument("--tool-cases", type=int, default=60)
    ap.add_argument("--skip-llm", action="store_true")
    a = ap.parse_args(argv)
    cfg = config.load(a.profile)
    llm_up = not a.skip_llm and bool(_ollama_models(cfg.llm.url))
    res: dict[str, Any] = {"date": time.strftime("%Y-%m-%d %H:%M"), "profile": a.profile}
    for key, fn in (
        ("intent", lambda: eval_intent(cfg)),
        ("intent_fresh", lambda: eval_intent(cfg, FRESH_SET)),
        (
            "tool_calls",
            lambda: (
                eval_tool_calls(cfg, a.tool_cases)
                if llm_up
                else {"tool_accuracy": None, "note": "LLM evals skipped (Ollama down or --skip-llm)."}
            ),
        ),
        ("persona", lambda: eval_golden(llm_up)),
        ("voice_latency", lambda: eval_latency(cfg)),
        ("detector", lambda: eval_detector(cfg)),
    ):
        t0 = time.perf_counter()
        try:
            res[key] = fn()
        except Exception as e:  # one broken eval never hides the others
            res[key] = {"error": f"{type(e).__name__}: {e}"[:300]}
        res[key]["seconds"] = round(time.perf_counter() - t0, 1)
        print(f"{key:14} {json.dumps({k: v for k, v in res[key].items() if k not in ('errors', 'failures')})}")
    out = cfg.data_dir / "evals"
    out.mkdir(parents=True, exist_ok=True)
    (out / "latest.json").write_text(json.dumps(res, indent=1))
    (out / f"evals_{time.strftime('%Y%m%d_%H%M')}.json").write_text(json.dumps(res, indent=1))
    print(f"→ {out / 'latest.json'}")
    return res


if __name__ == "__main__":
    main()
