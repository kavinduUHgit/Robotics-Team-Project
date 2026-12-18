# percy training pipelines (D3 phase 13)

All pipelines are deterministic (fixed seeds), write to `Brain/models/<name>/<YYYYMMDD-HHMM>/` with a `metrics.json`,
and register the newest run in `Brain/models/registry.yaml` (git-ignored, like all of `Brain/models/`). The brain loads
models through the registry and falls back to the built-in behaviour when nothing is registered.

| Pipeline | Make target | Needs | Output | Used by |
|---|---|---|---|---|
| Intent classifier (required) | `make train-intent` | `memory` extra (bge-small), scikit-learn | `intent_clf.joblib`, `labels.json`, confusion PNG, errors CSV | `percy.dialogue.intent_clf` |
| LLM LoRA (once) | `make train-llm` | `mlx-lm`, llama.cpp (`LLAMA_CPP_DIR`), Ollama | `percy-qwen2.5-1.5b` in Ollama, `REPORT.md` | `llm.model` in config |
| Desk detector | Unity F6, then `make train-vision` | `yolo` extra (ultralytics) | `desk_yolo11n.onnx` (+ Unity copy) | `percy.vision.objects`, Unity YOLO detector |
| Sim-to-real check | `uv run python -m training.vision.sim2real` | 40 labelled desk photos | `real_map50` in metrics | report |
| Wake word "Hey Percy" (optional) | see `wakeword/README.md` | Colab | `hey_percy.onnx` | `audio.wakeword` |
| Face enrolment | none (runtime) | — | embeddings in the memory DB | `percy.vision.faces` |

Everything is synthetic or the user's own data, and stays on this machine.
