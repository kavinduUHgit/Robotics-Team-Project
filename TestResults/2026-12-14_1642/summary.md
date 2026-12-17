# DeskBuddy test results

- Date: 2026-12-14 16:44
- Seed: 12345, time scale ×4, trial scale ×1
- Scenarios: T11 Everyday commands from the dock: come here, find the keyboard
- Simulated time 550 s, wall-clock 144 s
- Scored with the SimulationOracle (ground truth); the robot itself only had its sensors, odometry and memory.
- Per-trial data: `<scenario>.csv`; every robot event of every trial: `<scenario>_events.csv`.

| Scenario | Metric | n | Mean | Std | Min | Max | Rule | Result |
|---|---|---|---|---|---|---|---|---|
| T11 | come here: success (%) | 5 | 60 | 54.77 | 0 | 100 | ≥ 80 % | FAIL |
| T11 | come here: time (s) | 3 | 48.3 | 21.61 | 23.51 | 63.18 | mean ≤ 25 | FAIL |
| T11 | find keyboard: success (%) | 5 | 100 | 0 | 100 | 100 | ≥ 80 % | pass |
| T11 | find keyboard: time (s) | 5 | 47.58 | 22.29 | 32.86 | 87.01 | mean ≤ 45 | FAIL |
| T11 | stalls per trial | 10 | 4.2 | 5.9 | 0 | 18 |  | - |
| T11 | cliff stops per trial | 10 | 0.2 | 0.42 | 0 | 1 |  | - |

**1 checks passed, 3 failed** (2 informative metrics).

## Interpretation

- **T11**: come here: success (%) 60 ± 54.77 (**below target**); come here: time (s) 48.3 ± 21.61 (**below target**); find keyboard: success (%) 100 ± 0; find keyboard: time (s) 47.58 ± 22.29 (**below target**); stalls per trial 4.2 ± 5.9; cliff stops per trial 0.2 ± 0.42. Each trial starts docked, as a new session on the robot's own map (empty for the first), so the robot first backs off the dock, and "find" starts with no memory of where the keyboard was. Times are only averaged over successful trials; the CSV has every trial with its stalls, cliff stops and replans.
