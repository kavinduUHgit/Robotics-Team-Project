# DeskBuddy test results

- Date: 2026-12-14 16:17
- Seed: 12345, time scale ×4, trial scale ×1
- Scenarios: T11 Everyday commands from the dock: come here, find the keyboard
- Simulated time 617 s, wall-clock 161 s
- Scored with the SimulationOracle (ground truth); the robot itself only had its sensors, odometry and memory.
- Per-trial data: `<scenario>.csv`; every robot event of every trial: `<scenario>_events.csv`.

| Scenario | Metric | n | Mean | Std | Min | Max | Rule | Result |
|---|---|---|---|---|---|---|---|---|
| T11 | come here: success (%) | 5 | 20 | 44.72 | 0 | 100 | ≥ 80 % | FAIL |
| T11 | come here: time (s) | 1 | 25.9 | 0 | 25.9 | 25.9 | mean ≤ 25 | FAIL |
| T11 | find keyboard: success (%) | 5 | 40 | 54.77 | 0 | 100 | ≥ 80 % | FAIL |
| T11 | find keyboard: time (s) | 2 | 39.4 | 1.88 | 38.07 | 40.73 | mean ≤ 45 | pass |
| T11 | stalls per trial | 10 | 9.6 | 11.19 | 0 | 29 |  | - |
| T11 | cliff stops per trial | 10 | 0.3 | 0.67 | 0 | 2 |  | - |

**1 checks passed, 3 failed** (2 informative metrics).

## Interpretation

- **T11**: come here: success (%) 20 ± 44.72 (**below target**); come here: time (s) 25.9 (**below target**); find keyboard: success (%) 40 ± 54.77 (**below target**); find keyboard: time (s) 39.4 ± 1.88; stalls per trial 9.6 ± 11.19; cliff stops per trial 0.3 ± 0.67. Each trial starts docked, as a new session on the robot's own map (empty for the first), so the robot first backs off the dock, and "find" starts with no memory of where the keyboard was. Times are only averaged over successful trials; the CSV has every trial with its stalls, cliff stops and replans.
