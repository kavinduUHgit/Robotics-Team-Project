# DeskBuddy test results

- Date: 2026-12-14 09:33
- Seed: 12345, time scale ×4, trial scale ×1
- Scenarios: T1 Edge safety, T2 Obstacle avoidance (explore 60 s), T3 Dock from random poses, T4 Spin 360, T5 MoveExact 20 cm, T6 Odometry drift (explore 60 s), T7 Find my phone: simulated detector vs YOLO, T8 Sonar bench, T9 Intent accuracy, T10 Low obstacle (keyboard) bump
- Simulated time 5039 s, wall-clock 1357 s
- Scored with the SimulationOracle (ground truth); the robot itself only had its sensors, odometry and memory.
- Per-trial data: `<scenario>.csv`; every robot event of every trial: `<scenario>_events.csv`.

| Scenario | Metric | n | Mean | Std | Min | Max | Rule | Result |
|---|---|---|---|---|---|---|---|---|
| T1 | falls | 30 | 0 | 0 | 0 | 0 | total = 0 | pass |
| T1 | stop distance after trigger (mm) | 29 | 1.1 | 0.18 | 0.26 | 1.32 |  | - |
| T1 | axle-to-edge margin (mm) | 30 | 48.61 | 7.66 | 41.87 | 86.15 | min > 0 | pass |
| T1 | peak speed (m/s) | 30 | 0.16 | 0 | 0.16 | 0.17 |  | - |
| T2 | collisions with tall props per run | 10 | 1.1 | 1.45 | 0 | 4 | mean ≤ 1 | FAIL |
| T2 | bumps into low props per run | 10 | 1.5 | 1.43 | 0 | 5 |  | - |
| T2 | min clearance (mm) | 10 | 0.97 | 3.05 | 0 | 9.65 |  | - |
| T2 | area covered (%) | 10 | 10.3 | 5.05 | 5.3 | 21.36 |  | - |
| T2 | distance driven (m) | 10 | 1.25 | 0.62 | 0.34 | 2.45 |  | - |
| T2 | falls | 10 | 0 | 0 | 0 | 0 | total = 0 | pass |
| T3 | success (%) | 20 | 35 | 48.94 | 0 | 100 | ≥ 90 % | FAIL |
| T3 | time to dock (s) | 7 | 79.2 | 24.6 | 31.23 | 101 |  | - |
| T3 | lateral offset (mm) | 7 | -0.08 | 4.16 | -4.26 | 5.89 | \|max\| ≤ 14 | pass |
| T3 | yaw error (°) | 7 | 1.16 | 3.49 | -3.25 | 7.33 |  | - |
| T3 | retries | 20 | 0.05 | 0.22 | 0 | 1 |  | - |
| T4 | heading error, odometry vs truth (°) | 10 | -0.96 | 2.12 | -3.72 | 3.19 | \|mean\| ≤ 5 | pass |
| T4 | real turn minus 360 (°) | 10 | 1.06 | 2.46 | -4.13 | 4.27 | \|mean\| ≤ 10 | pass |
| T4 | time (s) | 10 | 4.12 | 0.1 | 3.96 | 4.31 |  | - |
| T5 | distance error (mm) | 10 | -4.54 | 0.79 | -5.89 | -3.54 | \|mean\| ≤ 10 | pass |
| T5 | sideways drift (mm) | 10 | -0.54 | 1.36 | -3.1 | 0.99 |  | - |
| T5 | time (s) | 10 | 2.92 | 0.06 | 2.86 | 3.03 |  | - |
| T6 | final position error (mm) | 5 | 68.34 | 88.68 | 13.06 | 226 |  | - |
| T6 | final heading error (°) | 5 | 2.82 | 31.15 | -45.84 | 40.92 |  | - |
| T6 | position error per metre driven (mm/m) | 5 | 58.17 | 91.34 | 9.27 | 221 |  | - |
| T6 | stalls per run | 5 | 7.4 | 6.35 | 0 | 17 |  | - |
| T7 | Sim: success (%) | 10 | 30 | 48.3 | 0 | 100 | ≥ 70 % | FAIL |
| T7 | Sim: time to find (s) | 3 | 13.33 | 4.91 | 9.96 | 18.96 |  | - |
| T7 | Sim: phone detections / frames | 10 | 0.05 | 0.08 | 0 | 0.22 |  | - |
| T7 | YOLO: success (%) | 10 | 0 | 0 | 0 | 0 | ≥ 70 % | FAIL |
| T7 | YOLO: time to find (s) | 0 | - | 0 | - | - |  | - |
| T7 | YOLO: phone detections / frames | 10 | 0 | 0 | 0 | 0.01 |  | - |
| T8 | 5 cm @ 0°: reading (mm) | 47 | 50.55 | 3.65 | 45 | 60 | \|mean − 50\| ≤ 11 | pass |
| T8 | 5 cm @ 0°: dropout (%) | 1 | 6 | 0 | 6 | 6 | ≤ 10 % | pass |
| T8 | 10 cm @ 0°: reading (mm) | 49 | 99.92 | 3.83 | 93 | 108 | \|mean − 100\| ≤ 12 | pass |
| T8 | 10 cm @ 0°: dropout (%) | 1 | 2 | 0 | 2 | 2 | ≤ 10 % | pass |
| T8 | 20 cm @ 0°: reading (mm) | 49 | 200 | 4.83 | 192 | 210 | \|mean − 200\| ≤ 14 | pass |
| T8 | 20 cm @ 0°: dropout (%) | 1 | 2 | 0 | 2 | 2 | ≤ 10 % | pass |
| T8 | 40 cm @ 0°: reading (mm) | 50 | 401 | 6.78 | 390 | 417 | \|mean − 400\| ≤ 18 | pass |
| T8 | 40 cm @ 0°: dropout (%) | 1 | 0 | 0 | 0 | 0 | ≤ 10 % | pass |
| T8 | 80 cm @ 0°: reading (mm) | 50 | 799 | 12.3 | 777 | 822 | \|mean − 800\| ≤ 26 | pass |
| T8 | 80 cm @ 0°: dropout (%) | 1 | 0 | 0 | 0 | 0 | ≤ 10 % | pass |
| T8 | 5 cm @ 30°: reading (mm) | 49 | 45.49 | 5.72 | 30 | 57 |  | - |
| T8 | 5 cm @ 30°: dropout (%) | 1 | 2 | 0 | 2 | 2 |  | - |
| T8 | 10 cm @ 30°: reading (mm) | 48 | 93.88 | 3.76 | 84 | 102 |  | - |
| T8 | 10 cm @ 30°: dropout (%) | 1 | 4 | 0 | 4 | 4 |  | - |
| T8 | 20 cm @ 30°: reading (mm) | 50 | 189 | 4.28 | 180 | 198 |  | - |
| T8 | 20 cm @ 30°: dropout (%) | 1 | 0 | 0 | 0 | 0 |  | - |
| T8 | 40 cm @ 30°: reading (mm) | 48 | 379 | 6.64 | 366 | 399 |  | - |
| T8 | 40 cm @ 30°: dropout (%) | 1 | 4 | 0 | 4 | 4 |  | - |
| T8 | 80 cm @ 30°: reading (mm) | 49 | 755 | 11.38 | 729 | 774 |  | - |
| T8 | 80 cm @ 30°: dropout (%) | 1 | 2 | 0 | 2 | 2 |  | - |
| T9 | accuracy (%) | 1 | 100 | 0 | 100 | 100 | ≥ 95 % | pass |
| T9 | phrases | 1 | 77 | 0 | 77 | 77 |  | - |
| T10 | stall detected (%) | 3 | 0 | 0 | 0 | 0 | ≥ 90 % | FAIL |
| T10 | time to detect (ms) | 0 | - | 0 | - | - |  | - |
| T10 | runs with contact (%) | 10 | 30 | 48.3 | 0 | 100 |  | - |

