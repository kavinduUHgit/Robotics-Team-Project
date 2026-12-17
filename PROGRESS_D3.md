# PerceptBot D3: progress log

Spec: `docs/PERCEPTBOT_D3_SPEC.md`. Branch `d3`. One commit per phase (`feat(d3-pNN): ...`).
DESKBUDDY history (phases 0–9 and the add-ons that followed) is in `PROGRESS.md`.

| Phase | Title | Status |
|---|---|---|
| P0 | Audit, branch, scaffolding | done |
| P1 | Robot swap + dock v2 | |
| P2 | Hardware simulation | |
| P3 | Firmware + safety v2 + watchdog + UART codec | |
| P4 | Motion + attention + docking v2 + primitives | |
| P5 | Face + expressions + clips + Expression Studio | |
| P6 | World updates + PBP v1 + Unity bridge + Offline mode | |
| P7 | Brain skeleton | |
| P8 | Voice pipeline | |
| P9 | LLM + persona + tools + memory + emotion tags | |
| P10 | Vision + photos + webcam mode | |
| P11 | Companion layer + games + comfort + notifications | |
| P12 | Control panel v2 + web dashboard | |
| P13 | Training pipelines | |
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
