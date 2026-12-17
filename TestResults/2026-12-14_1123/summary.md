# DeskBuddy test results

- Date: 2026-12-14 11:25
- Seed: 12345, time scale ×4, trial scale ×1
- Scenarios: T3 Dock from beside each desk object (original layout)
- Simulated time 413 s, wall-clock 106 s
- Scored with the SimulationOracle (ground truth); the robot itself only had its sensors, odometry and memory.
- Per-trial data: `<scenario>.csv`; every robot event of every trial: `<scenario>_events.csv`.

| Scenario | Metric | n | Mean | Std | Min | Max | Rule | Result |
|---|---|---|---|---|---|---|---|---|
| T3 | success (%) | 13 | 15.38 | 37.55 | 0 | 100 | ≥ 90 % | FAIL |
| T3 | time to dock (s) | 2 | 96.77 | 24.5 | 79.45 | 114 |  | - |
| T3 | directness (straight line / distance driven) | 2 | 0.26 | 0.19 | 0.13 | 0.4 |  | - |
| T3 | stalls per trial | 13 | 2.23 | 5.04 | 0 | 17 |  | - |
| T3 | recoveries per trial | 13 | 2.23 | 3.59 | 0 | 11 |  | - |
| T3 | lateral offset (mm) | 2 | 0.75 | 5.45 | -3.11 | 4.6 | \|max\| ≤ 14 | pass |
| T3 | yaw error (°) | 2 | -0.24 | 1.62 | -1.39 | 0.9 |  | - |

**1 checks passed, 1 failed** (5 informative metrics).

## Interpretation

- **T3**: success (%) 15.38 ± 37.55 (**below target**). 2/13 docked and charged, one start beside each desk object. Failed from: Keyboard, CoffeeMug, BookStack, DeskLamp, Plant, Notebook, Phone, PenCup, PaperSheet_A4, PaperBall, Eraser. Directness 1 = drove the straight line; offsets and yaw are over the successful runs (the pogo pads tolerate ±14 mm).
