# DeskBuddy test results

- Date: 2026-12-14 14:09
- Seed: 12345, time scale ×4, trial scale ×0.2
- Scenarios: T9 Intent accuracy
- Simulated time 1 s, wall-clock 0 s
- Scored with the SimulationOracle (ground truth); the robot itself only had its sensors, odometry and memory.
- Per-trial data: `<scenario>.csv`; every robot event of every trial: `<scenario>_events.csv`.

| Scenario | Metric | n | Mean | Std | Min | Max | Rule | Result |
|---|---|---|---|---|---|---|---|---|
| T9 | accuracy (%) | 1 | 100 | 0 | 100 | 100 | ≥ 95 % | pass |
| T9 | phrases | 1 | 103 | 0 | 103 | 103 |  | - |

**1 checks passed, 0 failed** (1 informative metrics).

## Interpretation

- **T9**: accuracy (%) 100; phrases 103. All 103 phrases parsed correctly (no confusions).
