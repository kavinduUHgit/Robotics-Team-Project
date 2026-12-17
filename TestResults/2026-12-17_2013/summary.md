# DeskBuddy test results

- Date: 2026-12-17 20:14
- Seed: 12345, time scale ×4, trial scale ×0.2
- Scenarios: T1 Edge safety
- Simulated time 30 s, wall-clock 7 s
- Scored with the SimulationOracle (ground truth); the robot itself only had its sensors, odometry and memory.
- Per-trial data: `<scenario>.csv`; every robot event of every trial: `<scenario>_events.csv`.

| Scenario | Metric | n | Mean | Std | Min | Max | Rule | Result |
|---|---|---|---|---|---|---|---|---|
| T1 | falls | 6 | 0 | 0 | 0 | 0 | total = 0 | pass |
| T1 | stop distance after trigger (mm) | 6 | 0.77 | 0.61 | 0.28 | 1.95 |  | - |
| T1 | axle-to-edge margin (mm) | 6 | 47.18 | 2.7 | 42.75 | 49.47 | min > 0 | pass |
| T1 | peak speed (m/s) | 6 | 0.12 | 0.05 | 0.07 | 0.17 |  | - |

**2 checks passed, 0 failed** (2 informative metrics).

## Interpretation

- **T1**: falls 0 ± 0; stop distance after trigger (mm) 0.77 ± 0.61; axle-to-edge margin (mm) 47.18 ± 2.7; peak speed (m/s) 0.12 ± 0.05. The cliff sensors fired and the robot stopped on the desk in 6/6 runs at full manual speed. The braking distance is how far it rolled after the sensor saw the edge; the margin is how far the wheel axle stayed from the edge.
