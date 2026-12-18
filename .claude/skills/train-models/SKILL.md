---
name: train-models
description: Train, evaluate and register PerceptBot D3's models - intent classifier, persona LLM LoRA (MLX → GGUF → Ollama), desk object detector on Unity synthetic data, wake word and face notes. Use when asked to (re)train, improve accuracy, or regenerate the model registry.
---

# Train the models

Every pipeline writes its run to `Brain/models/<name>/<timestamp>/`, with `metrics.json` and a report, and registers
the run in `Brain/models/registry.yaml`. The runtime loads the registered model and falls back when there is none.
`Brain/models/` and `Brain/data/` are git-ignored: never commit them. The data cards are in each `training/*/` folder.

| Model | Command | Needs | Target |
|---|---|---|---|
| Intent classifier (bge-small + calibrated LR) | `make train-intent` | the memory extra (fastembed), a one-time embedding download | test accuracy ≥ 0.95, OOS recall ≥ 0.90 (T14) |
| Desk detector (yolo11n) | Unity `F6` or menu `DeskBuddy/D3/Synthetic Data Capture`, then `make train-vision` | `uv sync --extra yolo` | mAP50 on synthetic val; sim-to-real (T20) |
| Persona LLM LoRA | `make train-llm` | `mlx-lm`, `LLAMA_CPP_DIR` (for GGUF), Ollama | tool accuracy ≥ 0.90 and better than base (T15) |
| Wake word | see `Brain/training/wakeword/README.md` | openWakeWord notebook | → `Brain/models/hey_percy.onnx` |
| Faces | see `Brain/training/faces/README.md` | none (enrolment is runtime) | — |

## Steps
1. **Intent.** `make train-intent`, then read `models/intent_clf/<ts>/errors.csv` and `confusion.png`. Fix the seeds
   (`training/intent/seeds.yaml`), never the test set. The build asserts there is no leakage.
2. **Vision.**
   - Capture a 4-image smoke test first (`SyntheticCaptureMenu.Run(new Vector2Int(2,2))`), check that the labels
     overlay correctly, then capture the full set.
   - Training uses `training/vision/train.py`. Label real desk photos for `sim2real.py`.
3. **LLM.**
   - `python -m training.llm.build_data` (1,200 rows, 960/120/120), then `pipeline.py` (LoRA → fuse → GGUF → `ollama create`).
   - Then `eval_ab.py` compares base vs tuned. Add 20 human persona ratings to its REPORT.md by hand.
4. Then run `make evals && make report` so the new numbers reach `docs/RESULTS.md`.
5. Credit any new dataset or model in `Brain/THIRD_PARTY.md`.
