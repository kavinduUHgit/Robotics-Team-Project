# DeskBuddy test results

- Date: 2026-12-14 09:50
- Seed: 12345, time scale ×4, trial scale ×1
- Scenarios: T9 Intent accuracy, T10 Low obstacle bump (keyboard, notebook)
- Simulated time 175 s, wall-clock 44 s
- Scored with the SimulationOracle (ground truth); the robot itself only had its sensors, odometry and memory.
- Per-trial data: `<scenario>.csv`; every robot event of every trial: `<scenario>_events.csv`.

| Scenario | Metric | n | Mean | Std | Min | Max | Rule | Result |
|---|---|---|---|---|---|---|---|---|
| T9 | accuracy (%) | 1 | 100 | 0 | 100 | 100 | ≥ 95 % | pass |
| T9 | phrases | 1 | 78 | 0 | 78 | 78 |  | - |
| T10 | Keyboard: stall detected (% of contacts) | 1 | 0 | 0 | 0 | 0 | ≥ 90 % | FAIL |
| T10 | Keyboard: time to detect (ms) | 0 | - | 0 | - | - |  | - |
| T10 | Keyboard: contact (%) | 10 | 10 | 31.62 | 0 | 100 |  | - |
| T10 | Keyboard: sonar stopped first (%) | 10 | 90 | 31.62 | 0 | 100 |  | - |
| T10 | Notebook: stall detected (% of contacts) | 10 | 20 | 42.16 | 0 | 100 | ≥ 90 % | FAIL |
| T10 | Notebook: time to detect (ms) | 2 | 1892 | 1368 | 925 | 2860 |  | - |
| T10 | Notebook: contact (%) | 10 | 100 | 0 | 100 | 100 |  | - |
| T10 | Notebook: sonar stopped first (%) | 10 | 0 | 0 | 0 | 0 |  | - |

**1 checks passed, 2 failed** (7 informative metrics).

## Interpretation

- **T9**: accuracy (%) 100; phrases 78. All 78 phrases parsed correctly (no confusions).
- **T10**: Keyboard: stall detected (% of contacts) 0 (**below target**); Notebook: stall detected (% of contacts) 20 ± 42.16 (**below target**). Keyboard: the sonar stopped it first in 9/10, it touched in 1/10, and the stall was flagged in 0 of those; Notebook: the sonar stopped it first in 0/10, it touched in 10/10, and the stall was flagged in 2 of those. Stall detection compares commanded PWM and motor current with encoder speed over a 0.4 s window, so the time to detect is that window plus the motor ramp.
