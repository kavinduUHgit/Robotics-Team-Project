# DeskBuddy test results

- Date: 2026-12-14 19:16
- Seed: 12345, time scale ×4, trial scale ×1
- Scenarios: T11 Everyday commands from the dock: come here, find the keyboard
- Simulated time 509 s, wall-clock 129 s
- Scored with the SimulationOracle (ground truth); the robot itself only had its sensors, odometry and memory.
- Per-trial data: `<scenario>.csv`; every robot event of every trial: `<scenario>_events.csv`.

| Scenario | Metric | n | Mean | Std | Min | Max | Rule | Result |
|---|---|---|---|---|---|---|---|---|
| T11 | come here: success (%) | 5 | 80 | 44.72 | 0 | 100 | ≥ 80 % | pass |
| T11 | come here: time (s) | 4 | 49.57 | 13.52 | 34.17 | 61.07 | mean ≤ 25 | FAIL |
| T11 | find keyboard: success (%) | 5 | 80 | 44.72 | 0 | 100 | ≥ 80 % | pass |
| T11 | find keyboard: time (s) | 4 | 39.79 | 5.91 | 34.5 | 48.05 | mean ≤ 45 | pass |
| T11 | stalls per trial | 10 | 5.6 | 7.49 | 0 | 22 |  | - |
| T11 | cliff stops per trial | 10 | 0.3 | 0.67 | 0 | 2 |  | - |

**3 checks passed, 1 failed** (2 informative metrics).

## Interpretation

- **T11**: come here: success (%) 80 ± 44.72; come here: time (s) 49.57 ± 13.52 (**below target**); find keyboard: success (%) 80 ± 44.72; find keyboard: time (s) 39.79 ± 5.91; stalls per trial 5.6 ± 7.49; cliff stops per trial 0.3 ± 0.67. Each trial starts docked, as a new session on the robot's own map (empty for the first), so the robot first backs off the dock, and "find" starts with no memory of where the keyboard was. Times are only averaged over successful trials; the CSV has every trial with its stalls, cliff stops and replans.