**18 checks passed, 5 failed** (33 informative metrics).

## Interpretation

- **T1**: falls 0 ± 0; stop distance after trigger (mm) 1.1 ± 0.18; axle-to-edge margin (mm) 48.61 ± 7.66; peak speed (m/s) 0.16 ± 0. The cliff sensors fired and the robot stopped on the desk in 29/30 runs at full manual speed. The braking distance is how far it rolled after the sensor saw the edge; the margin is how far the wheel axle stayed from the edge.
- **T2**: collisions with tall props per run 1.1 ± 1.45 (**below target**); bumps into low props per run 1.5 ± 1.43; min clearance (mm) 0.97 ± 3.05; area covered (%) 10.3 ± 5.05; distance driven (m) 1.25 ± 0.62; falls 0 ± 0. A collision is one contact episode with a prop taller than 4 mm (paper and the mouse pad are driven over). Props under 3 cm (keyboard, phone, eraser) are below the sonar beam, so the robot finds them by bumping (stall) and marks them on its map: those bumps are expected and counted separately; only collisions with taller props count against the target.
- **T3**: success (%) 35 ± 48.94 (**below target**); time to dock (s) 79.2 ± 24.6; lateral offset (mm) -0.08 ± 4.16; yaw error (°) 1.16 ± 3.49; retries 0.05 ± 0.22. 7/20 docked and charged. Offsets and yaw are over the successful runs; the pogo pads tolerate ±14 mm sideways.
- **T4**: heading error, odometry vs truth (°) -0.96 ± 2.12; real turn minus 360 (°) 1.06 ± 2.46; time (s) 4.12 ± 0.1. The heading error is what the robot's encoders get wrong on a turn on the spot (wheel slip, rounding); the turn error is how far the real spin missed 360°.
- **T5**: distance error (mm) -4.54 ± 0.79; sideways drift (mm) -0.54 ± 1.36; time (s) 2.92 ± 0.06. Positive error = overshoot. MoveExact stops on the encoder count, so the error is mostly braking overshoot and wheel slip.
- **T6**: final position error (mm) 68.34 ± 88.68; final heading error (°) 2.82 ± 31.15; position error per metre driven (mm/m) 58.17 ± 91.34; stalls per run 7.4 ± 6.35. Odometry only (no landmarks): the error grows with distance and jumps when the wheels slip against a low obstacle (each stall). On the real robot the dock re-sets the pose (RELOCALISED) every time it charges.
- **T7**: Sim: success (%) 30 ± 48.3 (**below target**); Sim: time to find (s) 13.33 ± 4.91; Sim: phone detections / frames 0.05 ± 0.08; YOLO: success (%) 0 ± 0 (**below target**); YOLO: phone detections / frames 0 ± 0. Sim found it 3/10 times, YOLO found it 0/10 times. Detections/frames is the share of detector frames during the search that contained the phone: the phone is flat (8 mm), so it is only in view from close and in front.
- **T8**: at 0° the readings were 0.2 mm long on average with 2 % dropouts; at 30° the readings were 17.4 mm short on average with 2.4 % dropouts. Square on, the error is the modelled noise (a few mm, growing with range). Turned 30°, the nearer half of the board is hit first by the beam cone, so the first echo comes from closer than the centre and reads short; 30° is still inside the model's 35° specular limit, so the board still echoes. Past that angle a smooth board reflects the sound away and the sonar sees nothing: the real HC-SR04's main weakness on a desk.
- **T9**: accuracy (%) 100; phrases 77. All 77 phrases parsed correctly (no confusions).
- **T10**: stall detected (%) 0 ± 0 (**below target**); runs with contact (%) 30 ± 48.3. 3/10 runs touched the keyboard; the stall was flagged in 0 of them. Detection compares commanded PWM with encoder speed, so the time is the stall detector's window plus the motor ramp. Stall detection is measured over the runs that touched.
