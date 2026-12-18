"""LLM LoRA pipeline (spec 18.2), run once on Apple silicon with MLX.

build data → mlx-lm LoRA (Qwen2.5-1.5B-Instruct, rank 8, alpha 16, lr 1e-4, batch 4, 800 iters, prompt masking) →
fuse → GGUF (llama.cpp convert_hf_to_gguf.py) → Q4_K_M (llama-quantize) → Ollama `percy-qwen2.5-1.5b` (Modelfile with
the Qwen2.5 tool template) → A/B eval (eval_ab.py) → REPORT.md.

Needs: `uv pip install mlx-lm` (darwin), a llama.cpp checkout in $LLAMA_CPP_DIR (for GGUF), Ollama running. Each step
is skipped with a clear message when its tool is missing; then the brain keeps the base model (documented in REPORT).
"""

from __future__ import annotations

import argparse
import json
import os
import shutil
import subprocess
import sys
from pathlib import Path

from training.common import out_dir, register, write_metrics
from training.llm.build_data import DATA, build

HERE = Path(__file__).parent
BASE_HF = "Qwen/Qwen2.5-1.5B-Instruct"
OLLAMA_NAME = "percy-qwen2.5-1.5b"
LORA_CFG = """lora_parameters:
  rank: 8
  scale: 2.0        # alpha 16 / rank 8
  dropout: 0.05
"""


def run(cmd: list[str], log: Path, cwd: Path | None = None) -> bool:
    print("$", " ".join(cmd))
    with log.open("a") as f:
        p = subprocess.run(cmd, stdout=f, stderr=subprocess.STDOUT, cwd=cwd)
    print(f"  → exit {p.returncode} (log {log})")
    return p.returncode == 0


def main(iters: int = 800, quantize_base: bool = False) -> dict[str, object]:
    status: dict[str, object] = {"base": BASE_HF, "iters": iters}
    build()
    d = out_dir("percy_llm")
    log = d / "pipeline.log"
    try:
        import mlx_lm  # noqa: F401
    except ImportError:
        status["lora"] = "skipped: mlx-lm not installed (uv pip install mlx-lm)"
        write_metrics(d, status)
        print(status["lora"])
        return status
    (d / "lora.yaml").write_text(LORA_CFG)
    adapters = d / "adapters"
    ok = run(
        [
            sys.executable,
            "-m",
            "mlx_lm",
            "lora",
            "--model",
            BASE_HF,
            "--train",
            "--data",
            str(DATA),
            "--iters",
            str(iters),
            "--batch-size",
            "4",
            "--learning-rate",
            "1e-4",
            "--mask-prompt",
            "--steps-per-report",
            "20",
            "--steps-per-eval",
            "100",
            "--adapter-path",
            str(adapters),
            "--config",
            str(d / "lora.yaml"),
        ]
        + (["--grad-checkpoint"] if quantize_base else []),
        log,
    )
    status["lora"] = "ok" if ok else "failed (see pipeline.log)"
    if not ok:
        write_metrics(d, status)
        return status
    plot_loss(log, d / "loss.png")
    fused = d / "fused"
    status["fuse"] = (
        "ok"
        if run(
            [
                sys.executable,
                "-m",
                "mlx_lm",
                "fuse",
                "--model",
                BASE_HF,
                "--adapter-path",
                str(adapters),
                "--save-path",
                str(fused),
                "--dequantize",
            ],
            log,
        )
        else "failed"
    )
    llama = Path(os.environ.get("LLAMA_CPP_DIR", ""))
    gguf, q4 = d / "percy-f16.gguf", d / "percy-q4_k_m.gguf"
    if status["fuse"] == "ok" and (llama / "convert_hf_to_gguf.py").exists():
        ok = run([sys.executable, str(llama / "convert_hf_to_gguf.py"), str(fused), "--outfile", str(gguf), "--outtype", "f16"], log)
        quant = next((p for p in [llama / "build" / "bin" / "llama-quantize", llama / "llama-quantize"] if p.exists()), None)
        ok = ok and quant is not None and run([str(quant), str(gguf), str(q4), "Q4_K_M"], log)
        status["gguf"] = "ok" if ok else "failed"
    else:
        status["gguf"] = "skipped: set LLAMA_CPP_DIR to a built llama.cpp checkout"
    if status.get("gguf") == "ok" and shutil.which("ollama"):
        mf = d / "Modelfile"
        mf.write_text((HERE / "Modelfile.template").read_text().replace("{{GGUF}}", str(q4)))
        status["ollama"] = "ok" if run(["ollama", "create", OLLAMA_NAME, "-f", str(mf)], log) else "failed"
    else:
        status["ollama"] = "skipped"
    if status.get("ollama") == "ok":
        from training.llm.eval_ab import evaluate

        status["ab"] = evaluate(["qwen2.5:1.5b", OLLAMA_NAME], d)
    write_metrics(d, status)
    register("percy_llm", d, {k: v for k, v in status.items() if isinstance(v, str)}, {"adapters": "adapters", "gguf": q4.name})
    print(json.dumps(status, indent=2, default=str))
    return status


def plot_loss(log: Path, out: Path) -> None:
    import re

    import matplotlib

    matplotlib.use("Agg")
    import matplotlib.pyplot as plt

    tr, va = [], []
    for line in log.read_text().splitlines():
        if m := re.search(r"Iter (\d+): Train loss ([\d.]+)", line):
            tr.append((int(m[1]), float(m[2])))
        if m := re.search(r"Iter (\d+): Val loss ([\d.]+)", line):
            va.append((int(m[1]), float(m[2])))
    if not tr:
        return
    fig, ax = plt.subplots(figsize=(7, 4))
    ax.plot(*zip(*tr, strict=True), label="train")
    if va:
        ax.plot(*zip(*va, strict=True), "o-", label="valid")
    ax.set_xlabel("iteration")
    ax.set_ylabel("loss")
    ax.legend()
    ax.set_title("percy LoRA (Qwen2.5-1.5B)")
    fig.tight_layout()
    fig.savefig(out, dpi=130)
    plt.close(fig)


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--iters", type=int, default=800)
    ap.add_argument("--low-memory", action="store_true", help="gradient checkpointing (use with a 4-bit base if RAM is tight)")
    a = ap.parse_args()
    main(a.iters, a.low_memory)
