# DeskBuddy test results

- Date: 2026-12-14 10:30
- Seed: 12345, time scale ×4, trial scale ×0.25
- Scenarios: T3 Dock from random poses (shuffled desk)
- Simulated time 417 s, wall-clock 104 s
- Scored with the SimulationOracle (ground truth); the robot itself only had its sensors, odometry and memory.
- Per-trial data: `<scenario>.csv`; every robot event of every trial: `<scenario>_events.csv`.

| Scenario | Metric | n | Mean | Std | Min | Max | Rule | Result |
|---|---|---|---|---|---|---|---|---|
| T3 | success (%) | 5 | 40 | 54.77 | 0 | 100 | ≥ 90 % | FAIL |
| T3 | time to dock (s) | 2 | 26.22 | 6.93 | 21.32 | 31.11 |  | - |
| T3 | lateral offset (mm) | 2 | 6.46 | 1.05 | 5.72 | 7.21 | \|max\| ≤ 14 | pass |
| T3 | yaw error (°) | 2 | -0.43 | 0.27 | -0.62 | -0.24 |  | - |
| T3 | retries | 5 | 0 | 0 | 0 | 0 |  | - |
| T3 | marker corrections > 2 cm | 5 | 2.4 | 2.88 | 0 | 6 |  | - |
| T3 | pose estimate error at the end (mm) | 5 | 49.3 | 45.08 | 10.99 | 121 |  | - |

**1 checks passed, 1 failed** (5 informative metrics).

## Interpretation

- **T3**: success (%) 40 ± 54.77 (**below target**). 2/5 docked and charged. Offsets and yaw are over the successful runs; the pogo pads tolerate ±14 mm sideways.
