# PerceptBot D3 results

Generated 2026-12-18 04:51 by `make report`. Re-run the Unity scenarios (F1 → Tests), `make evals` and the training pipelines, then `make report`.

## Unity scenarios (T1–T12, T16–T19, T21–T23)

Run `2026-12-17_2014` (CSV per scenario in `TestResults/2026-12-17_2014/`).


- Date: 2026-12-17 20:14
- Seed: 12345, time scale ×4, trial scale ×0.2
- Scenarios: T9 Intent accuracy
- Simulated time 0 s, wall-clock 0 s
- Scored with the SimulationOracle (ground truth); the robot itself only had its sensors, odometry and memory.
- Per-trial data: `<scenario>.csv`; every robot event of every trial: `<scenario>_events.csv`.

| Scenario | Metric | n | Mean | Std | Min | Max | Rule | Result |
|---|---|---|---|---|---|---|---|---|
| T9 | accuracy (%) | 1 | 100 | 0 | 100 | 100 | ≥ 95 % | pass |
| T9 | phrases | 1 | 103 | 0 | 103 | 103 |  | - |

**1 checks passed, 0 failed** (1 informative metrics).

### Interpretation

- **T9**: accuracy (%) 100; phrases 103. All 103 phrases parsed correctly (no confusions).


## Brain evals (T13–T15, golden conversations)

From `Brain/data/evals/latest.json` (2026-12-18 04:50).

| Eval | Result | Note |
|---|---|---|
| T14 intent routing | 0.3867 (OOS recall 1.0) | Router on 150 held-out phrases (rules only (no trained classifier/embeddings: run make train-intent)). |
| T15 tool calls | — | LLM evals skipped (Ollama down or --skip-llm). |
| Golden conversations | 1.0 | 13/13 golden conversations against FakeUnity (deterministic only; LLM off) |
| T13 end of speech → first audio (p50/p95 ms) | — | No interaction traces yet: run the brain with Unity, talk to it (or play tests/fixtures/wav), then re-run. |

## Trained models

_No trained models registered yet (`make train-intent`, `make train-vision`, `make train-llm`)._
