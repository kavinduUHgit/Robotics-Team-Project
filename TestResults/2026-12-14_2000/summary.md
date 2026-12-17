# DeskBuddy test results

- Date: 2026-12-14 20:00
- Seed: 12345, time scale ×4, trial scale ×1
- Scenarios: T11 Everyday commands from the dock: come here, find the keyboard
- Simulated time 188 s, wall-clock 48 s
- Scored with the SimulationOracle (ground truth); the robot itself only had its sensors, odometry and memory.
- Per-trial data: `<scenario>.csv`; every robot event of every trial: `<scenario>_events.csv`.

| Scenario | Metric | n | Mean | Std | Min | Max | Rule | Result |
|---|---|---|---|---|---|---|---|---|
| T11 | come here: success (%) | 5 | 100 | 0 | 100 | 100 | ≥ 80 % | pass |
| T11 | come here: time (s) | 5 | 10.04 | 0.54 | 9.56 | 10.8 | mean ≤ 25 | pass |
| T11 | find keyboard: success (%) | 5 | 100 | 0 | 100 | 100 | ≥ 80 % | pass |
| T11 | find keyboard: time (s) | 5 | 25.94 | 6.75 | 21.73 | 37.62 | mean ≤ 45 | pass |
| T11 | stalls per trial | 10 | 0.1 | 0.32 | 0 | 1 |  | - |
| T11 | cliff stops per trial | 10 | 0 | 0 | 0 | 0 |  | - |

**4 checks passed, 0 failed** (2 informative metrics).

## Interpretation

- **T11**: come here: success (%) 100 ± 0; come here: time (s) 10.04 ± 0.54; find keyboard: success (%) 100 ± 0; find keyboard: time (s) 25.94 ± 6.75; stalls per trial 0.1 ± 0.32; cliff stops per trial 0 ± 0. Each trial starts docked, as a new session on the robot's own map (empty for the first), so the robot first backs off the dock, and "find" starts with no memory of where the keyboard was. Times are only averaged over successful trials; the CSV has every trial with its stalls, cliff stops and replans.
