# DeskBuddy: a desk companion robot, simulated in Unity

DeskBuddy is the software for **PerceptBot D2**, a small two-wheeled desk robot (Arduino Nano, L298N,
2× N20 motors, HC-SR04 sonar, 2S LiPo). It runs as a Unity 6 (URP) simulation of a real desk. The robot
wakes on its charging dock and lives on the desk next to you:
- it explores and maps the desk and never drives off it;
- it docks itself when the battery is low;
- it finds your phone when it rings;
- it keeps you to a focus/break rhythm;
- it does what you type or say.

The simulation is honest about what the robot can know. **The robot's brain only uses simulated sensor
readings, its own wheel odometry and its own memory.** Ground truth (real positions and distances) is used
only by the sensor simulators, the `SimulationOracle` (scoring and tests) and debug gizmos, and every such
access carries a comment saying why.

- Scene: `Assets/DeskBuddy/Scenes/DeskBuddy.unity` (Unity 6000.6.9f1, URP, Input System only).
- Code: `Assets/DeskBuddy/Scripts`, one assembly `DeskBuddy.Runtime` with namespaces per area, plus `DeskBuddy.Editor`.
- Progress log and design decisions per phase: `PROGRESS.md`.

---

## 1. Architecture

The code is split the way the real robot would be. The **firmware** runs on the Arduino Nano at 50 Hz and
owns the motors and the safety reflexes. The **companion app** runs on a laptop or phone and owns the brain,
perception, voice and UI. The only thing between them is the serial link (`IRobotLink`; HC-05 Bluetooth on
the real robot): motor requests go down, telemetry comes up. The firmware can veto any request, and the brain
cannot bypass it.

```mermaid
flowchart TB
  subgraph World["Simulated world (Unity physics, 200 Hz)"]
    Desk["Desk, props, dock + IR beacon"]
    Oracle["SimulationOracle<br/>(ground truth: scoring and tests only)"]
  end

  subgraph Firmware["Robot firmware: Arduino Nano, 50 Hz (Scripts/Firmware, Scripts/Sensors)"]
    Sensors["Sensor models<br/>HC-SR04 sonar · 3× TCRT5000 cliff<br/>TSOP38238 IR · N20 encoders · battery ADC"]
    Veto["SafetyVeto<br/>E-STOP › battery cut-off › cliff › sonar › stall › speed caps"]
    Drive["MotorDriver + DcMotorModel<br/>(L298N + N20, ramps, wheel-speed loop)"]
    Battery["BatteryModel<br/>(2S LiPo, OCV curve, I·R sag, CC/CV)"]
    Sensors --> Veto --> Drive
    Battery --> Veto
  end

  Link{{"IRobotLink: serial / HC-05<br/>MotorRequest ↓   Telemetry ↑"}}

  subgraph App["Companion app: laptop / phone (Scripts/Brain, Behaviours, Navigation, Perception, Voice, UI)"]
    Brain["RobotBrain, 10 Hz<br/>BlackBoard · odometry · re-localise on dock"]
    Arbiter["BehaviourArbiter (subsumption)<br/>E-STOP 100 · SafetyRecover 90 · CriticalBattery 80<br/>UserCommand 70 · Scheduled 60 · LowBattery 50<br/>Autonomous 40 · Idle 0"]
    Nav["Navigation<br/>occupancy grid · cost map · A* · pure pursuit"]
    Memory["RobotMemory (JSON)<br/>map · objects · stats · name"]
    Percep["Perception<br/>Simulated detector / YOLOv8n → ObjectMemory"]
    Cmd["Commands<br/>keyboard · console · voice (Whisper) → IntentParser → CommandRouter"]
    Persona["Personality<br/>mood · presence · focus timer · expression (LED, chirps)"]
    HUD["HUD<br/>status · sensors · camera · minimap · log · captions"]
    Brain --> Arbiter
    Nav --> Brain
    Memory --> Brain
    Percep --> Brain
    Cmd --> Brain
    Persona --> Brain
    Brain --> HUD
  end

  Desk -- "rays, contacts, wheel joints" --> Sensors
  Drive -- "wheel torque" --> Desk
  Firmware <--> Link <--> App
  Desk -- "camera image (RT_RobotCam)" --> Percep
  Oracle -. "metrics only" .-> Tests["ScenarioRunner T1–T10"]
```

