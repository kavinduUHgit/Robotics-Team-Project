"""Train + evaluate the intent classifier (spec 18.1).

bge-small embeddings (the brain's own Embedder) → logistic regression. Eval on a stratified 20 %
hold-out and on the 150-phrase hand-written test set (never trained). Targets: accuracy ≥ 95 %, out-of-scope recall
≥ 90 %. Writes intent_clf.joblib, labels.json, metrics.json, confusion.png, errors.csv to Brain/models/intent_clf/<ts>/
and registers it in models/registry.yaml.
"""

from __future__ import annotations

import argparse
import csv
import json
from pathlib import Path

import joblib
import numpy as np
import yaml
from sklearn.linear_model import LogisticRegression
from sklearn.metrics import accuracy_score, confusion_matrix, recall_score
from sklearn.model_selection import train_test_split

from percy.dialogue.intent_clf import TRAINED_MIN_PROB
from percy.memory.vectors import Embedder
from training.common import MODELS, out_dir, register, write_metrics
from training.intent.build_data import HERE, build, norm

TARGET_ACC, TARGET_OOS = 0.95, 0.90


def classifier() -> LogisticRegression:
    """Chosen by 4-fold cross-validation grouped by seed phrase (so a phrase's variants never sit on both sides), not on
    the test set: at p ≥ 0.6 it handles 82 % of unseen wordings against 68 % with C = 8 + isotonic calibration."""
    return LogisticRegression(C=100.0, max_iter=3000, class_weight="balanced")


def load_rows(path: Path) -> tuple[list[str], list[str]]:
    rows = [json.loads(line) for line in path.read_text().splitlines() if line.strip()]
    return [r["text"] for r in rows], [r["label"] for r in rows]


def confusion_png(y: list[str], p: list[str], labels: list[str], path: Path, title: str) -> None:
    import matplotlib

    matplotlib.use("Agg")
    import matplotlib.pyplot as plt

    cm = confusion_matrix(y, p, labels=labels)
    fig, ax = plt.subplots(figsize=(12, 11))
    ax.imshow(cm, cmap="Oranges")
    ax.set_xticks(range(len(labels)), labels, rotation=90, fontsize=7)
    ax.set_yticks(range(len(labels)), labels, fontsize=7)
    ax.set_xlabel("predicted")
    ax.set_ylabel("true")
    ax.set_title(title)
    for i, j in zip(*np.nonzero(cm), strict=True):
        ax.text(j, i, str(cm[i, j]), ha="center", va="center", fontsize=6, color="black" if cm[i, j] < cm.max() / 2 else "white")
    fig.tight_layout()
    fig.savefig(path, dpi=130)
    plt.close(fig)


def main(seed: int = 7, paraphrase: bool = False) -> dict[str, float]:
    data = build(seed, paraphrase)
    texts, labels = load_rows(data)
    emb = Embedder("BAAI/bge-small-en-v1.5", MODELS / "embed", allow_download=True)
    if emb.name == "hash":
        raise SystemExit("bge-small embeddings unavailable (install the memory extra / allow the download)")
    x = emb.embed(texts)
    xtr, xte, ytr, yte, _, tte = train_test_split(x, labels, texts, test_size=0.2, stratify=labels, random_state=seed)
    clf = classifier().fit(xtr, ytr)
    pte = list(clf.predict(xte))

    test = yaml.safe_load((HERE / "test_set.yaml").read_text())
    ttexts, tlabels = [norm(t) for t, _ in test], [lab for _, lab in test]
    overlap = set(ttexts) & set(texts)
    assert not overlap, f"test phrases leaked into training: {sorted(overlap)[:5]}"
    pt = list(clf.predict(emb.embed(ttexts)))
    proba = clf.predict_proba(emb.embed(ttexts)).max(axis=1)

    def oos_recall(y: list[str], p: list[str]) -> float:
        return float(recall_score([v == "llm" for v in y], [v == "llm" for v in p]))

    # What the brain actually does: below TRAINED_MIN_PROB the classifier abstains and the LLM answers.
    routed = [p if c >= TRAINED_MIN_PROB else "llm" for p, c in zip(pt, proba, strict=True)]

    m = {
        "heldout_accuracy": round(accuracy_score(yte, pte), 4),
        "heldout_oos_recall": round(oos_recall(yte, pte), 4),
        "test_accuracy": round(accuracy_score(tlabels, pt), 4),
        "test_oos_recall": round(oos_recall(tlabels, pt), 4),
        "routed_min_prob": TRAINED_MIN_PROB,
        "routed_accuracy": round(accuracy_score(tlabels, routed), 4),
        "routed_oos_recall": round(oos_recall(tlabels, routed), 4),
        "routed_wrong_tool": int(sum(r != "llm" and r != y for r, y in zip(routed, tlabels, strict=True))),
        "n_train": len(ytr),
        "n_heldout": len(yte),
        "n_test": len(tlabels),
        "labels": len(set(labels)),
        "embedder": emb.name,
        "target_accuracy": TARGET_ACC,
        "target_oos_recall": TARGET_OOS,
    }
    # Targets apply to the routed behaviour (the classifier is only trusted above its threshold); the raw argmax
    # numbers are kept for comparison.
    m["passed"] = bool(m["routed_accuracy"] >= TARGET_ACC and m["routed_oos_recall"] >= TARGET_OOS)

    # Final model on all data.
    final = classifier().fit(x, labels)
    d = out_dir("intent_clf")
    joblib.dump(final, d / "intent_clf.joblib")
    (d / "labels.json").write_text(json.dumps(sorted(set(labels)), indent=1))
    uniq = sorted(set(labels))
    confusion_png(
        tlabels, pt, uniq, d / "confusion.png", f"Intent test set: acc {m['test_accuracy']:.3f}, OOS recall {m['test_oos_recall']:.3f}"
    )
    with (d / "errors.csv").open("w", newline="") as f:
        w = csv.writer(f)
        w.writerow(["set", "text", "true", "predicted", "confidence"])
        w.writerows(["test", t, y, p, f"{c:.3f}"] for t, y, p, c in zip(ttexts, tlabels, pt, proba, strict=True) if y != p)
        w.writerows(["heldout", t, y, p, ""] for t, y, p in zip(tte, yte, pte, strict=True) if y != p)
    write_metrics(d, m)
    register("intent_clf", d, m, {"model": "intent_clf.joblib", "labels": "labels.json"})
    print(json.dumps(m, indent=2))
    return m


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--seed", type=int, default=7)
    ap.add_argument("--paraphrase", action="store_true", help="add local-LLM paraphrases (needs Ollama)")
    a = ap.parse_args()
    main(a.seed, a.paraphrase)
