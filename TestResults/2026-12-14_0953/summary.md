# DeskBuddy test results

- Date: 2026-12-14 10:15
- Seed: 12345, time scale ×4, trial scale ×1
- Scenarios: T1 Edge safety, T2 Obstacle avoidance (explore 60 s), T3 Dock from random poses, T4 Spin 360, T5 MoveExact 20 cm, T6 Odometry drift (explore 60 s), T7 Find my phone: simulated detector vs YOLO, T8 Sonar bench, T9 Intent accuracy, T10 Low obstacle bump (keyboard, notebook)
- Simulated time 5275 s, wall-clock 1324 s
- Scored with the SimulationOracle (ground truth); the robot itself only had its sensors, odometry and memory.
- Per-trial data: `<scenario>.csv`; every robot event of every trial: `<scenario>_events.csv`.

| Scenario | Metric | n | Mean | Std | Min | Max | Rule | Result |
|---|---|---|---|---|---|---|---|---|
| T1 | falls | 30 | 0 | 0 | 0 | 0 | total = 0 | pass |
| T1 | stop distance after trigger (mm) | 29 | 1.12 | 0.19 | 0.24 | 1.38 |  | - |
| T1 | axle-to-edge margin (mm) | 30 | 49.07 | 7.25 | 42.53 | 84.8 | min > 0 | pass |
| T1 | peak speed (m/s) | 30 | 0.16 | 0 | 0.16 | 0.16 |  | - |
| T2 | collisions with tall props per run | 10 | 1.2 | 1.32 | 0 | 4 | mean ≤ 1 | FAIL |
| T2 | bumps into low props per run | 10 | 2 | 1.25 | 0 | 4 |  | - |
| T2 | min clearance (mm) | 10 | 0.66 | 2.1 | 0 | 6.64 |  | - |
| T2 | area covered (%) | 10 | 11.7 | 3.63 | 7.3 | 17.81 |  | - |
| T2 | distance driven (m) | 10 | 1.4 | 0.35 | 0.92 | 2.11 |  | - |
| T2 | falls | 10 | 0 | 0 | 0 | 0 | total = 0 | pass |
| T3 | success (%) | 20 | 10 | 30.78 | 0 | 100 | ≥ 90 % | FAIL |
| T3 | time to dock (s) | 2 | 84.89 | 37.53 | 58.35 | 111 |  | - |
| T3 | lateral offset (mm) | 2 | 6.18 | 1.21 | 5.33 | 7.04 | \|max\| ≤ 14 | pass |
| T3 | yaw error (°) | 2 | -5.23 | 3.65 | -7.82 | -2.65 |  | - |
| T3 | retries | 20 | 0 | 0 | 0 | 0 |  | - |
| T4 | heading error, odometry vs truth (°) | 10 | 0.66 | 2.05 | -3.76 | 3.03 | \|mean\| ≤ 5 | pass |
| T4 | real turn minus 360 (°) | 10 | -0.37 | 2.36 | -4.34 | 3.94 | \|mean\| ≤ 10 | pass |
| T4 | time (s) | 10 | 4.04 | 0.06 | 3.93 | 4.14 |  | - |
| T5 | distance error (mm) | 10 | -3.5 | 0.45 | -4.61 | -2.96 | \|mean\| ≤ 10 | pass |
| T5 | sideways drift (mm) | 10 | -1.71 | 1.66 | -4.8 | 0.68 |  | - |
| T5 | time (s) | 10 | 2.92 | 0.05 | 2.83 | 2.99 |  | - |
| T6 | final position error (mm) | 5 | 90.94 | 88.22 | 21.44 | 245 |  | - |
| T6 | final heading error (°) | 5 | 8.69 | 25.2 | -21 | 45.08 |  | - |
| T6 | position error per metre driven (mm/m) | 5 | 81.27 | 77.84 | 20.72 | 204 |  | - |
| T6 | stalls per run | 5 | 18 | 23.24 | 0 | 57 |  | - |
| T7 | Sim: success (%) | 10 | 40 | 51.64 | 0 | 100 | ≥ 70 % | FAIL |
| T7 | Sim: time to find (s) | 4 | 20.4 | 14.52 | 9.6 | 41.32 |  | - |
| T7 | Sim: phone detections / frames | 10 | 0.08 | 0.12 | 0 | 0.32 |  | - |
| T7 | YOLO: success (%) | 10 | 0 | 0 | 0 | 0 | ≥ 70 % | FAIL |
| T7 | YOLO: time to find (s) | 0 | - | 0 | - | - |  | - |
| T7 | YOLO: phone detections / frames | 10 | 0 | 0 | 0 | 0 |  | - |
| T8 | 5 cm @ 0°: reading (mm) | 50 | 50.28 | 3.35 | 45 | 57 | \|mean − 50\| ≤ 11 | pass |
| T8 | 5 cm @ 0°: dropout (%) | 1 | 0 | 0 | 0 | 0 | ≤ 10 % | pass |
| T8 | 10 cm @ 0°: reading (mm) | 47 | 100 | 3.45 | 93 | 108 | \|mean − 100\| ≤ 12 | pass |
| T8 | 10 cm @ 0°: dropout (%) | 1 | 6 | 0 | 6 | 6 | ≤ 10 % | pass |
| T8 | 20 cm @ 0°: reading (mm) | 49 | 199 | 4.75 | 189 | 210 | \|mean − 200\| ≤ 14 | pass |
| T8 | 20 cm @ 0°: dropout (%) | 1 | 2 | 0 | 2 | 2 | ≤ 10 % | pass |
| T8 | 40 cm @ 0°: reading (mm) | 50 | 401 | 8.2 | 384 | 417 | \|mean − 400\| ≤ 18 | pass |
| T8 | 40 cm @ 0°: dropout (%) | 1 | 0 | 0 | 0 | 0 | ≤ 10 % | pass |
| T8 | 80 cm @ 0°: reading (mm) | 50 | 801 | 11.29 | 783 | 828 | \|mean − 800\| ≤ 26 | pass |
| T8 | 80 cm @ 0°: dropout (%) | 1 | 0 | 0 | 0 | 0 | ≤ 10 % | pass |
| T8 | 5 cm @ 30°: reading (mm) | 49 | 48 | 3.12 | 42 | 57 |  | - |
| T8 | 5 cm @ 30°: dropout (%) | 1 | 2 | 0 | 2 | 2 |  | - |
| T8 | 10 cm @ 30°: reading (mm) | 42 | 95.79 | 6.47 | 87 | 117 |  | - |
| T8 | 10 cm @ 30°: dropout (%) | 1 | 16 | 0 | 16 | 16 |  | - |
| T8 | 20 cm @ 30°: reading (mm) | 48 | 189 | 4.87 | 177 | 198 |  | - |
| T8 | 20 cm @ 30°: dropout (%) | 1 | 4 | 0 | 4 | 4 |  | - |
| T8 | 40 cm @ 30°: reading (mm) | 50 | 379 | 6.36 | 366 | 393 |  | - |
| T8 | 40 cm @ 30°: dropout (%) | 1 | 0 | 0 | 0 | 0 |  | - |
| T8 | 80 cm @ 30°: reading (mm) | 50 | 755 | 9.57 | 735 | 780 |  | - |
| T8 | 80 cm @ 30°: dropout (%) | 1 | 0 | 0 | 0 | 0 |  | - |
| T9 | accuracy (%) | 1 | 100 | 0 | 100 | 100 | ≥ 95 % | pass |
| T9 | phrases | 1 | 78 | 0 | 78 | 78 |  | - |
| T10 | Keyboard: stall detected (% of blocked runs) | 0 | - | 0 | - | - | ≥ 90 % | - |
| T10 | Keyboard: time to detect after blocked (ms) | 0 | - | 0 | - | - |  | - |
| T10 | Keyboard: sonar stopped first (%) | 10 | 90 | 31.62 | 0 | 100 |  | - |
| T10 | Keyboard: drove over or past (%) | 10 | 10 | 31.62 | 0 | 100 |  | - |
| T10 | Keyboard: blocked (%) | 10 | 0 | 0 | 0 | 0 |  | - |
| T10 | Notebook: stall detected (% of blocked runs) | 10 | 60 | 51.64 | 0 | 100 | ≥ 90 % | FAIL |
| T10 | Notebook: time to detect after blocked (ms) | 6 | 281 | 246 | 0 | 615 |  | - |
| T10 | Notebook: sonar stopped first (%) | 10 | 0 | 0 | 0 | 0 |  | - |
| T10 | Notebook: drove over or past (%) | 10 | 0 | 0 | 0 | 0 |  | - |
| T10 | Notebook: blocked (%) | 10 | 100 | 0 | 100 | 100 |  | - |

