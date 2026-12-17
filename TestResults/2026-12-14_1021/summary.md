# DeskBuddy test results

- Date: 2026-12-14 10:23
- Seed: 12345, time scale ×4, trial scale ×0.25
- Scenarios: T3 Dock from random poses (shuffled desk)
- Simulated time 418 s, wall-clock 105 s
- Scored with the SimulationOracle (ground truth); the robot itself only had its sensors, odometry and memory.
- Per-trial data: `<scenario>.csv`; every robot event of every trial: `<scenario>_events.csv`.

| Scenario | Metric | n | Mean | Std | Min | Max | Rule | Result |
|---|---|---|---|---|---|---|---|---|
| T3 | success (%) | 5 | 40 | 54.77 | 0 | 100 | ≥ 90 % | FAIL |
| T3 | time to dock (s) | 2 | 26.51 | 8.38 | 20.58 | 32.43 |  | - |
| T3 | lateral offset (mm) | 2 | 0.39 | 6.74 | -4.38 | 5.16 | \|max\| ≤ 14 | pass |
| T3 | yaw error (°) | 2 | -0.76 | 1.55 | -1.86 | 0.34 |  | - |
| T3 | retries | 5 | 0 | 0 | 0 | 0 |  | - |
| T3 | marker corrections > 2 cm | 5 | 0 | 0 | 0 | 0 |  | - |
| T3 | pose estimate error at the end (mm) | 5 | 314 | 441 | 10.47 | 1061 |  | - |

**1 checks passed, 1 failed** (5 informative metrics).

## Interpretation

- **T3**: success (%) 40 ± 54.77 (**below target**). 2/5 docked and charged. Offsets and yaw are over the successful runs; the pogo pads tolerate ±14 mm sideways.
