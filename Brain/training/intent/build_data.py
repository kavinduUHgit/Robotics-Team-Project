"""Build the intent dataset: seeds × templates (prefixes, fillers, typos) → ~60 per intent, + ~300 out-of-scope.

Optional: `--paraphrase` asks a local Ollama model (default qwen2.5:3b) for extra paraphrases (synthetic, local only).
Deterministic for a given seed. Writes training/intent/data/dataset.jsonl. Never includes test_set.yaml phrases.
"""

from __future__ import annotations

import argparse
import itertools
import json
import random
import re
from pathlib import Path

import yaml

HERE = Path(__file__).parent
PER_INTENT = 90
OOS_TARGET = 420
PREFIXES = ["", "", "", "percy ", "hey percy ", "ok percy ", "percy can you ", "could you ", "can you ", "please ", "would you "]
SUFFIXES = ["", "", "", " please", " now", " for me", " thanks", " mate"]
FILLERS = ["", "", "um ", "erm ", "uh ", "so ", "right "]


def norm(s: str) -> str:
    return re.sub(r"\s+", " ", s.lower().strip())


def typo(s: str, rng: random.Random) -> str:
    """One STT/keyboard-style error: drop, double or swap a letter."""
    if len(s) < 5:
        return s
    i = rng.randrange(1, len(s) - 2)
    op = rng.choice(["drop", "double", "swap"])
    if op == "drop":
        return s[:i] + s[i + 1 :]
    if op == "double":
        return s[:i] + s[i] + s[i:]
    return s[:i] + s[i + 1] + s[i] + s[i + 2 :]


def variants(seed: str, rng: random.Random) -> list[str]:
    out = {seed}
    for _ in range(40):
        v = rng.choice(FILLERS) + rng.choice(PREFIXES) + seed + rng.choice(SUFFIXES)
        if rng.random() < 0.15:
            v = typo(v, rng)
        out.add(norm(v))
    return sorted(out)


def load_seeds() -> dict[str, list[str]]:
    """seeds.yaml + seeds_more.yaml, merged per intent without repeats (and never a test phrase: variants would leak it)."""
    test = {norm(t) for t, _ in yaml.safe_load((HERE / "test_set.yaml").read_text())}
    out: dict[str, list[str]] = {}
    for name in ("seeds.yaml", "seeds_more.yaml"):
        for label, phrases in yaml.safe_load((HERE / name).read_text()).items():
            out[label] = list(dict.fromkeys(out.get(label, []) + [n for n in map(norm, phrases) if n not in test]))
    return out


def oos(rng: random.Random) -> list[str]:
    spec = yaml.safe_load((HERE / "oos_seeds.yaml").read_text())
    out = {norm(s) for s in spec["seeds"]} - {norm(t) for t, _ in yaml.safe_load((HERE / "test_set.yaml").read_text())}
    fills = spec["fills"]
    for tpl in spec["templates"]:
        keys = re.findall(r"{(\w+)}", tpl)
        combos = list(itertools.product(*[fills[k] for k in keys]))
        rng.shuffle(combos)
        for combo in combos[:40]:
            out.add(norm(tpl.format(**dict(zip(keys, combo, strict=True)))))
    seeds = sorted(out)
    extra = [norm(rng.choice(PREFIXES) + s) for s in seeds]
    allp = sorted(set(seeds + extra))
    rng.shuffle(allp)
    return allp[:OOS_TARGET]


def paraphrase(text: str, model: str, url: str) -> list[str]:
    import httpx

    prompt = f'Give 3 different casual British English ways to say: "{text}". One per line, no numbering, no quotes.'
    r = httpx.post(
        f"{url}/api/generate", json={"model": model, "prompt": prompt, "stream": False, "options": {"temperature": 0.8}}, timeout=60
    )
    return [norm(x.strip("-• ").strip()) for x in r.json().get("response", "").splitlines() if 3 < len(x.strip()) < 80]


def build(seed: int = 7, para: bool = False, model: str = "qwen2.5:3b", url: str = "http://127.0.0.1:11434") -> Path:
    rng = random.Random(seed)
    seeds = load_seeds()
    test = {norm(t) for t, _ in yaml.safe_load((HERE / "test_set.yaml").read_text())}
    rows: list[dict[str, str]] = []
    for label, phrases in seeds.items():
        pool: set[str] = set()
        for p in phrases:
            pool.update(variants(norm(p), rng))
            if para:
                try:
                    pool.update(paraphrase(p, model, url))
                except Exception as e:  # Ollama not running: templates only
                    print(f"paraphrase skipped ({type(e).__name__})")
                    para = False
        pool -= test
        picked = sorted(pool)
        rng.shuffle(picked)
        # Keep every original seed, then fill up to PER_INTENT with variants.
        keep = [norm(p) for p in phrases if norm(p) not in test]
        rest = [x for x in picked if x not in keep]
        rows += [{"text": t, "label": label} for t in (keep + rest)[:PER_INTENT]]
    rows += [{"text": t, "label": "llm"} for t in oos(rng) if t not in test]
    out = HERE / "data" / "dataset.jsonl"
    out.parent.mkdir(exist_ok=True)
    out.write_text("\n".join(json.dumps(r) for r in rows) + "\n")
    print(f"{len(rows)} rows, {len(seeds) + 1} labels → {out}")
    return out


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--seed", type=int, default=7)
    ap.add_argument("--paraphrase", action="store_true")
    ap.add_argument("--model", default="qwen2.5:3b")
    a = ap.parse_args()
    build(a.seed, a.paraphrase, a.model)
