# DeskBuddy test results

- Date: 2026-12-14 16:40
- Seed: 12345, time scale ×4, trial scale ×1
- Scenarios: T11 Everyday commands from the dock: come here, find the keyboard
- Simulated time 683 s, wall-clock 180 s
- Scored with the SimulationOracle (ground truth); the robot itself only had its sensors, odometry and memory.
- Per-trial data: `<scenario>.csv`; every robot event of every trial: `<scenario>_events.csv`.

| Scenario | Metric | n | Mean | Std | Min | Max | Rule | Result |
|---|---|---|---|---|---|---|---|---|
| T11 | come here: success (%) | 5 | 40 | 54.77 | 0 | 100 | ≥ 80 % | FAIL |
| T11 | come here: time (s) | 2 | 45.22 | 12.21 | 36.59 | 53.86 | mean ≤ 25 | FAIL |
| T11 | find keyboard: success (%) | 5 | 60 | 54.77 | 0 | 100 | ≥ 80 % | FAIL |
| T11 | find keyboard: time (s) | 3 | 46.52 | 8.24 | 38.1 | 54.57 | mean ≤ 45 | FAIL |
| T11 | stalls per trial | 10 | 9.6 | 10.39 | 0 | 29 |  | - |
| T11 | cliff stops per trial | 10 | 0.3 | 0.95 | 0 | 3 |  | - |

**0 checks passed, 4 failed** (2 informative metrics).

## Interpretation

- **T11**: come here: success (%) 40 ± 54.77 (**below target**); come here: time (s) 45.22 ± 12.21 (**below target**); find keyboard: success (%) 60 ± 54.77 (**below target**); find keyboard: time (s) 46.52 ± 8.24 (**below target**); stalls per trial 9.6 ± 10.39; cliff stops per trial 0.3 ± 0.95. Each trial starts docked, as a new session on the robot's own map (empty for the first), so the robot first backs off the dock, and "find" starts with no memory of where the keyboard was. Times are only averaged over successful trials; the CSV has every trial with its stalls, cliff stops and replans.
