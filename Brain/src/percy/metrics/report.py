"""`make report`: collect Unity scenario results + brain evals + training metrics into docs/RESULTS.md, with plots.

Inputs (whatever exists): TestResults/latest (or LATEST.txt) from the Unity ScenarioRunner, Brain/data/evals/latest.json
from `make evals`, Brain/models/registry.yaml from the training pipelines. Plots go to docs/results/ (matplotlib).
"""

from __future__ import annotations

import csv
import json
import shutil
import time
from pathlib import Path
from typing import Any

import yaml

ROOT = Path(__file__).resolve().parents[4]
BRAIN = ROOT / "Brain"
OUT_MD = ROOT / "docs" / "RESULTS.md"
PLOTS = ROOT / "docs" / "results"


def latest_unity_run() -> Path | None:
    tr = ROOT / "TestResults"
    if (tr / "latest").exists():
        return (tr / "latest").resolve()
    if (tr / "LATEST.txt").exists():
        p = tr / (tr / "LATEST.txt").read_text().strip()
        return p if p.exists() else None
    runs = sorted(d for d in tr.glob("20*") if d.is_dir()) if tr.exists() else []
    return runs[-1] if runs else None


def _rows(path: Path) -> list[dict[str, str]]:
    with path.open(newline="") as f:
        return list(csv.DictReader(f))


def _num(x: str | None) -> float | None:
    try:
        return float(x) if x not in (None, "", "NaN") else None
    except ValueError:
        return None


def plots(run: Path | None, evals: dict[str, Any]) -> list[tuple[str, str]]:
    """Make the standard plots; returns (title, relative path) pairs. Skips quietly when matplotlib is missing."""
    try:
        import matplotlib

        matplotlib.use("Agg")
        import matplotlib.pyplot as plt
    except ImportError:
        return []
    PLOTS.mkdir(parents=True, exist_ok=True)
    made: list[tuple[str, str]] = []

    def save(fig: Any, name: str, title: str) -> None:
        fig.tight_layout()
        fig.savefig(PLOTS / name, dpi=120)
        plt.close(fig)
        made.append((title, f"results/{name}"))

    if run is not None:
        if (f := run / "T1_edge_safety.csv").exists():
            rows = _rows(f)
            col = next((c for c in (rows[0].keys() if rows else []) if "stop" in c and "mm" in c), None)
            if col:
                fwd = [v for r in rows if r.get("direction", "forward") == "forward" and (v := _num(r[col])) is not None]
                rev = [v for r in rows if r.get("direction") == "reverse" and (v := _num(r[col])) is not None]
                fig, ax = plt.subplots(figsize=(6, 3.5))
                ax.hist([fwd, rev], bins=15, label=["forward", "reverse"], stacked=False)
                ax.set_xlabel(col.replace("_", " "))
                ax.set_ylabel("trials")
                ax.legend()
                ax.set_title("T1 edge safety: where the robot stopped")
                save(fig, "t1_edge.png", "T1 edge safety")
        if (f := run / "T11_neck_tracking.csv").exists():
            rows = [r for r in _rows(f) if r["trial"] == "1"]
            fig, ax = plt.subplots(figsize=(7, 3.5))
            ax.plot([float(r["t"]) for r in rows], [float(r["true_bearing_deg"]) for r in rows], label="user bearing")
            ax.plot([float(r["t"]) for r in rows], [float(r["neck_pan_deg"]) for r in rows], label="neck pan")
            ax.set_xlabel("s")
            ax.set_ylabel("°")
            ax.legend()
            ax.set_title("T11 neck tracking (trial 1)")
            save(fig, "t11_tracking.png", "T11 neck tracking")
        if (f := run / "T18_battery_thermal.csv").exists():
            rows = _rows(f)
            fig, ax = plt.subplots(figsize=(7, 3.5))
            t = [float(r["t_s"]) / 60 for r in rows]
            ax.plot(t, [float(r["battery_pct"]) for r in rows], label="battery %")
            ax2 = ax.twinx()
            ax2.plot(t, [float(r["soc_c"]) for r in rows], color="tab:red", label="SoC °C")
            ax.set_xlabel("min")
            ax.set_ylabel("battery %")
            ax2.set_ylabel("°C")
            ax.set_title("T18 LLM load: battery and SoC temperature")
            save(fig, "t18_battery_thermal.png", "T18 battery + thermal")
    lat = evals.get("voice_latency", {})
    stages = [("STT", "stt_ms_p50"), ("LLM first token", "llm_first_token_ms_p50"), ("TTS first audio", "tts_first_audio_ms_p50")]
    vals = [(n, lat.get(k)) for n, k in stages if lat.get(k) is not None]
    if vals:
        fig, ax = plt.subplots(figsize=(6, 2.8))
        ax.barh([n for n, _ in vals][::-1], [v for _, v in vals][::-1])
        ax.set_xlabel("ms after end of speech (p50)")
        ax.set_title("T13 voice pipeline latency")
        save(fig, "t13_latency.png", "T13 voice latency")
    return made