Each brain tick (10 Hz):
1. Read the latest telemetry.
2. Update odometry (re-localise if the dock contacts just closed).
3. Read manual drive.
4. Capture any hazard the firmware reported.
5. Let the arbiter pick the highest-priority behaviour that wants control.
6. Scale the result by mood.
7. Send **one** `MotorRequest` down the link.

Every behaviour switch is logged with a reason, e.g. `UserCommand → SafetyRecover: CLIFF_FRONT: backing off, turning -137°, going round`.

---

## 2. Controls

### Control panel (bottom-left)

Everything below is also a button. The panel has a header (robot name, **Hold to talk**, a red **E-STOP**, and a
fold button) and five tabs: **Drive** (dock, come here, explore, turns, spin, short moves, stop), **Buddy** (focus,
break, dance, sleep/wake, battery, what do you see, memory), **Find** (each object, go to centre), **View** (the four
cameras, hide panels, console, help) and **System** (demo, run all tests, detector, mute mic, user away/back, phone
notification, forget/confirm). Hovering a button shows its key and the words to say for it, so the panel teaches
the voice commands. Switch-like buttons light up in the robot's orange while on (asleep, muted, focusing, demo
running, user away). Button presses go through the same command router, priorities and firmware veto as voice
and keys; they show in the event log as `(Panel #n)`. The panel stays when H hides the other panels. The help
overlay (?) lists the same catalogue (`ControlActions`), so the buttons, the help and the voice phrases can't drift apart.

Voice can now do everything the panel does, including app things ("camera 2", "robot view", "hide the panels",
"start the demo", "run the tests", "switch detector", "what can I say"). Said, the E-STOP and presence **set** a
state instead of toggling: "emergency stop" twice stays stopped, "all clear" releases it; "I'm leaving" / "I'm back".

### Hotkeys

| Key | Action |
|---|---|
| **W A S D** / arrows | Manual drive (the firmware's safety veto still applies: you cannot drive it off the desk) |
| **Space** | E-STOP toggle (latches; motion commands are rejected, not queued) |
| **G** | Go to the dock |
| **C** | Come here (to the front spot, facing you) |
| **R** | Spin 360° |
| **E** | Explore |
| **F** | Focus 25 minutes |
| **B** | Take a break |
| **J** | Dance |
| **Z** | Sleep / wake |
| **N** | Simulate a phone notification |
| **U** | Toggle "user present / away" |
| **T** | Switch the object detector: simulated / YOLO |
| **V** (hold) | Push to talk (Whisper speech-to-text) |
| **M** | Microphone mute (privacy mode) |
| **`** (backtick) | Console: type any voice command |
| **1–4** | Cameras: person view, top-down, follow, robot camera |
| **H** | Show / hide the HUD |
| **?** | Help overlay (lists all of this live) |
| **F1** | Scripted demo, about 4 min with captions (F1 again aborts) |
| **F5** | Run all test scenarios |

Menus: **DeskBuddy/Install Robot Software** (idempotent; wires everything into the scene),
**DeskBuddy/Run All Scenarios**, **DeskBuddy/Run Quick Scenarios (20 % trials)**, **DeskBuddy/Forget Everything**,
**DeskBuddy/Reveal Memory File**, **DeskBuddy/Download ML Models** (Whisper, about 425 MB, not in git).

### Phrases (say with V or type with `)

The parser is fuzzy:
- it copes with typos ("fone");
- number words ("three sixty", "a hundred and eighty") and units ("20cm") are understood;
- fillers ("please", "can you") are ignored.

Below 0.6 confidence it says it didn't catch that and suggests the two closest commands.

| Intent | Examples |
|---|---|
| Stop / E-STOP | "stop", "emergency stop" |
| Dock | "go home", "go to your dock", "charge" |
| Come here | "come here", "come to me" |
| Spin / turn | "do a 360", "turn left 45 degrees", "turn around" |
| Move | "forward 20 cm", "back up 5 centimetres" |
| Explore | "explore", "explore for 30 seconds", "explore for 2 minutes" |
| Find / go to | "find my phone", "where is my mug", "go to the mug", "go to the centre", "go to the front" |
| Focus | "focus for 25 minutes", "end focus", "take a break" |
| Fun | "dance", "go to sleep", "wake up" |
| Questions | "how's your battery", "what do you see", "what do you remember" |
| Privacy / memory | "privacy mode", "unmute", "forget everything" (then "confirm" within 15 s), "what's your name" |
| Override | "override …" runs a command during focus mode |

During **focus mode** only stop, E-STOP, end focus, battery, "what do you see", privacy/unmute and "override …"
are accepted. Everything else is politely refused.

---

