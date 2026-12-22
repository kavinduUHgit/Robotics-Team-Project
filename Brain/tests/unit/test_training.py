import json
from collections import Counter

import yaml
from training.intent.build_data import HERE as INTENT
from training.intent.build_data import OOS_TARGET, PER_INTENT, norm
from training.intent.build_data import build as build_intent
from training.llm.build_data import DATA, all_tools
from training.llm.build_data import build as build_llm


def test_intent_dataset_balanced_and_no_test_leak() -> None:
    rows = [json.loads(x) for x in build_intent().read_text().splitlines() if x.strip()]
    c = Counter(r["label"] for r in rows)
    assert len(c) == 41 and min(v for k, v in c.items() if k != "llm") == PER_INTENT and c["llm"] == OOS_TARGET
    test = {norm(t) for t, _ in yaml.safe_load((INTENT / "test_set.yaml").read_text())}
    assert len(test) >= 150 and not test & {r["text"] for r in rows}
    labels = {lab for _, lab in yaml.safe_load((INTENT / "test_set.yaml").read_text())}
    assert labels <= set(c)  # every test label is a trained label


def test_llm_dataset_valid_tool_calls() -> None:
    counts = build_llm()
    assert counts == {"train": 960, "valid": 120, "test": 120}
    tools = all_tools()
    rows = [json.loads(x) for f in ("train", "valid", "test") for x in (DATA / f"{f}.jsonl").read_text().splitlines() if x.strip()]
    calls = [m["tool_calls"][0]["function"] for r in rows for m in r["messages"] if m.get("tool_calls")]
    assert len(calls) == 600
    assert all(c["name"] in tools for c in calls)
    assert all(m["content"].count("[") <= 2 for r in rows for m in r["messages"] if m["role"] == "assistant")
