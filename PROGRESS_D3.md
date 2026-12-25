# PerceptBot D3: progress log

Spec: `docs/PERCEPTBOT_D3_SPEC.md`. Branch `d3`. One commit per phase (`feat(d3-pNN): ...`).
DESKBUDDY history (phases 0–9 and the add-ons that followed) is in `PROGRESS.md`.

| Phase | Title | Status |
|---|---|---|
| P0 | Audit, branch, scaffolding | done |
| P1 | Robot swap + dock v2 | done |
| P2 | Hardware simulation | done (untested items listed) |
| P3 | Firmware + safety v2 + watchdog + UART codec | done (compile-checked; tests pending) |
| P4 | Motion + attention + docking v2 + primitives | done (compile-checked; tests pending) |
| P5 | Face + expressions + clips + Expression Studio | done (compile-checked; tests pending) |
| P6 | World updates + PBP v1 + Unity bridge + Offline mode | done (compile-checked; tests pending) |
| P7 | Brain skeleton | done (brain tests run; Unity link pending) |
| P8 | Voice pipeline | done (unit tests run; live voice pending) |
| P9 | LLM + persona + tools + memory + emotion tags | done (unit tests run; golden convos need Ollama) |
| P10 | Vision + photos + webcam mode | done (unit tests run; live vision pending) |
| P11 | Companion layer + games + comfort + notifications | done (unit tests run; live pending) |
| P12 | Control panel v2 + web dashboard | done (compile + brain tests; screenshots/fps pending Play) |
| P13 | Training pipelines | done (pipelines + data builders; training runs pending) |
| P14 | Testing + evals + report pack | |
| P15 | Demo Director v2 + runbook + docs + project skills | |
| P16 | Real-robot bring-up kit | |

---

## P0: Audit, branch, scaffolding (done)

### Environment found
- Unity 6000.6.9f1, URP 17.6, Input System only, domain reload off, physics 200 Hz (fixed step 0.005 s).
- Apple **M1, 8 GB RAM**, 54 GB free disk. Homebrew, `uv` 0.13, Python 3.12/3.13 (no 3.11 yet: `uv python install 3.11`
  in `make setup`), **no Ollama yet** (installed in P7/P9 from the spec's list).
- MCP for Unity 10.3 runs as an HTTP server on `127.0.0.1:8080`. Its tools did not load into the Claude Code session, so
  the build drives the editor through the same server with a small JSON-RPC client (no difference in capability).
- The dashboard therefore moves to **:8081** (ADR 009).
- The user's uncommitted DESKBUDDY add-on work (ToF, gyro, LiDAR turret, ArUco marker docking, control panel, T11,
  test results) was committed on `d3` as a baseline snapshot (`31d8a0d`) before any D3 change.

### Inputs (spec 2.1)
- `Assets/DeskBuddy/Models/PerceptBotD3/PerceptBot_D3.fbx`: imported from `~/Downloads/PerceptBot_D3_revC.zip`.
  `Editor/PerceptBotD3Importer.cs` applies the 5.1 settings (Convert Units, scale 1, Read/Write, no colliders, no
  rig/animation) and extracted 21 materials to `Materials/D3/`.
- `CAD/PerceptBot_D3/`: STEP, README, blueprint PDF, renders, STL, .blend/.glb/.obj, CadQuery source (read-only).
- **Import verified (5.2):** renderer bounds 0.1224 (x) × 0.1227 (y) × 0.1080 (z) m; all 72 transforms have zero local
  rotation and unit scale; `Neck_Pan` at (0, 0.0627, 0.026), `Head_Tilt` at (0, 0.0862, 0.036) (local (0, 0.0235,
  0.010)); sprockets at (±0.050, 0.016, ±0.036). Mount positions in 4.2 match the part meshes (e.g. `Camera_Lens` centre
  (0, 0.1152, 0.0514) = Head_Tilt + Mount_Camera; cliff chips' bottom faces at y 0.0054; OLED front face z 0.0524 and
  cover-glass back z 0.05235 bracket the FaceDisplay quad at 0.05232).

