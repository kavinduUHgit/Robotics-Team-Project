# DeskBuddy test results

- Date: 2026-12-14 11:10
- Seed: 12345, time scale ×4, trial scale ×0.25
- Scenarios: T3 Dock from random poses (shuffled desk)
- Simulated time 418 s, wall-clock 106 s
- Scored with the SimulationOracle (ground truth); the robot itself only had its sensors, odometry and memory.
- Per-trial data: `<scenario>.csv`; every robot event of every trial: `<scenario>_events.csv`.

| Scenario | Metric | n | Mean | Std | Min | Max | Rule | Result |
|---|---|---|---|---|---|---|---|---|
| T3 | success (%) | 5 | 40 | 54.77 | 0 | 100 | ≥ 90 % | FAIL |
| T3 | time to dock (s) | 2 | 26.27 | 7.84 | 20.73 | 31.81 |  | - |
| T3 | lateral offset (mm) | 2 | 1.05 | 1.95 | -0.33 | 2.43 | \|max\| ≤ 14 | pass |
| T3 | yaw error (°) | 2 | 0.42 | 1.1 | -0.36 | 1.2 |  | - |
| T3 | retries | 5 | 0 | 0 | 0 | 0 |  | - |
| T3 | marker corrections > 2 cm | 5 | 1.8 | 1.1 | 1 | 3 |  | - |
| T3 | pose estimate error at the end (mm) | 5 | 53.11 | 62.29 | 9.24 | 161 |  | - |

**1 checks passed, 1 failed** (5 informative metrics).

## Interpretation

- **T3**: success (%) 40 ± 54.77 (**below target**). 2/5 docked and charged. Offsets and yaw are over the successful runs; the pogo pads tolerate ±14 mm sideways.