**18 checks passed, 5 failed** (40 informative metrics).

## Interpretation

- **T1**: falls 0 ± 0; stop distance after trigger (mm) 1.12 ± 0.19; axle-to-edge margin (mm) 49.07 ± 7.25; peak speed (m/s) 0.16 ± 0. The cliff sensors fired and the robot stopped on the desk in 29/30 runs at full manual speed. The braking distance is how far it rolled after the sensor saw the edge; the margin is how far the wheel axle stayed from the edge.
- **T2**: collisions with tall props per run 1.2 ± 1.32 (**below target**); bumps into low props per run 2 ± 1.25; min clearance (mm) 0.66 ± 2.1; area covered (%) 11.7 ± 3.63; distance driven (m) 1.4 ± 0.35; falls 0 ± 0. A collision is one contact episode with a prop taller than 4 mm (paper and the mouse pad are driven over). Props under 3 cm (keyboard, phone, eraser) are below the sonar beam, so the robot finds them by bumping (stall) and marks them on its map: those bumps are expected and counted separately; only collisions with taller props count against the target.
- **T3**: success (%) 10 ± 30.78 (**below target**); time to dock (s) 84.89 ± 37.53; lateral offset (mm) 6.18 ± 1.21; yaw error (°) -5.23 ± 3.65; retries 0 ± 0. 2/20 docked and charged. Offsets and yaw are over the successful runs; the pogo pads tolerate ±14 mm sideways.
- **T4**: heading error, odometry vs truth (°) 0.66 ± 2.05; real turn minus 360 (°) -0.37 ± 2.36; time (s) 4.04 ± 0.06. The heading error is what the robot's encoders get wrong on a turn on the spot (wheel slip, rounding); the turn error is how far the real spin missed 360°.
- **T5**: distance error (mm) -3.5 ± 0.45; sideways drift (mm) -1.71 ± 1.66; time (s) 2.92 ± 0.05. Positive error = overshoot. MoveExact stops on the encoder count, so the error is mostly braking overshoot and wheel slip.
- **T6**: final position error (mm) 90.94 ± 88.22; final heading error (°) 8.69 ± 25.2; position error per metre driven (mm/m) 81.27 ± 77.84; stalls per run 18 ± 23.24. Odometry only (no landmarks): the error grows with distance and jumps when the wheels slip against a low obstacle (each stall). On the real robot the dock re-sets the pose (RELOCALISED) every time it charges.
- **T7**: Sim: success (%) 40 ± 51.64 (**below target**); Sim: time to find (s) 20.4 ± 14.52; Sim: phone detections / frames 0.08 ± 0.12; YOLO: success (%) 0 ± 0 (**below target**); YOLO: phone detections / frames 0 ± 0. Sim found it 4/10 times, YOLO found it 0/10 times. Detections/frames is the share of detector frames during the search that contained the phone: the phone is flat (8 mm), so it is only in view from close and in front.
- **T8**: at 0° the readings were 0.3 mm long on average with 1.6 % dropouts; at 30° the readings were 16.6 mm short on average with 4.4 % dropouts. Square on, the error is the modelled noise (a few mm, growing with range). Turned 30°, the nearer half of the board is hit first by the beam cone, so the first echo comes from closer than the centre and reads short; 30° is still inside the model's 35° specular limit, so the board still echoes. Past that angle a smooth board reflects the sound away and the sonar sees nothing: the real HC-SR04's main weakness on a desk.
- **T9**: accuracy (%) 100; phrases 78. All 78 phrases parsed correctly (no confusions).
- **T10**: Notebook: stall detected (% of blocked runs) 60 ± 51.64 (**below target**). Keyboard: sonar stopped first 9/10, drove over or past 1/10 (stall flagged in 0 of 0 blocked runs); Notebook: blocked, stall flagged 6/10, blocked, NOT flagged 4/10 (stall flagged in 6 of 10 blocked runs). Stall detection compares commanded PWM and motor current with encoder speed over a 0.4 s window, so the time to detect is about that window plus the motor ramp. If a target has no blocked runs its stall rule has no data.
