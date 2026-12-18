# ADR 011: Brain evals against FakeUnity; ruff line length 140

**Status:** accepted (P14)

## Context
Spec 19 wants 25 golden conversations "against FakeUnity", brain evals (`make evals`) and a results pack. Most
conversations need the local LLM, which is not always running (CI, a fresh machine). Separately, the codebase was
written to about 140 columns (the C# side too), and ruff at 120 reported 261 long lines.

## Decision
- `percy.evals.fake_unity.FakeUnity` is a scripted PBP client. It says hello, streams telemetry, acks every action
  and records what it got.
- Golden conversations are tagged `llm: false|true`.
  - The 13 deterministic cases (rules, commands, the offline reply) always run in pytest against a real Percy and
    FakeUnity, and check the actions that reach the body.
  - The 12 LLM cases are skipped when Ollama is down.
- `percy.evals.run_all` writes `Brain/data/evals/latest.json`. Unity's `BrainEvalImport` puts T13/T14/T15/T20 in
  the same summary.md, and `percy.metrics.report` builds `docs/RESULTS.md`.
- Ruff line length is 140, and `ruff format` was applied once to the brain. The remaining long user-facing strings
  carry `noqa: E501`.
- `make test` gates core coverage ≥ 70 %: protocol, bus, config, HAL, rule dialogue, memory store, skill registry.

## Consequences
- `make test` proves the brain → body path without Unity or an LLM.
- LLM quality numbers exist only after a run with Ollama; RESULTS.md says when they are missing.
