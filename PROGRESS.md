# PerceptBot D2 / DeskBuddy: progress log

Spec: `DESKBUDDY_SPEC.md` (pasted into the Claude Code session). Phases run in order; each one ends with a git commit `Phase N: <title>`.

| Phase | Title | Status |
|---|---|---|
| 0 | Audit and setup | done |
| 1 | Hardware model (firmware layer) | todo |
| 2 | Brain and core behaviours | todo |
| 3 | Navigation and memory | todo |
| 4 | Commands, console and voice | todo |
| 5 | Perception ("find my phone") | todo |
| 6 | Companion features | todo |
| 7 | HUD polish and Demo Director | todo |
| 8 | Testing | todo |
| 9 | Documentation | todo |

---

## Phase 0: Audit and setup (done)

### What already existed (audit)
- Unity 6000.6.9f1, URP 17.6, **Input System only** (`activeInputHandler: 1`), so all input code uses `UnityEngine.InputSystem.Keyboard.current`, like `CameraSwitcher.cs` and `DiffDriveTest.cs`.
- **Enter Play Mode Options: domain reload is disabled.** Every static field in DeskBuddy code is reset with `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]`.
- Fixed Timestep 0.005 s (200 Hz), solver iterations 12/4: already set, and checked at boot by `DeskBuddyBootstrap`.
- Scene `Assets/DeskBuddy/Scenes/DeskBuddy.unity`, built by `Scripts/Editor/DeskBuddySceneBuilder*.cs`. Roots: `Environment` (Room, Desk, Props, Dock, Lighting), `Cameras` (PersonView, TopDown, FollowCam, RobotCamView + CameraSwitcher), `Systems` (TrialLogger, FallZone + FallDetector), `PerceptBot` (prefab instance).
- Desk top y = 0.75, x ∈ [-0.70, 0.70], z ∈ [-0.35, 0.35]. FallZone trigger at y = 0.4.
- **Prop positions differ from spec section 1.** The scene is kept as built (the spec says don't move things). Brain code never uses these numbers, because sensors find the props. Actual centres (x, z):

| Prop | Spec | Actual scene | Collider footprint (x; z) |
|---|---|---|---|
| Monitor | (0, 0.25) | (0, 0.25) | -0.285..0.285; 0.185..0.335 |
| Keyboard | (0.05, -0.05) | **(0, -0.255)** | -0.22..0.22; -0.321..-0.19, 3.3 cm tall |
| Mouse + pad | (0.42, -0.05) | **(0.42, -0.24)** | 0.295..0.545; -0.345..-0.135 |
| Mug | (0.42, 0.20) | (0.39, 0.22) | 0.35..0.46; 0.18..0.26 |
| Laptop (on the books) | (-0.45, 0.22) | (-0.54, 0.235), top at y 0.834 | |
| Book stack | (-0.60, 0.20) | (-0.54, 0.235) | -0.663..-0.414; 0.143..0.327 |
| Desk lamp | (-0.62, 0) | (-0.62, 0) | base -0.69..-0.55 |
| Plant | (-0.25, 0.26) | (-0.315, 0.285) | |
| Notebook + pen | (-0.25, -0.18) | (-0.47, -0.22) | |
| Phone | (0.28, -0.22) | **(0.23, 0.0)**, face down, 8 mm tall | |
| Pen cup | (0.25, 0.27) | (0.29, 0.27) | |
| A4 paper | (0.10, -0.25) | **(0, 0.06)**, 1 mm collider | |
| Paper ball / eraser | dynamic | (-0.30, -0.02) / (0.12, -0.10), Rigidbody | |
| Dock | (0.56, 0.22), faces -Z | (0.56, 0.22), yaw 180 (faces -Z) | plate 0.49..0.63; ramp from z 0.138 |

- Dock children: BasePlate (6 mm), EntryRamp_15deg, BackWall (inner face z = 0.268), IRBeacon (local z -0.046), Contact_L/R (world z 0.225), DockTrigger (trigger, Ignore Raycast layer), GuideRail_L/R (±8°), ChargeLED.
- PerceptBot: root ArticulationBody 0.31 kg, layer Robot. Wheel_L/R are revolute about X (positive target velocity = forward), at x = ∓0.042, y = 0.032 → track 0.084 m, r 0.032 m. Front/back skids (PM_Skid, μ 0.02), BodyCollider. Tyres use PM_Rubber (μ 0.9/1.0, combine Maximum).
- Sensors (robot local): SonarOrigin (0, 0.032, 0.057); CliffSensor_L/R (∓0.024, 0.010, 0.050); IRReceiver (0, 0.047, 0.058); RobotCam (0, 0.060, 0.053) → `RT_RobotCam` 640×480.
- `Packages`: com.unity.ai.inference 2.6.1 (Inference Engine) was already installed, as were uGUI 2.6 (which includes TextMeshPro) and ProBuilder.

### Done in this phase
- Added `com.unity.test-framework` 1.8.0 to `Packages/manifest.json`.
- `git init` in the project root (no repository existed). The existing `.gitignore` is used.
- Created all folders from spec section 3.
- Assembly definitions:
  - `Scripts/DeskBuddy.Runtime.asmdef`
  - `Scripts/Editor/DeskBuddy.Editor.asmdef`
  - `Tests/EditMode/DeskBuddy.Tests.EditMode.asmdef`
  - `Tests/PlayMode/DeskBuddy.Tests.PlayMode.asmdef`
- Core (`Scripts/Core`): `MotorRequest`, `DriveMode`, `Pose2D`, `RobotEvent`, `RobotEventType`, `EventBus`, `SimClock`, `SimRandom`, `RandomExtensions`, `ISensor`, `DeskBuddyBootstrap`.
- Config ScriptableObjects (`Scripts/Core/Config`, assets in `Assets/DeskBuddy/Config`): `RobotConfig`, `BatteryConfig`, `SensorConfig`, `SafetyConfig`, `NavConfig`, `BehaviourConfig`, `PersonalityConfig`, `VoiceConfig`, `SimConfig`, plus the root `DeskBuddyConfig`.
- Editor: `DeskBuddySoftwareInstaller` (menu **DeskBuddy/Install Robot Software**). It is idempotent, and the scene builder's `LinkReferences` calls it, so Build All never loses the software.
- `Systems` now has `DeskBuddyBootstrap`. It runs first, seeds `SimRandom`, sets up `SimClock` and checks Fixed Timestep.

### Config changes from the spec defaults
- `BatteryConfig.demoDrainMultiplier` = **30** (the spec suggests 8, but also says a demo battery should last about 4 minutes). At about 0.25 A average, 500 mAh lasts 2 h, so ×30 is needed to get about 4 min.
- `NavConfig.frontSpot` = **(0, -0.12)**, because in this scene the keyboard covers the spec's (0, -0.22).
- `NavConfig.dockPose` = (0.56, 0.195), heading 0. With the robot's charge pads 3 cm ahead of its centre, this puts them over the dock contacts at z 0.225.

### How to test
- Press Play: the console is clean and `EventBus.History` holds `BOOT`.
- `DeskBuddy/Install Robot Software` can be re-run safely.

### Known issues
- The existing scene-builder files are longer than 300 lines (`DeskBuddySceneBuilder.Environment.cs` is 816). They predate this spec and are left alone; all new code follows the rule.
- TextMeshPro needs its "Essential Resources" imported into `Assets/TextMesh Pro`, which is outside the allowed folders. The HUD therefore uses uGUI with the built-in `LegacyRuntime.ttf` font (see Phase 7).