## 3. How each sensor is simulated, and why

The aim is to give the brain the same **imperfect** data the real parts would, so behaviours that work here
have a chance on the real robot. All noise comes from seeded streams (`SimRandom`, seed 12345), so test runs
repeat exactly.

| Sensor (real part) | Simulation | Why it is modelled this way |
|---|---|---|
| **Sonar** (HC-SR04) | 7 rays (centre + a ring at the ±7.5° beam edge), 60 ms cycle, 2 cm–4 m.<br/>**Specular rule:** a ray only echoes if it meets the surface within 35° of the normal, and the nearest valid echo wins.<br/>Noise is 3 mm + 1 % of range; readings come in 3 mm steps; 2 % dropouts read max range. Median-of-3 filter in firmware. | A real HC-SR04 can't say where in its cone the echo came from, and smooth angled surfaces (a monitor, a turned book) reflect the ping away. These are the main ways it fails on a desk, so they are modelled rather than a perfect raycast. |
| **Cliff** (3× TCRT5000: front-left, front-right at the chassis corners, back) | A downward ray per sensor; "cliff" if no surface within 3 cm. 1 % false positives, so the firmware needs 3 consecutive samples (60 ms) before it believes it. | The debounce is what a real reflective IR sensor needs on a patterned desk. The corner positions mean a sensor reaches the edge before the wheel axle unless the robot meets the edge within about 13° of parallel. |
| **Dock IR** (TSOP38238 on the robot; 2× 38 kHz IR LEDs + ATtiny85 on the dock) | The dock sends a LEFT code and a RIGHT code in two ±60° fans. They overlap only in a ±3° centre band, and a near-field code reaches 10 cm. Strength ∝ cos/d², with a line-of-sight check, 5 % strength noise and 3 % missed codes. Receiver field of view is ±70°. | This is the classic Roomba-style coded-beam dock. The robot can only tell "left of the axis", "right of the axis" or "on the axis", never a distance or a position, so the docking behaviour has to work like a real one: scan → face the beacon → cross to the centre band → approach. |
| **Wheel joints** | Joint friction 0 (Unity's default is 0.05). | PhysX makes joint friction proportional to load, so the default made the wheels need 36 % PWM to start and lock at small steps such as the mouse-pad edge. The gearbox's real losses are already in the motor model. |
| **Wheel encoders** (N20 magnetic encoders) | 360 counts per wheel revolution, quantised, 1 % slip noise. Odometry integrates on a calibrated 86 mm track. | Odometry is the robot's only sense of position. It drifts, and it is badly wrong when a wheel slips against an obstacle. Re-localising on the dock is what keeps it honest, as on a real robot. |
| **Motors** (2× N20 via L298N) | DC-motor torque–speed line (stall torque, no-load speed, L298N voltage drop ≈ 2 V). Current model, 0.6 m/s² ramp, gearbox hold torque, per-wheel speed loop on the encoders. | Speed then depends on battery voltage, the robot really stalls against a fixed object, and stall current can be detected. |
| **Battery** (2S LiPo 500 mAh) | Open-circuit-voltage curve (8.4 V full → 6.4 V cut-off), 0.15 Ω internal resistance (voltage sags under load), coulomb counting, CC/CV charging at 0.5 C with taper. 10 mV ADC noise. In demo mode it drains 45× faster. | Low/critical battery behaviour (30 %, 15 %) and the firmware's cut-off latch then behave like a real pack, including the voltage recovering when the motors stop. |
| **Camera** (ESP32-CAM / phone camera) | `RobotCam` renders 640×480 at 62° vertical FOV, 6.2 cm up. Either the **simulated detector** (in frustum, ≤ 1 m, < 75 % occluded, distance-dependent confidence, 5 % misses) or **YOLOv8n** on the real rendered image (Inference Engine, 5 Hz). | The brain only gets labels, confidences and image boxes, never 3D positions. `ObjectMemory` turns boxes into desk positions using the ground plane and camera calibration, as a real robot would. |
| **Stall** (firmware) | PWM > 40 % while encoder speed < 10 % of expected, or current > 25 % of stall, for 0.4 s → `STALLED`, motors off 0.5 s. While turning on the spot only "too slow" counts: tyre scrub draws high current with the wheels still turning, which gave false stalls. Also: the wheels turn ≥ 4 cm in 1 s while the sonar distance barely changes (slip against something). | This is how the original robot finds things below its sonar (the 8 mm phone, the 2.5 cm keyboard edge). A first stall at a spot goes on the map as a soft mark (avoided, never a wall, since the pose may have drifted); a second stall at the same spot makes it a wall, as does a low object the ToF saw. If those walls leave no route at all, the planner may still cross them. |
| **Dock marker** (printed ArUco 4×4 markers on a 60 mm cube on a 7 cm post on the dock, seen by the robot camera) | Front, left and right faces, 50 mm markers. Detected when the face is within 65° of square-on, fully in frame, ≥ 14 px, not hidden, and the robot isn't turning fast (blur); 5 % misses. Range ± (2 mm + 1 %), bearing ± 0.4°, face yaw ± (1° + 3°/m). | The "indoor GPS". GPS doesn't work indoors and isn't accurate to centimetres anyway; a fiducial marker on the dock gives the robot its position relative to the dock from anywhere it can see it. Fused into odometry with a small Kalman filter, against the pose the robot had when the frame was taken. |

**Add-on sensors** (each can be switched off in `RobotConfig` → `hasLidar` / `hasTof` / `hasGyro`, which gives back
the original robot exactly). They are bolted on without changing any original part: the LiDAR sits on a small plate
on the front top bracket, inside a styled turret (white body-colour shell, orange band, smoked visor at the scan plane, domed cap: lathe meshes in `Models/PerceptBot/Generated`), over the centre of mass and clear of the status LED and the dock marker; the ToF board sits
on the front plate under the sonar; the gyro board sits on the Arduino. They cost what they would cost for real:
+46 g (0.31 → 0.356 kg) and +152 mA from the battery (the LiDAR's motor and laser are most of it), so run time drops.

| Sensor (real part) | Simulation | Why it is modelled this way |
|---|---|---|
| **360° LiDAR** (LDROBOT LD06, ≈ $20) | 360 beams 1° apart at 10 Hz, one plane 87 mm above the desk. Noise 5 mm + 1 %; 3 % dropouts (dark or shiny surfaces); no return if the beam meets a surface more than 80° off its normal. | Gives the robot what the sonar can't: everything around it at once, not a 15° cone straight ahead. The brain marks free space along each beam and the obstacle at its end, so the map fills in while it drives. The plane is high, so it sees mugs, books, the laptop and the monitor but not the phone or the keyboard. |
| **Front multizone ToF** (ST VL53L5CX, 8×8 zones, ≈ $15) | 64 rays over 45° × 45°, 15 Hz, tilted 22° down from 18 mm up. Noise 1.5 mm + 1 %. The firmware compares each zone with where its ray would meet the desk: shorter and > 6 mm up (plus 0.6° of allowance for the nose dipping, measured while driving) is a low object; much longer or nothing is a drop-off. Each zone is averaged over 3 frames and needs a neighbouring zone to agree. The brain maps a drop-off as a desk edge only when the same spot shows one again ≥ 0.3 s later and the body is level; these edges are dropped at the next session (a real edge is seen again from 20 cm away). | It sees the things that are too low for the sonar and the LiDAR (the 8 mm phone and notebook, the keyboard) and the desk edge 15–20 cm before the cliff sensors would. The averaging and neighbour rule are what let it tell an 8 mm notebook (stop) from a 3 mm mouse pad (drive on). |
| **IMU** (MPU-6050: z gyro + accelerometer, ≈ $3) | Gyro: the chassis yaw rate averaged over each 20 ms firmware tick, plus 0.035 °/s noise and a 0.03 °/s bias left after start-up calibration that wanders slowly. Integrated in the firmware; odometry takes its turn from the gyro and its distance from the wheels. Accelerometer: gravity plus the body's acceleration in the robot frame, 0.003 g noise; the firmware low-passes it (0.15 s) into the body's tilt. | Wheel slip against an obstacle made odometry think the robot had turned (T6: up to 45° off). A gyro isn't fooled by that. The tilt lets the ToF judge each frame against the real desk plane and skip frames while a wheel rides over something; without it a nose-up body mapped false desk edges mid-desk. |

---

## 4. Behaviour priorities and the veto rules

### Firmware veto (`SafetyVeto`, in the Arduino, applied to every request in this order)

1. **E-STOP**: everything stops (latching).
2. **Battery cut-off** (< 6.4 V): everything stops until charged.
3. **Front cliff** (L or R): brake at once, then the firmware itself reverses 3 cm. **Forward stays locked until
   the robot has turned 45° away** (holding W into the edge just produces `FORWARD_LOCKED` events).
4. **Back cliff**: reversing is blocked.
5. **Sonar** < 6 cm: forward blocked; < 12 cm: forward capped at 5 cm/s. Ignored on the final dock approach, where the dock wall *is* the target.
   With the add-ons, the nearest of: the sonar, any LiDAR return in the robot's path (its width + 1 cm), and any
   low object the ToF sees in the path feeds this same rule. A desk edge the ToF sees ahead only slows the robot
   (the cliff sensors still make the stop). Near the dock (strong IR beam) only the sonar counts, as before.
6. **Stall**: motors off for 0.5 s and the brain is told.
7. **Speed caps by mode**: Normal 15 cm/s, Careful 8 cm/s, DockFinal 4 cm/s.
8. **Link watchdog**: no request for 0.5 s → stop.

### Brain behaviours (subsumption arbiter: highest priority that wants control wins)

| Priority | Behaviour | Wants control when |
|---|---|---|
| 100 | EStop | E-STOP is latched |
| 90 | SafetyRecover | the firmware reported a cliff, sonar block or stall: back off, turn 90–150° away from the hazard side, short go-around (flips direction if it keeps happening) |
| 80 | CriticalBattery | battery < 15 %: cancels everything and docks |
| 70 | UserCommand | a command from you (keyboard, console, voice) |
| 60 | Scheduled | the robot's own routines: focus-rest, break reminder, greeting, phone alert |
| 50 | LowBattery | battery < 30 %: docks after the current command |
| 40 | Autonomous | utility AI every 5 s: nap (tired, or you've been away 5 min), seek attention (lonely), explore (curious) |
| 0 | Idle | small fidgets; nothing while asleep or on the dock |

Commands go through the `CommandRouter`:
- stop always wins;
- a new motion command pre-empts or queues behind the current one;
- information commands run at once.

Each command's life (Accepted, Active, Completed/Failed/Rejected/Cancelled) is shown in the HUD and the event log.

---

## 5. Tests: how to run them and where the results go

### Unit tests (EditMode)
`Window → General → Test Runner → EditMode → Run All`: **131 tests, all passing**.

| Area | Tests |
|---|---|
| IntentParser | 87 (78-phrase labelled set with typos, number words and a Whisper mishearing, plus normaliser edge cases) |
| BatteryModel | curve, drain, cut-off, charging, taper |
| MedianFilter | spike rejection, step response, reset |
| Odometry | straight line, pure rotation, turn direction |
| SafetyVeto | a 15-row table plus E-STOP, the cliff reverse/forward-lock sequence, manual W into an edge |
| AStarPlanner + CostMap | open grid, detour, walled-off goal (no path), goal inside an obstacle, keep-outs |
| BehaviourArbiter | priority, pre-emption and hand-back, stable order, nothing wanting control |
| MoodModel, FocusTimer | mood rules, focus → break → end, held break |

### Scenario tests (Play mode)
Press **F5** in Play mode, or use the menu **DeskBuddy/Run All Scenarios** (it enters Play by itself). For a
5-minute check, use **DeskBuddy/Run Quick Scenarios (20 % trials)**. The PlayMode Test Runner tab also runs
a quick T1/T5/T9 suite (`Tests/PlayMode/ScenarioSmokeTests.cs`).

How a run is set up:
- **Seed:** fixed at 12345 (each scenario has its own stream).
- **Speed:** time scale ×4.
- **Fresh robot:** every scenario starts with an empty map.
- **Memory:** your robot's memory file is backed up and restored afterwards, so tests don't change what it knows.
- **Random layouts:** `RandomDesk` shuffles the mug, phone, books (+ laptop), paper ball, pen cup and
  plant into valid places from the seed. Valid means on the desk, clear of the fixed props, the dock lane and
  each other.

| ID | Scenario | Trials | Metrics |
|---|---|---|---|
| T1 | Hold W at the edge from random poses (full manual speed) | 30 | falls (must be 0), braking distance after the cliff trigger, axle-to-edge margin |
| T2 | Explore 60 s on random layouts | 10 | collisions (tall props vs expected low-prop bumps), min clearance, area covered, distance |
| T3 | Dock from random poses | 20 | success %, time, lateral mm, yaw °, retries |
| T4 | Spin 360 | 10 | odometry vs true heading error, real turn vs 360 |
| T5 | MoveExact 20 cm | 10 | distance error mm, sideways drift |
| T6 | Odometry drift, explore 60 s | 5 | final position error mm, heading error °, error per metre, stalls |
| T7 | Find my phone, simulated detector vs YOLO, same layouts | 10 + 10 | success %, time, phone detections per frame |
| T8 | Sonar bench: 5/10/20/40/80 cm, board at 0° and 30° | 50 readings each | mean, std, dropout % |
| T9 | Intent accuracy on the phrase set | 1 | accuracy %, confusion list |
| T10 | Drive into the keyboard | 10 | contact %, stall detected %, time to detect (ms) |
| T11 | Everyday commands from the dock: "come here" and "find the keyboard", fixed layout, a new session on the robot's own map each trial (empty for the first) | 5 + 5 | success % (≥ 80), mean time of successes (≤ 25 s / ≤ 45 s), stalls and cliff stops per trial; 90 s per trial |

**Results go to** `TestResults/<yyyy-MM-dd_HHmm>/`:
- `<scenario>.csv`: one row per trial;
- `<scenario>_events.csv`: every robot event of every trial, for replaying a failure;
- `summary.md`: a table of metric, n, mean, std, min, max, rule, pass/fail, plus an interpretation written from the numbers.

The pass rules (e.g. T3 ≥ 90 %, T5 |mean| ≤ 10 mm) were set **before** the runs and were not tuned to pass.

### Latest full run

`TestResults/2026-12-14_0910/summary.md` (all ten scenarios at the spec's trial counts, 5039 s simulated):

| ID | Result | Verdict |
|---|---|---|
| T1 edge safety | **0 falls in 30** runs holding W at full speed; the wheel axle stayed 42–86 mm (mean 49) from the edge | **pass** |
| T2 explore 60 s | 0 falls; 1.1 collisions with tall props per run, 1.5 bumps into low props; but only 10 % of the desk covered (1.25 m driven) | fail (target ≤ 1 collision) |
| T3 docking | 7/20 docked (35 %), each within ±6 mm and ±7° of the contacts; the rest timed out at 120 s | fail (target ≥ 90 %) |
| T4 spin 360 | odometry vs truth −1.0 ± 2.1°; real turn 361 ± 2.5° | **pass** |
| T5 move 20 cm | −4.5 ± 0.8 mm | **pass** |
| T6 odometry drift | 68 mm mean final error (13–226 mm), worst after many stalls | informative |
| T7 find my phone | simulated detector 3/10 (10–19 s when found); YOLO 0/10 | fail (target ≥ 70 %) |
| T8 sonar | square on within 1 mm of truth on average from 5 to 80 cm, about 2 % dropouts; turned 30°: 5–45 mm short | **pass** |
| T9 intent | 77/77 phrases | **pass** |
| T10 keyboard bump | the sonar caught the keyboard's raised back edge first in 7/10, so there was no real bump to detect | fail (see PROGRESS) |

**Voice:** `TestResults/voice_check/`: 20 spoken commands (macOS `say`) through Whisper-tiny and the parser,
**18/20 right**, about 1 s each. "end focus" heard as "and focus" is now handled; "go to sleep" heard as
"Coaches League" was safely rejected.

**What the failures say.** The robot is safe: no falls in any scenario. Its weak point is **low, flat props**
(the 8 mm phone and the monitor's 8 mm stand base, with only 6 mm of body clearance; the eraser was removed from the desk on 2026-12-14). It wedges or high-centres on them, the wheels
slip, odometry drifts, and docking and searching suffer. A face-down phone is also not what YOLO's COCO
training images look like. `PROGRESS.md` (Phase 8) lists the evidence and the recommended fixes: a firmware
"no progress" check, escalation in SafetyRecover, decaying stale stall marks, and bumpers + a gyro on the
real robot.

### Check by eye
- **F1 demo**: steps 4–5 (cliff stop at the right edge, then `FORWARD_LOCKED` while W is held) and step 10
  (low battery → dock → charging). These were changed after the last full demo run.
- **F5** or **Run Quick Scenarios** for the new two-target T10 (keyboard + the 1.8 cm notebook), and the
  PlayMode Test Runner suite. Keep the Unity window visible: macOS pauses Play mode when it is hidden.
- **V with a real microphone** (macOS asks for permission the first time).
- **DeskBuddy/Forget Everything** before a viva demo, so old drifted map marks don't block routes.

---

## 6. Simulation vs hardware

### The real PerceptBot D2 bill of materials (what exists today)

| Part | Real | In the simulation |
|---|---|---|
| Arduino Nano | ATmega328P, 16 MHz | `FirmwareLoop` at 50 Hz: veto, motor control, sensor filtering, telemetry |
| L298N dual H-bridge | ≈ 2 V drop (bipolar), PWM | `DcMotorModel` subtracts the drop from battery voltage; PWM fraction in, torque out |
| 2× N20 gear motors | 6 V, about 100 rpm, 32 mm wheels | Torque–speed line on ArticulationBody drives; gearbox hold torque |
| HC-SR04 sonar | 2 cm–4 m, ±7.5° beam | 7-ray cone with the specular rule, noise, steps, dropouts |
| 2S LiPo | 7.4 V nominal, 500 mAh | OCV curve, internal resistance, coulomb counting, cut-off |

### Proposed additions (all modelled here, so their value can be shown before buying them)

| Addition | Why | Sim |
|---|---|---|
| **3× TCRT5000** cliff sensors (front-left, front-right, back) | Not falling off the desk is the first job; sonar can't see an edge | `CliffSensor` |
| **TSOP38238** IR receiver | Finding the dock without knowing where it is | `IRBeaconReceiver` |
| **N20 magnetic encoders** (hall, 7 PPR × gearbox) | Odometry, closed-loop speed, stall detection | `WheelEncoder`, `Odometry`, `StallDetector` |
| **WS2812** RGB LED | Status at a glance: charging, listening, focus, warnings | `ExpressionController` + StatusLED dome |
| **Piezo buzzer** | Chirps: happy, confused, alert, sleepy | `ChirpSynth` |
| **HC-05** Bluetooth | The firmware ↔ app link | `IRobotLink` boundary (in-process in the sim) |
| **ESP32-CAM** or a phone camera | "Find my phone", "what do you see" | `RobotCam` + simulated detector / YOLOv8n |
| **Dock**: 2× 38 kHz IR LEDs (LEFT/RIGHT codes) + **ATtiny85** + pogo pins | Self-charging with a beam it can home on | `DockBeacon`, `DockStation`, charge pads on the robot |

---

## 7. Limitations and sim-to-real gaps

- **Low, flat objects are the hardest thing on a desk.**
  - The phone (8 mm, face down) and the keyboard edge are below or at the edge of the sonar beam, and the
    robot's body clearance is only 6 mm.
  - The robot learns about them by stalling. Once the camera has seen them, it keeps out of their way, but
    only on planned paths.
  - Spinning in place (dock scans) next to the phone or a mug handle can still jam it, because the sonar only
    looks forward.
  - The camera gives a position but not which way a long object lies, so the planner treats an object's
    short side as certain (a wall) and its long side as "possible" (avoided unless there is no other way).
  - A real robot needs **bumper switches**; the add-on **IMU** (MPU-6050) is now modelled and fixes most of the
    heading drift.
- **Odometry drifts, badly when a wheel slips.**
  - Without the add-on gyro, a stall with the wheels spinning turns the pose estimate while the robot stays
    still. T6 measures this.
  - The dock re-localises the robot each time it charges. Between dockings, a stale saved map can wall off
    routes; **DeskBuddy/Forget Everything** resets it.
- **Braking is near-instant in the sim** (about 1 mm after the cliff trigger in T1). A real N20 robot coasts a
  few mm, and the 60 ms cliff debounce costs about 9 mm at full speed. The ~49 mm axle margin in T1 leaves room
  for that, but it should be re-measured on hardware.
- **One environment change made for the physics, not the robot.** The mouse pad was a sharp-cornered 3 mm
  box; its edge is now bevelled over 6 mm (about 27°), as real foam pads are. The 4 mm front skid used to
  wedge on the sharp corner, which no real pad would cause. Undocking also needed retries (`UndockBehaviour`
  nudges forward 1 cm and backs off again, up to 5 times) because the robot sometimes stalls on the dock rails.
- **Physics is cleaner than reality.**
  - Friction is uniform, the desk is perfectly flat, and there's no cable drag, dust on the cliff sensors or
    sunlight on the IR receiver.
  - Real TCRT5000s give false cliffs on dark or glossy desks; real TSOPs saturate in sunlight.
- **The camera image is a render.**
  - YOLO on rendered props is not YOLO on a real webcam image. YOLOv8n never labelled the rendered face-down
    phone "cell phone" (T7), so the simulated detector is the default.
  - The simulated detector's confidences are a model, not data.
  - Box-to-position estimates are weakest for long objects seen at an angle (the keyboard can be about 20 cm
    off along its length).
- **The link is in-process.** A real HC-05 adds 20–50 ms latency and drops packets; the firmware's 0.5 s watchdog is there for that.
- **Speech** runs Whisper-tiny locally. In the editor in the background it is slow (frame-throttled); real
  latency needs the game view focused or a build.
- **TextMeshPro is not used.** Its Essential Resources would need importing outside `Assets/DeskBuddy`, so the HUD uses uGUI `Text`.

---

## 8. Ethics and privacy

- **Microphone:** push-to-talk only (hold V), never always-listening.
  - Audio stays in memory, is transcribed on the device (Whisper runs locally, no cloud) and is thrown away.
  - **M** is a hard mute (privacy mode): the mic is closed, any recording in progress is cut, and the LED
    double-blinks purple so you can see it.
- **Camera:** frames are used for object detection on the device and never stored or sent anywhere.
- **Phone notifications:** the robot only learns "a notification arrived", never who from or what it says.
  In focus mode it doesn't even move; it just pulses amber.
- **Memory:**
  - It holds only the desk map, object names and positions, simple stats and the robot's name, in a local
    JSON file (`DeskBuddy/Reveal Memory File`).
  - "Forget everything" (with a spoken or typed confirmation) deletes it.
  - The test runner backs it up and restores it, so testing never changes it.
- **Presence and nudges:** the presence model is "did you press a key or talk recently", not face tracking.
  - Attention-seeking is capped (once per 3 minutes, and never during focus).
  - The robot is designed to *protect* focus time, not compete with it.
- **Safety:** the cliff and stall reflexes live in the firmware, below the brain. No command, mood or bug in
  the app can override them, and manual drive goes through the same veto.
- **Honest simulation:** the robot's code is not allowed to read ground truth. Test metrics are scored by a
  separate oracle, so the numbers describe what the robot could really do with its sensors.

---

## 9. Credits

Full list with licences: `Assets/DeskBuddy/ThirdParty/CREDITS.md`.

| Asset | Source | Licence |
|---|---|---|
| Textures: wood, plaster, floor, fabric, paper, metal | ambientCG (Lennart Demes) | CC0 |
| Whisper-tiny (speech-to-text) | OpenAI, Unity Inference Engine export (huggingface.co/unity/inference-engine-whisper-tiny) | Apache-2.0 |
| YOLOv8n (object detection) | Ultralytics, Unity Inference Engine export (huggingface.co/unity/inference-engine-yolo) | GPL-3.0 |
| Unity packages: URP, Input System, Inference Engine 2.6, ProBuilder, uGUI, Test Framework | Unity Technologies | Unity Companion Licence |

Everything else (robot model, desk scene, procedural textures, chirps, all code) was made for this project.


## The "brain" fixes (2026-12-14)

"Find the plant" took over 5 minutes and "come here" about 50 s. Every cause was a decision-layer bug, not a
lack of intelligence, so the fix is the standard robot-navigation recipe (as in ROS 2 Nav2) rather than a
neural network or an LLM:

| Problem seen | Cause | Fix |
|---|---|---|
| Drove the wrong way after seeing the plant | Position worked out from the pose *now*, not when the frame was taken | Detections use the capture pose |
| Two minutes at a wall | A safety stop restarted the whole task (new route, fresh timers) | Tasks resume the step they were on |
| Same blocked route again and again | No memory of where it got stuck | "Stuck spots" avoided for the rest of the command |
| Drove onto the monitor stand and stuck | Monitor placed from cut-off views (the box bottom was desk under the panel's overhang) and from sonar echoes off the plant behind it; one bad sighting moved it | Stand-mounted objects only from whole views; sonar must agree with an independent range; an object moves only after 3 agreeing sightings over 1 s; the stand is a keep-out |
| Recovery reversed back into what it had just hit | "Try the other way" alternation also flipped a known direction | Alternates only when jammed turning on the spot |
| 10 s "wobble" after finding | Six precise turns, each settling | Quick timed twist (about 2 s) |
| Wiggled "Found!" after failing to arrive | Failure treated as success | Retry from another side, then say where it is |

Desk changes: the eraser is gone; the phone is at the front left, between the keyboard and the notebook;
"come here" now goes to the middle of the desk (0, 0) and faces the user. The robot's memory file is
migrated once (format 4): a remembered monitor from older versions is dropped and re-learnt.

T11 (`TestResults/2026-12-14_2000/`): come here 5/5, mean 10.0 s; find keyboard 5/5, mean 25.9 s; 0.1
stalls per trial; all four checks pass. The come-here goal moved from (0, -0.12) to (0, 0), so its numbers
are not strictly comparable with earlier runs.