def build() -> str:
    run = latest_unity_run()
    ev_path = BRAIN / "data" / "evals" / "latest.json"
    evals: dict[str, Any] = json.loads(ev_path.read_text()) if ev_path.exists() else {}
    reg_path = BRAIN / "models" / "registry.yaml"
    reg: dict[str, Any] = (yaml.safe_load(reg_path.read_text()) or {}) if reg_path.exists() else {}
    figs = plots(run, evals)
    md = [
        f"# PerceptBot D3 results\n\nGenerated {time.strftime('%Y-%m-%d %H:%M')} by `make report`. "
        "Re-run the Unity scenarios (F1 → Tests), `make evals` and the training pipelines, then `make report`.\n"
    ]
    md.append("## Unity scenarios (T1–T12, T16–T19, T21–T23)\n")
    if run is not None and (run / "summary.md").exists():
        body = (run / "summary.md").read_text().split("\n", 1)[1]
        md.append(f"Run `{run.name}` (CSV per scenario in `TestResults/{run.name}/`).\n")
        md.append(body.replace("\n## ", "\n### "))
    else:
        md.append("_No Unity run yet: open DeskBuddy.unity, Play, F1 → Run all tests._\n")
    md.append("\n## Brain evals (T13–T15, golden conversations)\n")
    if evals:
        md.append(f"From `Brain/data/evals/latest.json` ({evals.get('date')}).\n")
        md.append("| Eval | Result | Note |\n|---|---|---|")
        for key, label, metric in (
            ("intent_fresh", "T14 intent routing, fresh phrases (quote this one)", "accuracy"),
            ("intent", "T14 intent routing, original set (consulted while tuning)", "accuracy"),
            ("tool_calls", "T15 tool calls, rules then LLM", "routed_tool_accuracy"),
            ("persona", "Golden conversations", "pass_rate"),
            ("voice_latency", "T13 end of speech → first audio (p50/p95 ms)", "eos_to_first_audio_ms_p50"),
        ):
            b = evals.get(key, {})
            v = b.get(metric)
            if key == "voice_latency" and v is not None:
                v = f"{v} / {b.get('eos_to_first_audio_ms_p95')}"
            if key.startswith("intent") and v is not None:
                v = f"{v} (OOS recall {b.get('oos_recall')})"
            md.append(f"| {label} | {v if v is not None else '—'} | {b.get('note', b.get('error', ''))} |")
    else:
        md.append("_No evals yet: `make evals`._")
    md.append("\n## Trained models\n")
    if reg:
        md.append("| Model | Path | Key metrics |\n|---|---|---|")
        for name, e in reg.items():
            mets = {k: v for k, v in (e.get("metrics") or {}).items() if isinstance(v, (int, float)) and not isinstance(v, bool)}
            md.append(f"| {name} | `{e.get('path')}` | {', '.join(f'{k} {v}' for k, v in list(mets.items())[:5])} |")
    else:
        md.append("_No trained models registered yet (`make train-intent`, `make train-vision`, `make train-llm`)._")
    if figs:
        md.append("\n## Plots\n")
        md += [f"### {t}\n\n![{t}]({p})\n" for t, p in figs]
    if run is not None:
        for png in run.glob("*.png"):
            PLOTS.mkdir(parents=True, exist_ok=True)
            shutil.copy2(png, PLOTS / png.name)
    return "\n".join(md) + "\n"


def main() -> None:
    OUT_MD.parent.mkdir(parents=True, exist_ok=True)
    OUT_MD.write_text(build())
    print(f"→ {OUT_MD}")


if __name__ == "__main__":
    main()
