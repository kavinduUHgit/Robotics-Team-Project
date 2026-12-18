---
name: run-all-tests
description: Run the full PerceptBot D3 test pyramid - Unity compile, EditMode and PlayMode suites, the T1-T23 scenarios, brain pytest with the core coverage gate, lint, evals, and the results report. Use before a commit at the end of a phase, before the viva, or when asked whether everything still works.
---

# Run all tests

Report progress as you go. Poll long runs about every 90 s, never with one long blocking wait.

## 1. Brain (fast, ~10 s)
```bash
cd Brain
uv run ruff check src tests training && uv run ruff format --check src tests training
uv run pytest -q                 # unit + contract + integration + deterministic golden conversations
cd .. && make test               # same, plus the core coverage gate ≥ 70 %
```
The LLM golden cases and tool-call evals run only when `ollama serve` is up with `qwen2.5:1.5b` pulled (`make models`).

## 2. Unity
1. **Compile.** Refresh and read the console: zero errors.
2. **EditMode.** Run all of them (Test Runner, or MCP `run_tests` with mode EditMode). Key suites: `SafetyVetoV2Tests`,
   `D3HardwareTests`, `D3MotionTests`, `D3NeckTests`, `D3FaceTests`, `PbpContractTests`.
3. **PlayMode.** Run all of them. Unity must have `runInBackground` on, or Play freezes when the editor is hidden.
4. **Scenarios.** Open `DeskBuddy.unity`, Play, then press `F5` (or F1 panel → Run all tests).
   - D3 runs T1–T12, T16–T19, T21–T23. T13–T15 and T20 are imported from the brain evals.
   - Output goes to `TestResults/<ts>/` (`latest` symlink): one CSV per scenario plus `summary.md`.
   - T18 and T21 are long. Use the trial scale for quick runs.

## 3. Evals and report
```bash
make evals      # → Brain/data/evals/latest.json (intent, tool calls, golden pass rate, voice latency, detector)
make report     # → docs/RESULTS.md + docs/results/*.png
```

## 4. Must hold
- T1 has **0 falls** forwards and in **reverse**.
- T16 stops in < 1 s, 10/10.
- T17 has 0 limit violations.
- T22 has 0 falls.
- Brain tests are green.
- The safety grep shows no new write paths: `grep -rn "Veto\|SafetyConfig\|EStop" Brain Assets/DeskBuddy/Scripts/Bridge`.
- Without the brain: WASD drives, the robot stops at the edge (also backing up) and docks.
