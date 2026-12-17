# DeskBuddy test results

- Date: 2026-12-14 10:33
- Seed: 12345, time scale ×4, trial scale ×0.25
- Scenarios: T3 Dock from random poses (shuffled desk)
- Simulated time 436 s, wall-clock 110 s
- Scored with the SimulationOracle (ground truth); the robot itself only had its sensors, odometry and memory.
- Per-trial data: `<scenario>.csv`; every robot event of every trial: `<scenario>_events.csv`.

| Scenario | Metric | n | Mean | Std | Min | Max | Rule | Result |
|---|---|---|---|---|---|---|---|---|
| T3 | success (%) | 5 | 40 | 54.77 | 0 | 100 | ≥ 90 % | FAIL |
| T3 | time to dock (s) | 2 | 35.36 | 6.02 | 31.11 | 39.62 |  | - |
| T3 | lateral offset (mm) | 2 | 6.47 | 2.17 | 4.93 | 8.01 | \|max\| ≤ 14 | pass |
| T3 | yaw error (°) | 2 | -1.37 | 0.92 | -2.02 | -0.72 |  | - |
| T3 | retries | 5 | 0 | 0 | 0 | 0 |  | - |
| T3 | marker corrections > 2 cm | 5 | 6 | 7 | 1 | 17 |  | - |
| T3 | pose estimate error at the end (mm) | 5 | 231 | 458 | 13.57 | 1049 |  | - |

**1 checks passed, 1 failed** (5 informative metrics).

## Interpretation

- **T3**: success (%) 40 ± 54.77 (**below target**). 2/5 docked and charged. Offsets and yaw are over the successful runs; the pogo pads tolerate ±14 mm sideways.