### Inventory: reuse / upgrade / legacy (ADR 008)
| Area | Existing (DESKBUDDY) | D3 plan |
|---|---|---|
| Core | `EventBus`, `SimClock`, `SimRandom`, `Pose2D`, `MotorRequest`, `DriveMode`, `IRobotLink`, `Telemetry`, `SafetyFlags`, configs, `DeskBuddyBootstrap`, `ConfiguredBehaviour` | **Reuse.** `Telemetry` gains D3 fields (neck, touch, IMU, ToF frame, IR, 4 cliffs). New `HardwareConfig_D3`. |
| Firmware | `FirmwareLoop` (50 Hz), `SafetyVeto`, `MotorDriver`, `DcMotorModel`, `WheelEncoder`, `BatteryModel`, `StallDetector`, `SlipDetector`, `TofInterpreter`, `ForwardClearance` | **Upgrade:** 200 Hz, track drive (4 wheel links/side), servo controller, SafetyVeto v2 (10 rules, watchdog), battery 2S1P 3500 mAh, UART codec. `TofInterpreter`'s floor model is the basis of the 6.4 delta model. |
| Sensors | `SonarHCSR04`, `CliffSensor`, `IRBeaconReceiver`, `TofVL53L5CX`, `GyroMPU6050`, `LidarLD06`, filters | **Legacy** for sonar, IR beacon, LiDAR (D2 scene). **Upgrade** ToF → `Hardware/ToF8x8`, cliff → VL6180X ×4, gyro → ICM-42688 IMU. New IR proximity, touch, mics/DoA, camera, OLED, LEDs, speaker, thermal. |
| Brain (C#) | `RobotBrain` 10 Hz, `BlackBoard`, `BehaviourArbiter`, `MapBuilder`, `ObjectMemory`, localisation | **Reuse** as the motion stack's Offline mode; arbiter gains a `BrainAction` layer. |
| Behaviours | E-STOP, SafetyRecover, BatteryDock, UserCommand, Autonomous, Idle; tasks (spin, move, dock, undock, explore, find, come here, dance, sleep, charging…) | **Reuse** (Offline mode). Dock task → fiducial docking v2 (8.6), reusing the ArUco `MarkerDetector` / `MarkerLocaliser` work. |
| Navigation | `OccupancyGrid`, `CostMap`, `AStarPlanner`, `PathFollower`, `FrontierPicker`, `Odometry`, `MarkerLocaliser`, `NamedPlaces` | **Upgrade**: ToF zone rays into the grid, IMU fusion, radius 0.065 / edge margin 0.05 / lookahead 0.06. |
| Perception | `SimulatedDetector`, `YoloDetector`, `DetectableObject`, `PerceptionSystem`, `MarkerDetector` | **Reuse**; marker detector re-targeted to the AprilTag on Dock_D3 and the head camera. |
| Commands | `IntentParser`, `IntentPhrases`, `TextNormaliser`, `CommandRouter`, keyboard/manual sources | **Reuse**; patterns ported to the Python fast path; key map moves to Appendix B (neck on I/J/K/L, dance on Q). |
| Personality | `MoodModel`, `PresenceModel`, `FocusTimer`, `ExpressionController`, `ChirpSynth` | **Reuse** mood/presence/focus; `ExpressionController` → LED device + FX engine; `ChirpSynth` gets more sounds. |
| Voice | `WhisperSpeechToText` (Inference Engine), `MicrophoneCapture`, `VoiceController` | **Legacy/optional** in Unity; the brain owns voice in D3. Kept as the Offline typed/voice fallback. |
| UI | uGUI HUD panels, `ControlPanel`, `ConsolePanel`, `CameraSwitcher`, `FollowCam` | **Keep** as Offline HUD until P12; new UI Toolkit control panel replaces it. Cameras retargeted to D3; FaceCam added. |
| World | `SimulationOracle`, `DockStation`, `DockBeacon`, `PhoneNotifier` | **Reuse** Oracle/DockStation; `DockBeacon` disabled (legacy); new `RoomEnvironment`, avatar, ToyCube. |
| Testing | `ScenarioRunner`, T1–T11, `DemoDirector`, `RandomDesk`, `FallDetector`, `TrialLogger`, CSV/metrics | **Upgrade** to D3 sensors; add T12–T22; Demo Director v2. |
| Editor | `DeskBuddySceneBuilder*`, `DeskBuddySoftwareInstaller*`, materials/geo/texture tools | **Reuse** for the D2 legacy path; new `D3RobotBuilder` / `D3DockBuilder` editor tools for D3. |

### Done
- Branch `d3`; baseline snapshot commit.
- Folders `Brain/`, `Protocol/{schemas,examples}`, `docs/{adr,screenshots,hardware,expressions}`, `Firmware/rp2040`,
  `.claude/skills`.
- `docs/PERCEPTBOT_D3_SPEC.md` (repo copy of the spec), `CLAUDE.md`, ADRs 001–009, root `Makefile` skeleton,
  `.gitignore` rules for `Brain/data`, `Brain/models`, venvs and caches.

### Decisions
- ADR 008: upgrade the DESKBUDDY C# stack in place (it becomes the motion stack + Offline mode).
- ADR 009: dashboard on :8081.

### How to test
- Unity compiles with no errors (checked via the console); nothing in Play behaviour changed in P0.

## P1: Robot swap + dock v2 (done)

**Menus:** `DeskBuddy/D3/Build D3 Robot`, `Build D3 Dock`, `Upgrade D3 Materials`, `Swap Scene To D3` (one shot: keeps the
D2 scene as `DeskBuddy_D2_Legacy.unity`, builds dock + robot, FaceCam, installs the software in D3 mode and saves),
`Reset D3 Config Values`. `DeskBuddy/Install Robot Software` now works in both scenes and picks the mode from the robot
root's name (`PerceptBot_D3` → Config/D3, `PerceptBot` → Config).

**Built:**
- `Prefabs/PerceptBotD3.prefab`: one ArticulationBody tree. Root 0.380 kg, CoM (0, 0.031, 0.004), inertia of a
  0.10 × 0.055 × 0.10 box. Per track: 4 revolute links (rear sprocket = encoder side, front sprocket, two road wheels
  at z ±0.012), 4 g each. Neck_Pan about Y (±90°) and Head_Tilt about X (−20…+30°), stiffness 2000, damping 40,
  force limit 0.08 N·m. Compound hull box + one box per track cover (the CAD covers are boxy). All 4.2 mounts and
  touch-zone triggers. RobotCam on Mount_Camera (48.8° vertical on a 4:3 RT = 62.2° horizontal). Two 4000 K
  headlight spots (off), 8 LED pixel quads plus one bar glow light (spec allows it). Layer Robot, tag Robot.
- Face: `OledDisplay` (128×64 frame buffer → `RT_Face` R8, point filtered) shown by `FaceDisplay` (`DeskBuddy/OledFace`
  shader: lit pixels, faint pixel gaps, HDR emission) just in front of the OLED panel, under the smoked glass. Test
  pattern until the face engine (P5) draws.
- Belts: `DeskBuddy/TrackTread` shader (procedural tread from arc length around the belt loop, scrolled by
  `TrackVisuals` from the sprocket angle).
- `Prefabs/Dock_D3.prefab` at (0.56, 0.75, 0.22), approach +Z (scene object still `Environment/Dock`):
  - plate 140 × 90 × 4 mm with a 12° ramp;
  - 6 mm rails 4 mm high (they guide the wheels and pass under the track covers, which are 9.2 mm up), with 30° flares;
  - copper pads at (±0.008, 0.004, 0.047) and a 6 mm back wall at z 0.057, 67 mm high (the head is 3.5 mm in front
    of it when docked);
  - **AprilTag 36h11 id 0**, 30 mm, centred 45 mm up. The pattern was generated with OpenCV's DICT_APRILTAG_36h11
    and checked to decode as id 0 with pupil-apriltags (my remembered bit order was wrong, so this check was needed);
  - charge LED, DockTrigger, DockStation; no IR beacon.
- D3 config set `Config/D3/*_D3.asset` (copied from the D2 assets once, then D3 values; never overwritten on rebuild)
  + `HardwareConfig_D3.asset` (all section 4 / Appendix A numbers in one ScriptableObject).
- Runtime: `Hardware/ServoModel` (trapezoid with a discrete braking curve, 1° dead band, 0.5° PWM steps, hard
  limits, stall flag; exposes the commanded angle only), `NeckServos` (device, writes the joint drives),
  `Firmware/ServoController` (soft limits, rate limit, PoseGuard table) + `NeckFirmware` (the only path to the servos;
  holds on E-STOP), `NeckKeyboardSource` (I/K tilt, J/L pan, O centre). `IgnoreSelfCollision`, `FaceCam` (key 5).
- FirmwareLoop: per-side track link arrays (`DcMotorModel` spreads the motor torque over a side's links; the encoder
  reads their mean angle = the belt position) and a 4th cliff sensor (rear-left || rear-right = rear cliff).
- `DockBehaviour.Blind`: robots without an IR receiver (`RobotConfig.hasIrReceiver = false`) dock on their pose
  estimate: planned trip to the approach point, then a straight run steering at the docked pose; DockFinal from the
  ramp (the existing veto already skips the forward block in DockFinal); stall or overshoot → back off, ≤ 3 retries.

**Measured (Play, D3 scene):**
- Sits on the dock with no jitter (pose constant to 0.1 mm for 5 s).
- Charges on the contacts (`charging=True` at 50 %).
- Reverses off the dock at 0.15 m/s with all 8 links within 7 %.
- Turns on the spot at 1.2 rad/s for a 1.6 rad/s command on open desk. That gives a skid-steer effective width of
  0.16 m = 1.6 × the track spacing; `effectiveTrackWidth` is set to 0.16.
- Neck: a request of 120°/45° is clamped to 88°/29°. Signs checked: + pan looks right, + tilt looks up.
- Desk edge: driving at the front edge, FL/FR saw it, the firmware reversed 15 mm and locked forward
  (`ForwardLocked`); no fall.
- Monitor stand ahead → `SonarBlock` (the D2 ToF clearance) at 9 cm.
- Docking from honest driving: 2 of 3 runs docked first time (9.9 s). The misses had 9–24 mm of lateral error that
  odometry can't see, and the wheel caught a flare. A teleported (kidnapped) robot can't dock blind, as expected.
  P4's AprilTag docking fixes both.
- 60 s Play run: no errors or warnings from project code.
- Tests: EditMode 213/213 (6 new `D3NeckTests`). PlayMode T1 (no falls), T5 (MoveExact), T9 all pass on D3.
- Legacy scene: drives, IR-docks and charges as before, with D2 configs.

**Screenshots:** `docs/screenshots/p01_d3_three_quarter.png` (docked, from behind), `p01_d3_front_three_quarter.png`,
`p01_face_cam.png` (test pattern through the glass), `p01_person_view.png`, `p01_robot_cam.png`.

**Decisions / deviations (allowed fallbacks):**
- **Physics now runs at 200 Hz.** `ProjectSettings/TimeManager` said 0.02 s, although the config, CLAUDE.md and the
  spec all say 0.005 (the bootstrap had been warning). The D2 legacy scene was re-checked at 200 Hz.
- Wheel colliders are crowned convex tyres as wide as the belt (12 mm) instead of 32 mm spheres. Same single-point
  contact, but no bulge into the dock rails (the D2 notes found the same with spheres).
- Pod colliders are boxes fitted to the CAD covers instead of capsules (a capsule as wide sticks out 3 mm).
- One point light for the LED bar (spec option).
- A real belt makes all of a side's wheels turn together; independent PhysX links don't. I tried an explicit belt
  coupling; with this little inertia it acts like a 60× flywheel (the coupling lags one step), so I reverted it. Now:
  shared motor torque and an encoder on the mean link angle. P2's TrackDrive revisits this.
- PersonView sits at −Z and the robot docks nose-first (+Z), so a docked robot shows its back to the user (as in D2).
  P6 (world + avatar) should decide whether the dock turns round or the person view moves.
- Interim: the D2 ArUco marker cube (on a post on the dock wall) still feeds `MarkerDetector` pose fixes until the
  AprilTag detector of P4. `SonarHCSR04`/`IRBeaconReceiver` are not on D3; the D2 `TofVL53L5CX` and `GyroMPU6050`
  models sit at the D3 mounts until P2.
- Key map: `J` was dance; it is now pan-left (Appendix B), and dance moved to `Q`.
- Known noise: Unity's AI Generators package logs `NoSubscription` errors (not project code). The FBX importer
  logged "inconsistent result" once while extracting materials.

## P2: Hardware simulation (done; final test pass pending)

**Devices (`Scripts/Hardware`, all `IDevice` + `DeviceRegistry`, faults via `IFaultable`):**
`Tof8x8` (3×3 sub-rays/zone, σ = 3 mm + 1.5 %, status, 8×8@15 Hz / 4×4@60 Hz, bright light → 2.5 m) with
`TofFloorModel` (expected flat-desk range per zone, obstacle δ < −15 mm, drop-off δ > +40 mm or no return in the bottom
row); `CliffSensor` upgraded to a ranging VL6180X (50 Hz, 0.5 % single-sample glitches, 2-of-3 debounce; D2 unchanged:
0 Hz = every tick, 3-of-3); `IrProximity` ×2 (counts = 4000·albedo·(0.02/d)², `World/SurfaceAlbedo` on the props);
`ImuIcm42688` (accel from the mount's velocity derivative − g, gyro + noise + bias walk + 0.01 °/s/°C drift; events from
`ImuEventDetector`: picked-up, shake, bump, tilt; events use a 15 Hz low-pass, bump > 150 g/s, measured: driving peaks
50–75 g/s); `TouchPads` (mouse on the TouchZones; `TouchGestureClassifier` pat/double-tap/hold/stroke, 20 ms debounce);
`MicArray` + `World/VoiceSourceSim` at the avatar's mouth (`T`), `DoaEstimator` θ and 180° − θ with confidences, σ 8°;
`RobotCamera` (renders RT_RobotCam at 8 fps with `Hidden/DeskBuddy/CameraNoise`, 1640×1232 photos, shutter); OLED
colour mode in the shader; `LedBar` (SetPixel/SetAll/SetBrightness/SetHeadlights, gamma 2.2); `SpeakerDevice` (3D
AudioSource, 300 Hz–8 kHz, amplitude envelope; ChirpSynth moved onto it); `ThermalDevice` (`ThermalModel`, compute
state → W, fan steps, throttle); `PowerMonitor` (INA219 quantisation); `TrackDrive` (motor/encoder readings).
- Console: `selftest`, `devices`, `fault <id> <mode>` / `fault list` / `fault all clear`, `touch <pad> <gesture>`,
  `power <state>` (`Core/ConsoleCommands`). Menu `DeskBuddy/D3/Hardware Self-Test`. Keys: X shutter, P photo (offline
  photos → `Brain/data/photos/`, git-ignored), T avatar speaking (D2's T detector toggle is off on D3).
- Installer: `DeskBuddySoftwareInstaller.D3Hardware.cs` (devices at the CAD mounts, prop albedo, voice source, LED bar →
  ExpressionController). The P1 StatusLED overlay is gone.
- Self-test in Play: 18/18 PASS. EditMode 228/228 (15 new `D3HardwareTests`).

**Track drive (rewritten, see ADR note below).** Independent PhysX wheel links are not a belt: a stalled front wheel at
the dock ramp got ¼ of the torque while free wheels spun at target speed and fooled the encoder (the P1 "mean link"
encoder) — this is why docking failed at the end of P1. Now each side is a 1-DOF motor+belt state (rotor inertia
reflected through the 150:1 gearbox, `trackBeltInertia` 2.25e-4 kg·m²), stepped implicitly with stiff velocity
couplings (`trackBeltCoupling` 0.05 N·m·s/rad) to every link; the encoder reads the belt. Two intermediate attempts
(rear-sprocket-only drive; slowest-link belt speed) were tried and dropped (driven wheel lifting; turning tripped the
stall detector).

**Other fixes:** `RobotConfig.odometryRadius` (calibrated rolling radius; D3 0.0151 m from 8 T5 trials — re-measure with
the new belt model); D3 dock marker = the AprilTag quad (30 mm) instead of the D2 ArUco cube on a post, which a 115 mm
camera loses inside 25 cm; `BlackBoard.LookRequest` + `Brain/NeckLink` (brain → neck firmware, clamped) and the blind
dock run tilts the head −15° to keep the tag in view; blind docking steers out lateral error near the dock and allows
6 cm of ramp slip; headlight spots moved 4 mm in front of the visor; LED glow light 0.004 (was blowing out the shell).

**To verify in the final test pass (not run, per instruction):** turning + straight driving with the belt model;
docking (blind, from several offsets); T5 with `odometryRadius`; PlayMode suite; D2 legacy scene.
**Known issue for P3:** reversing towards the desk edge can drop the robot: the rear cliff sensors sit only ~11 mm behind
the rear track contact, and 2-of-3 at 50 Hz + braking at 0.15 m/s uses most of that. P3's SafetyVeto v2 caps reverse
speed and reacts to the first rear-cliff reading while reversing.

## P3: Firmware, SafetyVeto v2, watchdog, UART codec (done; compile-checked, test pass pending)

Per the user's instruction (2026-12-17) every phase from here on is implemented with compile checks only; all
Play runs and test suites happen together at the end. "Verify" lists collect what to check.

- **200 Hz firmware** on D3 (`SimConfig.firmwareHz` 200, one tick per physics step). `WheelEncoder` keeps a 0.1 s
  speed window at any rate. `MotorDriver` gains a jerk-limited ramp (`RobotConfig.jerkLimit`, D3 8 m/s³; D2 0 = as
  before) on top of the 0.8 m/s² accel limit.
- **SafetyVeto v2** (`Firmware/SafetyVeto.cs` + `SafetyVeto.Cliffs.cs`), priority order per spec 7.3: E-STOP (servos
  hold) / battery cut-off → brain heartbeat lost while the brain owns motion (ramp to 0, `BrainLost`, bridge goes
  Offline in P6) → cliffs → ToF drop-off (0.05 m/s + cliff check) → obstacle (ToF centre 4×2 zones / IR proximity) →
  picked up / tilt > 25° (motors off, servos relaxed via `NeckFirmware`) → stall → battery < 6.6 V warn → SoC > 85 °C
  warn → speed caps. Every intervention is a `SafetyEvent {rule, detail, time}` (event log + `EventRaised`).
- **Cliffs v2:** front edge → brake, forced 30 mm reverse only if the rear is clear, forward locked until turned 60°.
  Rear edge → brake, forced 30 mm forward only if the fronts are clear, reverse locked until turned 60°.
- **Reversing off the desk (user report):** the rear cliff sensors sit at z −47 mm, only ~11 mm behind the rear track
  contact, so debounce latency + braking from 0.15 m/s could carry the robot past the edge. Fixes: reverse speed cap
  0.06 m/s (`reverseSpeedCap`), the first raw rear sample stops a reverse immediately (`rearCliffRawWhileReversing`,
  hard brake), and the rear-cliff episode (forced forward + reverse lock). D2 keeps its behaviour (all new knobs
  default off; `forwardOnRearCliff` 0 = a back edge only blocks reversing).
- **D3 inputs** (`FirmwareLoop.D3.cs`): Tof8x8 + TofFloorModel (obstacle range joins the forward veto; bottom-row
  drop-off), IR proximity ×2, IMU picked-up + tilt, thermal SoC °C, battery volts, brain heartbeat
  (`BrainHeartbeat()`, `BrainOwnsMotion`). Installer wires them. Motion-stack watchdog = 3.5 brain ticks (0.35 s).
- **UART:** `docs/firmware_protocol.md` (1 Mbaud, COBS + CRC-16/CCITT-FALSE, ids mirroring PBP); C#
  `Firmware/Protocol/UartCodec.cs`, `UartFrameReader`, `UartMessages`, `TelemetryPacker`; Python
  `Brain/src/percy/hal/uart_codec.py`; shared golden vectors `Protocol/uart_vectors.json` (8 vectors; the Python side
  generated and round-tripped them).
- Tests written (not run yet): `SafetyVetoV2Tests` (30 table cases + 7 sequence tests), `UartCodecTests`,
  `Brain/tests/test_uart_codec.py`.

**Verify at the end:** EditMode (old SafetyVeto table still passes with v2); quick T1 (hold W toward the edge from 20
poses) and the same reversing toward the edge; picked-up relaxes the neck; 200 Hz motor PI still tracks (T5); D2 legacy.
The old D2 ToF/gyro models still run on D3 for the forward-range path and the gyro heading (P4 replaces the heading
with the ICM-42688 estimator).

## P4: Motion and attention (done; compile-checked, test pass pending)

- **Config:** `Config/D3/MotionConfig_D3.asset` (`Motion/MotionConfigD3`): estimator, look-at, attention, actions,
  docking v2 and `PrimitiveConfig`. Nav: robot radius 0.065 m, edge margin 0.05 m, look-ahead 0.06 m (A*,
  pure pursuit and replanning are the existing DESKBUDDY planner/path follower).
- **Estimation:** odometry + ICM-42688 yaw as a complementary filter (`Odometry.GyroWeight` 0.98 on D3; D2 = 1,
  gyro only). The firmware integrates the IMU gyro (`FirmwareLoop.ImuHeading`) and sends it as `GyroHeading`.
  Covariance is the localiser's (`bb.PoseSigma`); re-localise on the dock and on tag fixes as before.
- **Mapping:** `Brain/Tof8x8Mapper` adds 8×8 zones to the occupancy grid (desk returns clear cells, obstacles hit,
  bottom-row drop-offs mark seen edges); telemetry carries the raw frame + floor model (`Telemetry.Tof8`).
- **Action server** (`Motion/ActionServer` + `.Tasks`): ROS-action style (id, type, args, priority, timeout, cancel;
  feedback + result events; history). One motion action at a time, pre-empted by priority; neck channel in
  parallel (`look_at`, `track_face`, `neck_pose`, head primitives via `play_clip`); `play_clip` falls back to the face
  hook (`PlayFaceClip`, P5) and body primitives. Motion actions run in the new arbiter level
  `BrainActionBehaviour` (priority 65: below safety, battery and the keyboard; above scheduled/autonomous).
  `drive_velocity` has a 0.5 s deadman. The firmware is told when the brain owns motion (heartbeat watchdog).
  Console: `action <type> k=v ...`, `actions`, `cancel <id>`, `prims`.
- **Look-at** (`Attention/LookAtController`): eyes lead 80 ms (`EyeOffset` for the face engine), neck as a
  critically damped 4 Hz spring, 2° hysteresis, |pan| > 70° → body turn to ±30°, idle micro-saccades. Behaviours'
  `BlackBoard.LookRequest` now holds the neck through the controller until they ask for (0, 0).
- **Attention** (`Attention/AttentionManager`): voice DoA (0.8, 2 s decay, mirror resolved by confidence, θ + own neck
  pan), touch (1.0, 1 s), faces / moving objects via hooks (P10), brain look_at/track_face (0.9), idle glances (0.1);
  switch margin 0.1; HUD line at the bottom-left. `,` / `.` step the talker left/right (`VoiceSourceSim`).
- **Docking v2** (`Behaviours/Tasks/DockV2Behaviour`, used on D3 via `TaskFactory.MakeDock`): SEARCH (±90° head sweep
  at 60°/s, then 90° body turns ×4) → ACQUIRE (3 sightings) → ALIGN (0.18 m out, ±15 mm, ±4°) → APPROACH (0.06 m/s,
  head −15°, axis hold + bearing term) → FINAL (0.03 m/s dock-final) → CONTACT; per-state timeouts, 0.08 m back-off,
  ≤ 3 retries; the Oracle error (lateral, yaw) is published as a Test event `DOCKV2_ERROR`.
  The tag detector is the existing `MarkerDetector` with the AprilTag quad, now with 1.5 px corner noise propagated
  into the pose noise (`markerCornerNoisePx`) and bearings reported relative to the body using the robot's own pan
  command (so sightings during the head sweep are fused correctly).
- **Primitives** (`Motion/Primitives`): nod_yes, shake_no, maybe, look_around, look_down_at_desk, stretch, shy_turn,
  wiggle, happy_bounce, startle_back, dizzy, peek_edge, spin_360, dance_step_a–d, bow.
- Tests written (not run): `D3MotionTests`.

**Verify at the end:** quick T3 (dock from 20 random poses ≥ 95 %) with docking v2; `T` + `,`/`.` head follows the talker;
`action play_clip name=nod_yes` / `shake_no` frame capture; brain-action pre-emption; the gyro sign of `ImuHeading`
(turning right must increase the heading); `Tof8x8Mapper` marks on the minimap.

## P5: Face, expression, choreography (done; compile-checked, test pass pending)

- **Engine** (`Face/FaceEngine` + `.Render`, pure C#): emotion blends (0.25 s, cubic ease), Poisson blinks
  (`BlinkModel`: mean 4 s, 10 % doubles, slower when sleepy), gaze from `LookAtController.EyeOffset` (or a
  `SetGaze` override), talking squash 2–6 % + bounce from the speaker envelope, idle animations (bob, bounce, pulse,
  droop, jitter, sway, wander scaled by curiosity), overlays (top-right, bobbing) and captions (bottom band, marquee).
- **Eyes** (`EyePose`/`EyeRenderer`): per eye offset, size, corner radius, upper lid height + angle, lower lid, happy
  arc, pupil, squash, slant, brightness; global spacing, tilt, rise, shape (rounded, heart, cross, closed), scanlines.
  Per-pixel tests over each eye's box only. Canvas: `FaceCanvas` (128×64), font `FaceFont` (5×7, ×2/×3 for big
  digits), icons `FaceIcons` (12×12, programmatic: hearts, Zzz, sweat, ?, !, rain, sparkles, music, thermometer,
  battery 0–4, mic-off, camera, Wi-Fi off, arrows, timer ring, thinking dots).
- **Modes:** eyes, clock (time, date, room temperature hook), timer (`remaining/total`, ring), icon+caption
  (`icon|text`), text (2 scrolling lines), photo countdown (digits + flash), QR (`QrCode`: version 2-L, byte mode,
  mask 0, 2 px/module with quiet zone), game (attract loop), disconnected, sleeping, error.
- **Emotions:** 18 (`EmotionLibrary` → `Data/Emotions/*.asset` via menu `DeskBuddy/D3/Build Emotion Assets`); each has
  eye pose, idle animation, LED colour/pattern, chirp, overlay, OLED tint. Grid: `docs/screenshots/p05_emotions_grid.png`
  (rendered in Edit mode, checked by eye).
- **Clips:** 42 (`Choreography/ClipLibrary`; `ExpressionClip` tracks: face, overlay, caption, neck abs/rel (additive
  layer on `LookAtController.Additive`), body primitive triggers (via the action server), LED, sound, markers to the
  brain); `ClipPlayer`: equal/higher priority interrupts, lower waits for an interruptible marker.
- **FaceController** (on CompanionApp): API `SetEmotion`, `PlayClip`, `SetMode`, `ShowOverlay`, `SetGaze`, `Caption`;
  mood baseline from `MoodModel` (emotion + intensity, gaze wander from curiosity); LED patterns (solid, breathe,
  pulse, chase, sparkle) on the LED bar (the DESKBUDDY mood LED steps aside on D3); `ActionServer.PlayFaceClip` hook;
  T12 latency measurement (`LastLatencyMs`, console `face latency`). Console: `face emotion|clip|mode|overlay|caption|gaze|list`.
- **Expression Studio:** Window ▸ DeskBuddy ▸ Expression Studio (play/scrub in Edit mode, edit emotion assets, export
  4 s PNG frames + contact sheet to `docs/expressions/<name>/`, emotion grid). GIF export is not done (PNG frames
  and a sheet instead).
- Tests written (not run): `D3FaceTests`.

**Verify at the end:** the face on the OLED in Play (blinks, gaze follows attention, talking squash); T12 latency
< 50 ms; QR decodes with a phone; clip neck/body keys; LED patterns visible.

## P6: World + PBP v1 + Unity bridge + Offline (done; compile-checked, test pass pending)

- **World:** `UserAvatar` (low-poly seated person on the `Avatar` layer, culled from PersonView; `U` present/away,
  follows the `,`/`.` talker offset, webcam head offset hook), `ToyCube` (40 mm orange, `DetectableObject` "toy",
  albedo), existing props already labelled (P-DESKBUDDY), `RoomEnvironment` (temperature/RH/CO₂/lux/noise models
  with datasheet noise; `Y` window, `Shift+B` desk lamp because `B` is "take a break"), `LightingPresets` (`F7`:
  Morning, Day, Evening lamp, Night). The face clock reads the room sensor.
- **PBP v1:** Python models are the source of truth (`Brain/src/percy/protocol/models.py`); 27 JSON schemas generated
  into `Protocol/schemas`, 26 golden examples in `Protocol/examples`, codec (text + binary framing) on both sides,
  C# DTOs (`Bridge/Protocol`, Newtonsoft snake_case), docs `Protocol/PBP_v1.md`.
- **Bridge:** `PbpClient` (NativeWebSocket, backoff 0.5 → 5 s, text/binary sniffing) + `PbpBridge` (hello with caps,
  telemetry + sensors at 10 Hz from the robot's own estimates, events from touch/IMU/SafetyVeto/EventBus/state
  changes, action feedback/results, inbound: heartbeat → firmware watchdog, action.request → ActionServer, face, led,
  headlights, speak WAV → speaker + speak.state, sound, subscribe → JPEG frames ≤ 15 fps, photo.request with
  countdown, bounded mood.nudge, whitelisted config.set (`ConfigWhitelist`, refuses anything safety-like), ui panel,
  vision.results → attention face source). Console: `pbp`, `pbp connect`, `pbp disconnect`.
- **Offline mode:** no link or heartbeat older than 1 s → brain actions cancelled, speech stopped, stream stopped,
  attention target cleared, Wi-Fi-off overlay; the robot carries on with its own behaviours (WASD, edge stop, dock).
- Packages: NativeWebSocket, Newtonsoft (credits in `ThirdParty/CREDITS.md`). Brain uv project (Python 3.11) started
  (`Brain/pyproject.toml`, `uv.lock`, `THIRD_PARTY.md`); UART codec test moved to `Brain/tests/unit/`.
- Tests: Python contract tests **ran: 41 passed** (examples round-trip, schemas up to date, unknown fields/types,
  whitelist). C# `PbpContractTests` written (not run).

**Verify at the end:** C# contract tests; connect to the brain (P7) and see hello/heartbeat; kill the brain → Offline
within 1 s and the robot still drives/stops/docks; restart → clean reconnect; frames and photos decode; speak plays.

## P7: Brain skeleton (done; brain tests ran, Unity end-to-end pending)

- `Brain/` uv project (Python 3.11): `config.py` (default.yaml + profiles laptop/pi5/ci + `PERCY__A__B` env),
  `logging.py` (structlog, console + `data/logs/percy.jsonl`), `clock.py` (robot sim-time tracking), `bus.py`
  (async pub/sub with wildcard, streams, wait_for), `modules.py` (available/degraded/off registry → heartbeat and
  /health), `metrics/latency.py` (trace_id per interaction → `data/metrics/latency.jsonl`, p50/p90 summary).
- HAL: `hal/base.py` (HAL + ActionHandle: await result, feedback, cancel; face/led/speak/sound/subscribe/toast
  helpers), `hal/sim_hal.py` (PBP server: hello/ack with LAN token check, 5 Hz heartbeat with module states,
  everything routed to the bus, action handles with the 2 s ack timeout, actions failed on disconnect, heartbeat
  pause for the watchdog demo), `hal/real_hal.py` (P16 stub).
- `app.py`: `percy run --profile laptop` (one asyncio process: SimHAL + uvicorn dashboard on 8081 + optional modules
  loaded by guarded imports, so a missing extra only degrades), `percy health`.
- Dashboard (`web/`): `/health`, `/api/state`, `/ws` live state, `/api/action`, `/api/cancel_all`, `/api/text` (typed
  input = STT fallback), `/api/heartbeat_pause`; page with robot/room/modules/events/latency and demo buttons.
- **Ran:** brain pytest 47 passed (contract, unit, SimHAL integration with a fake Unity client); `percy run` boots,
  `/health` ok, dashboard 200.

**Verify at the end:** `make brain` + Unity Play → hello/heartbeat, telemetry on the dashboard; "Forward 40 cm" then
"Pause heartbeat 3 s" → robot stops within ~1 s (firmware watchdog) and goes Offline, then reconnects cleanly.

## P8: Voice pipeline (done; unit tests ran, live mic/robot test pending)

- `percy.audio`: `mic` (sounddevice 16 kHz, 20 ms frames, 10 s ring, dB level), `vad` (Silero ONNX when
  `models/silero_vad.onnx` exists, else adaptive energy VAD; segmenter 250 ms min speech, hangover 600 ms adaptive
  400–900, pre-roll), `wakeword` (openWakeWord `hey_jarvis` placeholder until `models/hey_percy.onnx`, threshold 0.5,
  refractory 2 s), `stt` (mlx-whisper → faster-whisper int8 → off; confidence from avg log-prob; `pi_realistic`
  labelled sleep), `tts` (Piper British voice → macOS `say` fallback (degraded) → off; sentence splitting, WAV PCM16),
  `voicefx` (+3 semitones via WSOLA + resample, 30 Hz ring-mod 8 %, 100 Hz envelope), `aec` (half-duplex gate with an
  energy-normalised wake channel for barge-in), `pipeline` (VoiceModule state machine: idle → listening → thinking →
  speaking → 5 s follow-up; on wake: `listen_start` clip, purple breathe LED, look_at toward the strongest DoA;
  push-to-talk and mute via `ui.input`; whisper mode 22:00–07:00 or "speak quietly" → volume 40 %; sentence
  streaming with the next sentence synthesised during playback; latency trace marks for T13; audio only written
  when `debug.record_audio`).
- `percy.dialogue`: `intents` (fast rule-based intents: stop, dock, undock, come here, turn ±N°, spin, move ±N cm
  (capped 50 cm), look at me, dance, explore, time, greetings, thanks, sleep/wake, yes/no, mute, whisper on/off),
  `manager` (DialogueModule: transcript → intent → HAL actions + face + reply; slow path hook for the P9 LLM).
- `percy models` downloads Piper voices (alba, alan, jenny_dioco), Silero VAD, openWakeWord models and the Ollama
  model into `Brain/models/` (git-ignored). Profiles: `pi_realistic` added.
- Unity: while the brain is online with STT, `V` push-to-talk and the `M` privacy state go to the brain
  (`ui.input` panel "voice"); the in-Unity Whisper stays as the Offline fallback (`VoiceController.DeferToBrain`).
- **Ran:** brain pytest 67 passed (intents, segmenter, WSOLA pitch shift keeps duration and lands at ≈ 238 Hz from
  200 Hz, WAV round trip, sentence split).

**Verify at the end:** `percy models`; live: wake → listening face < 150 ms, end of speech → fast action < 800 ms,
end of speech → first TTS audio < 2.5 s (T13, 30 trials); barge-in with the wake word; mute; voice A/B for the ADR.

## P9: LLM, persona, tools, memory (done; unit tests ran, golden conversations pending Ollama)

- Flow: privacy/alarm commands → fast intents (P8) → intent classifier (embedding NN over tool examples; no-arg
  tools at cosine ≥ 0.75 run directly) → LLM with the top-6 tools by embedding similarity + `express` + `remember`,
  streamed sentence by sentence (`dialogue/llm_layer.py`). Up to 3 tool rounds; motion only via the action server.
- `llm.py`: Ollama HTTP client (picks the first pulled of qwen2.5:1.5b → llama3.2:1b → qwen2.5:3b → llama3.2:latest,
  warm-up, keep_alive 30m, temperature 0.6, top_p 0.9, 160 tokens, stop sequences, labelled Pi throttle 10 tok/s);
  reconnects every 15 s while down (module "off", fast intents keep working).
- Persona `prompts/persona.md` (Percy: curious, kind, slightly cheeky, British; 1–2 sentences; tool-confirmed
  claims only; "I'm not sure"; no medical/legal/financial advice; ≤ 2 tags; offline; privacy; playful refusals;
  `<untrusted_text>`); context block (time, presence, room, battery, mood, top-3 timers/alarms/reminders, top-5
  memories, camera labels, modes) capped at ~900 tokens.
- `emotion_tags.py`: strips `[happy]`/`*thinking*` etc., ≤ 2 per sentence → face emotion in the `speak` header and
  a nod/shake `play_clip` at that sentence's start; automatic nod/shake for yes/no answers without tags.
- Skills (`skills/`): timers (named, persisted, `timer_done` + chirp + line), alarms (daily/weekdays/weekends,
  snooze 9 min, persisted), reminders (time via dateparser, or `on_return` on the user.present transition), to-do +
  notes, robot control (move/look_at/gesture/express with validated, capped args), room/robot status, memory
  (remember/recall/forget). Registry ticks at 4 Hz and pushes the timers/alarms/reminders panel to Unity (`ui`).
- Memory (`memory/`): SQLite (people, facts with embeddings, events, timers, alarms, reminders, todos, notes,
  photos, conversations, summaries), retrieval cosine × recency × importance → top 5, near-duplicate merge (0.9),
  post-conversation fact extraction (≤ 3) after 60 s quiet, nightly 03:00 summary + 30-day retention, "what do you
  know about me", "forget everything about me", "forget my face", JSON export. fastembed bge-small (hash fallback).
- **Ran:** brain pytest 78 passed (store, tags, scripted-LLM tool round trip with tagged reply, fast intent beats
  LLM, offline message, timer ringing, privacy commands, invalid tool args rejected). Golden conversations
  (`tests/evals/golden_conversations.yaml`, 8 cases) skip until Ollama runs.

**Verify at the end:** `ollama serve` + `ollama pull qwen2.5:1.5b`; golden conversations; T14 intent accuracy
(150), T15 tool-call accuracy (60); F1–F9 + F27 checks with Unity.

## P10: Vision, photos, webcam (done; unit tests ran, live vision pending models + Unity)

- `percy.vision`: `sources` (robot camera over PBP via `subscribe`, JPEG decode; laptop webcam thread 15 fps,
  mirrored), `geometry` (pinhole bearings for the 62.2° × 48.8° head camera, +az right, +el up), `faces` (YuNet +
  SFace, cosine ≥ 0.36, 5-capture guided enrolment), `tracker` (IoU + embedding, names stick to tracks),
  `gestures` (MediaPipe recogniser: thumbs up/down, open palm, victory, pointing, fist; wave from wrist
  oscillation; RPS from landmarks; nod/shake from the nose track; blink from EAR), `objects` (the Unity twin's
  YOLOv8n ONNX, fp16 input, NMS, COCO → robot vocab, last-seen memory), `vlm` (Ollama moondream / qwen2.5vl:3b on
  demand), `ocr` (RapidOCR), `tags` (pupil-apriltags in webcam mode), `pipeline` (VisionModule).
- VisionModule: per frame faces → tracker → greeting by name (once per 30 min, `greet_welcome_back`), gestures →
  palm = stop (priority 90 + cancel all), thumbs → emotion, wave → greet, nod/shake → `vision.yesno`; objects every
  3rd frame; `vision.results` to Unity (faces with bearings → attention face source); webcam mode sends `user_head`
  so the avatar's head follows the real user (protocol change committed separately); camera icon overlay while
  analysing; nothing processed when privacy.camera is off. `/api/vision_source` switches robotcam/webcam.
- Skills: `take_photo` (track face during the countdown, full-res `photo.request`, saved to `data/photos`, QR on the
  face → `http://<lan-ip>:8081/photos/<id>` for 15 s; 8081 not 8080, ADR 009), `find_object` (last-seen memory,
  else Unity `scan_for` with the COCO name + watch detections 15 s), `describe_view` / `read_text` (results wrapped
  in `<untrusted_text>`), `enrol_face`. Gallery: `/photos`, `/photos/<id>` (path checked inside data/).
- `percy models` now also fetches YuNet, SFace, the gesture recogniser and the face landmarker. `docs/hailo_port.md`.
- **Ran:** brain pytest 84 passed (bearings, tracker, wave vs drift, RPS, untrusted escaping, YOLO on a blank frame).

**Verify at the end:** `percy models`; F11 photo + F12 QR scan with a phone; F13 greet by name (5 people, webcam);
F15 gestures (40 samples, palm stop < 500 ms); F16 find my things (10 trials); F17 VLM ≤ 6 s; F18 OCR cards.

## P11: Companion, games, comfort, notifications (done; unit tests ran, live behaviour pending)

- Unity `Face/FaceLife` (+ `.Ambient`): pet reactions within one frame of the touch/IMU event (pat, stroke purr,
  double-tap annoyed, hold love, pick-up "wee", shake dizzy, bump surprised), edge-scared on a rising cliff/drop flag,
  low-battery / charging / overheat cues, standby clock after 60 s docked and idle (F10), lux auto-brightness and
  sleep after 2 min of darkness (F21), camera icon while the shutter is closed (F29). Sensors only: touch, IMU,
  firmware telemetry, the room sensor reading.
- Unity bridge: re-sending the same `drive_velocity` id refreshes its deadman (remote drive) instead of pre-empting.
- `percy.companion.CompanionModule`: CO₂ > 1200 ppm / < 18 °C nudges at most every 30 min (F20), a break after
  50 min of presence with snooze (F23), morning briefing (alarms, reminders, room, battery, weather if online)
  (F24), do not disturb: mute, LEDs off, sleeping face, reminders held until "I'm back" (F25), notifications
  announced by sender only, content on "read it", held in DND/focus (F26), battery/charging/thermal lines and
  lighter vision while hot (F38/F39), mood nudges from talking and petting (F28; Unity owns mood).
- Skills registered live by the companion (the intent classifier is rebuilt): `start_focus`/`stop_focus` (dock,
  timer face, dim breathe LEDs, proud ending) (F22); `play_game`/`stop_game`: rock-paper-scissors (robot picks before
  looking, vision reads the hand), Simon says (vision checks nod/shake/wave/thumbs), staring contest (EAR blinks;
  the robot can lose), reaction tap (ms, best of 3, high score), trivia, riddles, 20 questions (LLM judges yes/no
  about the secret), hide and seek with the orange cube (scan 90 s) (F30–F35); scores in SQLite. Games take the
  user's words first through `DialogueManager.interceptor` (stop/mute still win). `play_music` / `music_control`
  play WAVs from `Brain/data/music`; `dance: true` runs a numpy beat tracker (spectral flux → tempo → phase) and a
  dance step on every other beat (F36/F37). `get_weather` (Open-Meteo) and `web_search` (DuckDuckGo instant answers),
  online-only and opt-in (`online.enabled`, off by default), results untrusted (F41).
- Web: `POST /notify` (F26), `/drive` phone page with joystick + MJPEG robot camera over `/ws/drive`: speeds clamped
  in the brain, then capped again by the robot's own limits and SafetyVeto; disconnect = stop (F43).
- **Ran:** brain pytest 88 passed (beat tracker within ±80 ms at 120 BPM, quiz flow, DND holds notifications and
  never reads content unasked, focus docks). Unity: compile only.

**Verify at the end:** pet reactions timing (< 1 frame), standby clock, dark sleep, each game once with webcam,
dance on a real song, `/drive` from a phone on the LAN, notifications via `curl -X POST :8081/notify`.

## P12: Control panel v2 + web dashboard (done; compile + brain tests; Play checks pending)

- Unity UI Toolkit panel (`Assets/DeskBuddy/UI/ControlPanelV2.uxml/.uss`, `Scripts/UI/V2/`), spec palette (panel
  #0E1116 @ 85 %, accent #FF7A1A, radius 8). `Tab`: Full → Debug → Minimal → Off (the legacy uGUI HUD hides while
  the full panel shows). Top bar: name, ONLINE/OFFLINE/DEMO ×N chip, brain heartbeat age, battery, SoC temp + fan,
  room sensors, mic and camera state, sim clock. Left: ToF 8×8 heatmap with obstacle/drop-off outlines from the
  robot's own floor model, IR bars, cliff dots on a footprint, IMU tilt + picked up, encoders, touch pads, mic level +
  DoA. Centre-left: live OLED mirror 2× (4× in Debug) with pixel grid, emotion / mode / clip / face latency, draggable
  pan/tilt sliders bounded by the soft limits (a LookAt override; firmware limits still apply), mood bars, active
  action + progress, attention target + score, current behaviour. Centre-right: live robot camera, brain boxes /
  names / gestures / tag poses, WEBCAM badge, Take photo, Shutter. Right: transcript, intent / tool, streamed reply,
  latency waterfall, brain modules. Bottom: timers / alarms / reminders with cancel (ui.input → brain), colour-coded
  event log, minimap (occupancy, remembered edges, path, estimated pose; the true pose only in Debug, marked as
  ground truth for display). `` ` `` command palette over ConsoleCommands with autocomplete (Tab), history, ↑/↓ (the
  legacy console is disabled in D3 so ` opens only one). Text refresh ≤ 15 Hz; images are render textures.
- Hotkeys added: F2 dashboard, F9 brain link off/on, F10 Pi-realistic brain timing (LLM tok/s + vision fps),
  Shift+1…9 emotions; P runs the brain's photo skill while online (offline it saves locally as before).
- PBP (separate commit): `frame.format` may be `png`; `subscribe` is per stream; `stream: "face"` sends the OLED mirror.
- Brain → panel: the skill registry now also publishes transcript, intent / tool, reply text and latency marks.
- Web dashboard v2 (8081): Live (robot camera MJPEG, face PNG stream, chat history + input, quick actions incl. photo
  and focus, joystick link, robot + room state, modules, events), Skills, Timers & Alarms (cancel), Memory (people,
  facts, forget face/person/fact, export JSON, forget everything), Photos gallery, Settings (whitelisted brain options
  only: privacy, online, vision source/fps, wake threshold, voice, LLM model/temperature; nothing touches robot
  safety), Metrics (latency p50/p95, modules, vision fps, uptime), Logs (in-memory ring of the last 500 events).
  Mobile-friendly; LAN clients need `web.token` (`?token=` once → HttpOnly cookie, or `X-Percy-Token`).
- **Ran:** compile OK; installer wired panel (uxml, settings, theme, bridge, sensors, legacy HUD); brain pytest 91
  passed (incl. dashboard routes, settings whitelist rejects `safety.*`, LAN token, face-frame contract).

**Verify at the end:** Play → panels live, ≥ 60 fps in Full, screenshots `docs/screenshots/p12_panel_{full,debug}.png`;
face mirror PNG reaches the dashboard (R8 → RGB24 readback); palette autocomplete; neck sliders; F9/F10; phone on LAN.

## P13: Training pipelines (done; data builders tested, training runs pending)

- `Brain/training/` (README per pipeline + data cards; outputs `Brain/models/<name>/<ts>/` + `metrics.json` +
  `models/registry.yaml`, which the brain reads):
  - **Intent** (`make train-intent`): 40 intents × 15 hand seeds (British, typos) → 60/intent + 300 out-of-scope (`llm`),
    optional local qwen2.5:3b paraphrases; bge-small + logistic regression + isotonic calibration; 20 % hold-out + a
    150-phrase never-trained test set with a leak check; confusion PNG, errors CSV, pass/fail against 95 % / 90 %.
    `IntentClassifier` loads the registered model (no-arg tools only, p ≥ 0.6), else the old nearest-neighbour.
  - **LLM LoRA** (`make train-llm`): 1,200 synthetic chats (300 gold persona/refusals, 600 tool calls validated against
    the real schemas, 300 multi-turn), 80/10/10; mlx-lm LoRA (rank 8, alpha 16, lr 1e-4, batch 4, 800 iters, prompt
    masking) → fuse → GGUF → Q4_K_M → Ollama `percy-qwen2.5-1.5b` (Qwen2.5 tool template) → A/B eval (tool accuracy,
    length, tags, qwen2.5:3b judge, latency) → `REPORT.md`. Each step stops with a message if its tool is missing.
  - **Vision**: Unity `Training/SyntheticCapturer` (+ `SyntheticDataCapture` on F6, menu DeskBuddy/D3/Synthetic Data
    Capture): RandomDesk, lighting preset + sun factor + lamp, prop colour jitter, 0–6 distractors, camera = robot pose
    + neck tilt, exposure/noise/blur; flat-colour ID pass → boxes ≥ 40 px and ≥ 30 % visible (vs the object rendered
    alone) → YOLO txt + `data.yaml` (10 classes). `make train-vision`: yolo11n 640 / 50 epochs / mps / patience 10 →
    ONNX to the brain registry and `Assets/DeskBuddy/Models/ML/YOLO/desk_yolo11n.onnx`; `ObjectEngine` prefers it.
    `sim2real.py` for 40 labelled real photos.
  - Wake word: documented Colab training; `hey_jarvis` fallback stays. Face enrolment: embeddings only, documented.
- **Ran:** Unity compile OK, installer wired F6 capture; brain pytest 93 passed (intent set balanced and leak-free, LLM
  set 960/120/120 with 600 schema-valid tool calls).

**Run at the end:** `make train-intent` (targets 95 % / 90 %), a 4-image smoke capture then the full 2,300, `make
train-vision` (needs `uv sync --extra yolo`), `make train-llm` (needs `mlx-lm`, `LLAMA_CPP_DIR`, Ollama), sim-to-real.

## P14: Testing (implemented; the Unity runs are pending the final test pass)
- **Unity scenarios.** `ScenarioRunner.AllScenarios()` chooses the list from the scene:
  - D2 keeps T1–T11.
  - D3 runs T1–T10, T11 neck tracking, T12 expression latency, T16 watchdog (kill the brain mid-move), T17 servo fuzz
    (1,000 commands incl. NaN/±∞), T18 battery + thermal under LLM load, T19 room sensors, T21 soak (events, link drops,
    memory, exceptions), T22 fault injection, and T23 (the old D2 everyday-commands test, renumbered).
  - T13/T14/T15/T20 are brain-side and imported from `Brain/data/evals/latest.json` (`BrainEvalImport`).
- **Upgraded tests:**
  - T1 runs every other trial in **reverse** towards the edge (rear cliff, `CLIFF_BACK`); forward trials also accept
    the ToF `DROPOFF_AHEAD`. The new metric is "reverse falls", target 0.
  - T8 on D3 is a **ToF per-zone bench** against the true range along each zone ray (scoring only).
  - T3 counts dock-marker sightings.
  - T10 on D3 counts ToF/IR blocks.
- **Bugs found while writing the tests, and fixed:**
  - `ServoModel.Command` let NaN through `Mathf.Clamp`. It now rejects non-finite commands; EditMode test added.
  - "get off the dock" was routed to **dock**. The `undock` rule now comes first and has more phrasings.
  - No fault face existed for T22. FaceLife now publishes `DEVICE_FAULT`/`DEVICE_OK` and shows a confused face plus a
    new `wrench` icon while any device is Degraded/Failed.
- **Outputs:** `TestResults/<ts>/` (CSV, events, summary.md), `TestResults/latest` symlink and `LATEST.txt`.
- **Brain:**
  - `percy.evals.fake_unity.FakeUnity`: a scripted PBP body that acks every action.
  - **25 golden conversations**: 13 deterministic cases always run against FakeUnity; 12 need the LLM.
  - `percy.evals.run_all` (`make evals`): intent router on the 150 held-out phrases, tool calls, golden pass rate,
    voice latency from recorded traces, detector metrics.
  - `percy.metrics.report` (`make report`): Unity summary, evals and registry go into `docs/RESULTS.md`, with plots
    in `docs/results/`.
- **Lint:**
  - Ruff line length set to 140, to match the codebase; `ruff format` applied.
  - B023/SIM fixed; `ruff check` and `format --check` are clean.
  - `make test` also gates core coverage at ≥ 70 % (now 89 %).
- **Ran:**
  - Unity compile OK, console clean.
  - Brain: 107 passed, 12 skipped (LLM cases).
  - `make evals --skip-llm`: golden 13/13; intent 0.39, rules only until `make train-intent`.
  - `make report` writes RESULTS.md.

**Run at the end:**
- Every Unity scenario on D3, in particular T1 reverse and T22.
- EditMode/PlayMode suites.
- `make evals` with Ollama up, after `make train-intent`.
- `make report`.

## P15: Demo Director v2, runbook, docs, skills (implemented; the "3× end to end" runs are pending)
- **Demo Director v2.** `Scripts/Testing/Demo/DemoDirectorD3(.Helpers).cs`: F1, the 12 steps of spec 20.
  - Every step has a success condition on robot-visible state and a timeout; a step that times out is skipped
    with a caption.
  - Brain-only steps are skipped when the brain isn't linked.
  - Each run writes `TestResults/demo/demo_<ts>.csv`.
  - It only does user-level things: speak via `ui.input` panel `say` (brain) or the Offline interpreter; press
    U/Y/F9/P; touch; hold W. The one test hook is the forced battery.
  - The installer adds it on D3 (all references True, scene saved). The D2 director forwards F1 and abort to it.
  - New `DemoConfig` fields: v2StepTimeout, v2DockTimeout, brainDownSeconds, brainReconnectTimeout, speechPause.
- **Brain.** `DialogueModule.on_ui_input` turns `say` text into a transcript; `FakeUnity.say()`; new integration test
  (typed line → spin action on the body).
- **Docs:**
  - `docs/VIVA_RUNBOOK.md`: checklist, the 12 steps with evidence, fallbacks, criterion → evidence map, four
    60-second scripts.
  - ADR 010 (demo v2) and ADR 011 (FakeUnity evals, lint).
  - CLAUDE.md links.
- **Skills** in `.claude/skills/`: add-expression, add-brain-skill, add-intent, protocol-change,
  tune-hardware-param, run-all-tests, train-models, viva-demo. Each has frontmatter `name`/`description`; every
  path they cite was checked.
- **Ran:** Unity compile OK; installer wiring True; brain integration + golden 18 passed (12 LLM skipped); ruff clean.

**Run at the end:** F1 three times in a row with the brain and Ollama up (target 12/12 each, CSVs in `TestResults/demo/`),
and once without the brain (steps 5, 6 and 11 skipped, the rest ok).

## P16: Real-robot bring-up kit (implemented; host-tested, not yet on hardware)
- **Pin map and power.** `docs/hardware/pinmap.md` (Pi 5 + RP2040) and `docs/hardware/power.md` (tree, star ground,
  spec 4.5 budget, first power-up checks).
  - The RP2040 pin plan was checked for conflicts: every GPIO is used once, on a valid peripheral function.
  - VL6180X: 3 XSHUT lines, with RR readdressed last.
- **Firmware skeleton.** `Firmware/rp2040/`:
  - A portable C core: codec, SafetyVeto v2 in the spec's order, motor PI, servo guard, sensors, CONFIG_SET whitelist.
  - The 200 Hz loop on a `hw.h` interface; Pico SDK glue (`hw_pico.c`, WS2812 PIO); CMake with SDK and host modes;
    `Makefile.host`.
  - **Host tests ran:** 28 codec checks (the C codec matches `Protocol/uart_vectors.json` byte for byte, so
    C, C# and Python now share the golden vectors), 122 veto/guard/sensor checks (26 table-driven veto cases), and a
    3-check loop smoke test (drive → cliff veto → stream loss stop).
  - `hw_pico.c` is not compiled (no Pico SDK here).
- **Protocol doc.** The cliffs byte is 4 bits (matching the Python codec); clarified heartbeat and drive-stream
  watchdog semantics. Doc only: no wire change.
- **RealHAL.**
  - A working UART link layer: pyserial (`robot` extra), heartbeat 10 Hz, telemetry and safety events onto the
    bus, `drive` / `neck` / `estop`, cancel → zero drive.
  - High-level actions are rejected with the reason (the Pi motion stack isn't ported yet).
  - `hal.kind: real` in profile `pi5`. Two integration tests against a fake MCU.
- **`docs/deploy_pi.md`.**
  - Bookworm setup with the overlays for UART/SPI/I2C/I2S/camera/PCIe.
  - uv, Ollama ARM64, STT options, systemd `percy.service` + `ollama.service`, log rotation.
  - The bring-up order, and an honest "what is not ported yet" list.
- **Ran:** brain 110 passed, 12 skipped; ruff clean; firmware host tests all pass.

**Run at the end:**
- Pico SDK build of `percy_fw.uf2`.
- On hardware: the bring-up order in `docs/deploy_pi.md`.

## Control panel v4, phone access and alerts (ADR 012)
- **Phone access:** panel on the LAN with QR pairing; HTTP and WebSockets both checked. PBP stays on loopback.
- **Alerts:** timers, alarms, reminders and messages show a full-screen animation until cleared (panel, voice or pat);
  snooze; queue.
- **Panel:** redesigned (light and dark, phone tabs, one agenda, one add/edit sheet, undo). Items are edited by id.
- **Fixed:** cyan face preview; the face stream stopping for everyone when one viewer left.

## Improvement round (22 December 2026)

What was measured, what was wrong, and what changed. Numbers are from the scenario runs named in brackets
(`TestResults/<run>/`).

- **Position drift (T6):** 252 → 43.7 → **11.9 mm per metre** driven [`2026-12-22_1053`].
  - The simulated gyro was fed the physics engine's turn rate, which stays non-zero when contact has cancelled the turn.
    A robot caught on something "turned" by up to 4°/s while standing still, and the map was drawn rotated.
    It now measures the rotation that happened, as a real gyro does.
  - Tracks turning while the gyro sees no turn is treated as slip: the pose is held, and after 0.6 s it counts as jammed.
- **Docking (T3):** **38 / 39** over three runs back to back (97 %), sideways error ≤ 13.2 mm (limit 14)
  [`2026-12-22_1201`, `_1203`, `_1206`]. The run after 13 / 13 had failed 5 of 13, so one good run proves little.
  - Bare desk 40–50 cm away was drawn as walls: the mapper took a ToF reading 15 mm short as an object, which out there is
    only 1.5 sigma of the sensor's noise. The margin now grows with distance (map only; the firmware thresholds are unchanged).
  - If the only route is absurdly long, the planner looks for a tight way through.
  - The one failure had docked, then a "startled" reaction asked for earlier drove it off the charger. Body reactions are
    now dropped if the robot is on the dock when they start (fixed after these runs).
  - The path follower could rock between two objects for ever before a turn. The easing now has a time limit.
  - Things that hang over the desk (monitor, laptop) are marked from the 8×8 ToF, and nothing is marked at the dock itself.
  - **The test changed too, so this number is not directly comparable with the 92 % of 18 December.** Three of the old starts
    put the robot's head inside the monitor or the laptop, which threw it over. Those objects now get the nearest start
    where the head fits, and the mug (left out before) has one as well.
- **Undocking:** a command given while it is backing out first finishes backing out.
- **Test runner:** it slows down when the computer is busy. The camera, marker and neck loops run once per frame, and at
  a fixed ×4 they starved.
- **Face following (T11):** a faster neck (5 Hz, 0.15 s lead) gave the same error and more lag, so it was put back.
  Most of the error is in the half second after the person turns round (120 ms camera delay plus 125 ms between frames).
- **Finding things (T7):** the robot acts on an object only after two separate camera frames show it, and ignores pictures
  taken before the command.
- **Understanding (T14):** wider training data. 0.973 on the original 150 phrases, but those were consulted while tuning;
  on 96 fresh phrases it is **0.906** (target 0.95), up from 0.813.
- **Language model:** golden conversations 25 / 25 with `qwen2.5:0.5b`. Right tool in 70 % of cases after the rules.

## Realistic environment (25 December 2026)

Visuals only: all 77 colliders (size, place, tag, layer, albedo) are identical to the scene before.
Rebuild with `DeskBuddy/D3/Make Environment Realistic`.

- **Props:** scanned walnut, floor, wall and plants (Poly Haven, CC0); full RGB keyboard with legends; modern mouse; mug with
  steam; curtains, shelf, posters, garden outside the window.
- **Monitor is live:** code being typed, the robot's real event log, a clock.
- **Light:** ray-traced bounce light (URP Surface Cache GI, traced in compute: the M1 has no ray-tracing hardware) and
  screen-space reflections, both URP previews. Only the view cameras use them.
- **Cost** (M1, 1692 x 930 Game view): Cinematic 29-35 ms (about 30 fps), Fast 23-24 ms (about 42 fps); before this change
  13-15 ms. `Shift+F7` switches; sped-up test runs use Fast by themselves.
- **Fixed on the way:** the post-processing volume was on a layer no camera reads, so its settings had never applied.
- **Checks** [`2026-12-25_1738`]: T1 0 falls in 30, T3 13 / 13 docked, T16 10 / 10, T22 0 falls.
- **Finding the phone (T7, trained detector): 6 / 10, below the 70 % target** [`2026-12-25_1811`]. It was 7 / 10 and 6 / 10 before,
  and 5 / 10 on the new look before retraining. Ten trials cannot separate these.
  - The labeller gave coloured distractor shapes the names of real objects (also in the first data set). Fixed.
  - Adapted on 600 new pictures: mAP50 0.899 -> 0.933 on 150 unseen ones; false phones 8 -> 3 (mostly the sheet of paper).
