# PERCEPTBOT_D3_SPEC.md: PerceptBot D3 full-stack build specification

> Repo copy of the spec the team gave Claude Code (2026-12-17). Prose is lightly condensed; every number,
> table, list and acceptance check is kept. It supersedes `DESKBUDDY_SPEC.md` where they conflict.
> Deviations taken during the build are recorded in `PROGRESS_D3.md` and the ADRs, not edited in here.

**Purpose:** replace the D2 robot with the D3 model; give it simulated hardware, a firmware layer, a motion and
attention stack, an expressive face, a Python brain ("percy") with a local LLM, voice, vision and skills, a control
panel, training pipelines, tests and a viva demo. Unity is a **digital twin**: the brain talks to it through a HAL that
can be swapped for the real robot (Raspberry Pi 5 + Hailo-10H + RP2040).

## 0. How to work
### 0.1 Rules
1. Read this file, then `PROGRESS.md` and `PROGRESS_D3.md`; continue from the first unfinished phase (section 23).
2. Branch `d3`; commit after every phase, conventional message (`feat(d3-p05): ...`). Never rewrite history.
3. Inspect with MCP for Unity (scene, hierarchy, console); Game-view screenshots verify visual work.
4. Each phase ends with: no compile errors; no console errors in a 60 s Play run; its Done-when checks; `PROGRESS_D3.md`
   updated (done items, files, how to test, known issues, decisions); a git commit. Then go straight on.
5. Stop and ask only if: it would delete/overwrite the user's work; a paid service/account is needed; a required install
   fails 3 times; a decision changes the hardware design. Otherwise take the fallback, note it, keep going.
6. **No cheating:** firmware, motion stack and brain use only simulated sensors, own estimates and memory. Ground truth only
   in sensor simulators, `SimulationOracle`, gizmos and the synthetic-data labeller, with a comment at each access.
7. **Safety can never be bypassed:** no brain message, LLM tool, console command or UI button may disable the firmware
   safety layer, cliff veto, servo limits or watchdog. Review item: grep for any path that could.
8. Keep it runnable: after every phase D3 drives with WASD, stops at the desk edge and docks. The brain is optional:
   Unity runs fully in **Offline mode** with fallback behaviours.
9. Don't touch `CAD/` (read-only), files outside the project, the user's global Python/Homebrew/Unity settings (except
   installing packages listed here).
10. Credits: every downloaded model/voice/dataset/package → `Assets/DeskBuddy/ThirdParty/CREDITS.md` or
    `Brain/THIRD_PARTY.md` with URL and licence (academic use allowed).

### 0.2 Quality bar
- C#: namespaces `DeskBuddy.<Area>`; one class per file, < ~300 lines; `///` docs on public APIs; no magic numbers
  (ScriptableObject configs); interfaces for swappable parts; events; no `FindObjectOfType` in hot paths; no allocations
  in `FixedUpdate`; asmdefs `DeskBuddy.Runtime`, `.Editor`, `.Tests.EditMode`, `.Tests.PlayMode`.
- Python: 3.11, `uv` venv, `Brain/src/percy/…`, type hints, `ruff` + `mypy --strict` on core, `pytest` ≥ 70 % coverage on
  core, `structlog` JSON logs, `pydantic` v2 for every message/config.
- Docs: README per module; ADRs `docs/adr/NNN-title.md`; Mermaid diagrams.
- Root `Makefile`: `setup brain brain-dev test lint evals train-intent train-llm train-vision synth-data demo`.
- Privacy: `Brain/data/` git-ignored; raw audio never written unless debug recording is on.

### 0.3 Environment
macOS Apple Silicon, Unity 6 + URP, project `~/Robotics Team Final Project`, MCP for Unity. First mic/webcam use prompts
for permission (tell the user to click Allow). Small models by default. `perf.profile: laptop_low | laptop |
pi_realistic`; `pi_realistic` throttles the LLM to ~10 tok/s and STT to Pi-5 speed.

## 1. Mission and definition of done
LOOI-style desk companion: tracked base; thin OLED face on a 2-axis neck (pan ±90°, tilt −20°…+30°) with a camera;
2 mics, speaker, 8×8 ToF, 4 cliff ToF, 2 IR proximity, 4 touch pads, IMU, encoders, RGB LED bar, headlights;
Pi 5 + Hailo-10H + RP2040. Done means:
1. D3 replaced D2 in the scene with correct physics, pivots, sensors, materials; drives, pans, tilts, fiducial-docks,
   never falls (T1 = 0 falls).
2. Face: 14+ emotions, 40+ clips (face + neck + LEDs + sound), driven by events, mood and the LLM.
3. Brain connects over PBP: wake word, STT, fast intents, local LLM with tools, TTS; memory, timers, alarms,
   reminders, photos, room sensing, games, focus, attention. Every feature in section 15 passes its check.
4. Vision on Unity frames and Mac webcam: faces (detect + recognise), gestures, objects, photos, "what is this?", OCR.
5. Unity control panel + web dashboard show everything live and allow manual control.
6. Training pipelines with versioned artefacts + eval reports: intent classifier (required), LLM LoRA (run once),
   synthetic vision + detector (run once), wake word (documented).
7. Unity tests, brain tests, evals → CSV/Markdown KPI reports (section 19); `F1` runs a 4-minute viva demo with an
   offline fallback.
8. `CLAUDE.md`, ADRs, protocol docs, READMEs, project skills in `.claude/skills/`.

## 2. Starting point
Inputs: `Assets/DeskBuddy/Models/PerceptBotD3/PerceptBot_D3.fbx` (from `PerceptBot_D3_revC.zip`); `CAD/PerceptBot_D3/`
(STEP, README, blueprint PDF, renders; reference only); the DESKBUDDY scene/scripts/configs.

| Area | D2 | D3 | Action |
|---|---|---|---|
| Body | 0.31 kg, wheels | 0.46 kg, rubber tracks, 108 × 122 × 123 mm | Replace prefab (5) |
| Drive | 2 wheels, N20 + L298N | 2 tracks (2 sprockets each), N20 + encoders + DRV8833 | Track drive model (6.1) |
| Front ranging | HC-SR04 | VL53L5CX 8×8 ToF + 2× VCNL4040 IR | New; keep SonarHCSR04 for D2 regression |
| Cliff | 2–3 IR | 4× VL6180X ToF (FL, FR, RL, RR) | New |
| Docking | IR beacon | AprilTag + ToF final approach + pogo pins | New dock + FSM (8.6) |
| Head | none | pan + tilt servos, OLED face, camera, 2 mics | New |
| Touch | none | MPR121, 4 pads | New |
| IMU | none | ICM-42688 6-axis | New; fuse with odometry |
| Brain | C# only | C# motion/firmware + Python AI brain over PBP | Section 3 |
| HUD | uGUI | UI Toolkit control panel + web dashboard | Section 17 |
| Keep | safety veto, BehaviourArbiter, mapping, A*, T1–T10, DemoDirector, RandomDesk, SimClock | | Upgrade in place |

Keep the D2 prefab and scene as `DeskBuddy_D2_Legacy.unity`. Never delete it.

## 3. Architecture (digital twin)
Unity = BODY + WORLD: world (desk, props, dock, user avatar, room) → hardware sim (tracks, servos, ToF, IR, cliff, IMU,
touch, mic DoA, camera, OLED, LEDs, speaker, battery, thermal) → firmware 200 Hz (motor PID, servo profiles, SAFETY VETO,
watchdog) → motion + attention 50 Hz (odometry+IMU, ToF map, planner, docking, look-at, face tracking, primitives) → face
+ expression engine; control panel (UI Toolkit); PBP bridge (WebSocket client).
Brain "percy" (Mac now, Pi later): HAL (SimHAL = PBP/WebSocket, RealHAL = UART + Pi peripherals); audio (mic, VAD, wake,
STT, DoA, AEC, TTS); vision (faces, gestures, objects, VLM, OCR, photos); cognition (attention, dialogue, skills, memory,
persona, LLM tools); web dashboard (FastAPI :8080). Link: PBP v1 JSON + binary, `ws://127.0.0.1:8765`.
Firmware = RP2040; motion+attention = real-time stack on the Pi (C# here for physics access); brain = Python on the Pi.
The brain sends high-level actions; Unity executes them under its own safety and reports progress. **Never raw PWM.**
ADRs 001–007: digital twin + HAL; PBP instead of ROS 2; fiducial docking; Qwen2.5-1.5B via Ollama + Pi throttling;
procedural face; mood owned by Unity, timers/reminders/memory by the brain; webcam mode.

| Data | Owner | Others |
|---|---|---|
| Pose, sensors, safety, battery, servo angles, mood | Unity | brain reads telemetry |
| Timers, alarms, reminders, to-do, memory, people, photos, conversation | Brain | Unity displays |
| Current expression and clip | Unity FX | brain requests |
| Current high-level action | Unity action server | brain requests/cancels |

## 4. D3 hardware reference
### 4.1 Frames
Metres, +Y up, +Z forward, +X right; root on the ground under the footprint centre. FBX already in this frame, zero
rotations. `Neck_Pan` at (0, 0.0627, 0.026), rotates about local Y. `Head_Tilt` at (0, 0.0862, 0.036) world (local to
Neck_Pan (0, 0.0235, 0.010)), about local X, positive = look up. Sprockets about local X. Size 108 L × 122.4 W × 122.7 H mm;
hull top 0.055 m. Mass 0.46 kg, CoM (0, 0.031, 0.004). Sprocket axles x ±0.050, y 0.016, z ±0.036; lug-tip radius
0.016 m; belt width 0.012 m; track centres 0.100 m apart.

### 4.2 Mounts (body mounts in root space; head mounts local to Head_Tilt)
| Empty | Parent | Local position | Faces | Notes |
|---|---|---|---|---|
| Mount_ToF | root | (0, 0.032, 0.0518) | +Z, pitched −5° down | VL53L5CX |
| Mount_IR_L / _R | root | (∓0.019, 0.032, 0.0518) | +Z yawed ∓25° | VCNL4040 |
| Mount_Headlight_L / _R | root | (∓0.011, 0.032, 0.0518) | +Z | white LEDs |
| Mount_LED_0..7 | root | x = −0.013125 + i·0.00375, y 0.039, z 0.0518 | +Z | RGB bar |
| Mount_Cliff_FL/FR/RL/RR | root | (∓0.020, 0.0054, ±0.047) front z+ | −Y | VL6180X |
| Mount_Pogo_N / _P | root | (∓0.008, 0.0032, 0.047) | −Y | dock contacts |
| Mount_IMU | root | (−0.0339, 0.026, 0.0015) | | MotionBoard |
| Mount_Speaker | root | (−0.006, 0.030, −0.0495) | −Z | 28 mm |
| Mount_RoomSensor | root | (0, 0.024, 0.050) | | SHT45/SCD40/VEML7700 |
| TouchZone_Top | root | box 0.030×0.004×0.015 at (0, 0.0545, −0.0025) | | trigger |
| TouchZone_Left / _Right | root | box 0.004×0.020×0.044 at (∓0.060, 0.022, 0) | | triggers on pods |
| Mount_Camera | Head_Tilt | (0, 0.029, 0.01535) | +Z | IMX219 |
| Mount_Mic_L / _R | Head_Tilt | (∓0.022, 0.0335, 0.0116) | +Y | 44 mm baseline |
| FaceDisplay (quad) | Head_Tilt | (0, 0.006, 0.01632), scale (0.055, 0.0275, 1) | +Z (quad rotated 180° about Y) | between OLED glass z 0.0163 and cover glass z 0.01635 |
| TouchZone_Head | Head_Tilt | box 0.050×0.034×0.004 at (0, 0.009, 0.0085) | | back of the screen |
Verify every mount visually (gizmo spheres, TopDown + side screenshots); the mesh is the truth.

### 4.3 Actuators
| Actuator | Model | Simulate |
|---|---|---|
| Track motors ×2 | N20 6 V 150 rpm + magnetic encoder via DRV8833 | 2S 7.2 V; driver drop 0.3 V; no-load ≈ 170 rpm at 7.2 V; stall ≈ 0.12 N·m at sprocket; 1200 counts/sprocket rev; PWM deadband 12 %; max track speed ≈ 0.24 m/s, normal cap 0.15 |
| Pan servo | micro digital (ES9051, 4.3 g) | ±90° hard, ±88° soft; 360°/s commanded (max ≈ 600); accel 3000°/s²; deadband 1°; PWM res 0.5°; open loop; stall if blocked > 0.3 s |
| Tilt servo | same | −20…+30° hard, −19…+29° soft |
| OLED | SSD1309 128×64 mono SPI | 60 fps; white/cyan/amber; optional colour ST7789 320×240 30 fps |
| LEDs | 8× WS2812B-2020 + 2 white headlights | RGB per LED, global brightness, gamma 2.2 |
| Speaker | 28 mm 2 W, MAX98357A | 3D AudioSource, band-pass 300 Hz–8 kHz, max 85 dB SPL at 10 cm |

### 4.4 Sensors
| Sensor | Model | Simulate |
|---|---|---|
| Depth | VL53L5CX | 8×8, 45°×45°, 15 Hz (60 Hz 4×4), 0.02–4.0 m (2.5 m bright light), σ = 3 mm + 1.5 %, per-zone status (valid / no target / sigma fail) |
| Proximity | VCNL4040 ×2 | 0–0.20 m; counts ∝ albedo/d², `SurfaceAlbedo` (default 0.5, black plastic 0.08) |
| Cliff | VL6180X ×4 | 0–0.10 m, 50 Hz, σ 1 mm, cliff when > 0.020 m (desk ≈ 0.005) |
| IMU | ICM-42688-P | 200 Hz; gyro noise 0.0028 °/s/√Hz + bias walk; accel 70 µg/√Hz; tilt, picked-up, shake, bump |
| Encoders | magnetic ×2 | quantised; slip noise 1 % wood, 4 % paper |
| Touch | MPR121 (4) | pat < 300 ms, hold > 1 s, stroke ≥ 20 mm, mouse on TouchZones |
| Mics | 2× ICS-43434, 44 mm | simulated DoA (front/back ambiguous); real audio from the Mac in the brain |
| Camera | IMX219 | Unity Camera at Mount_Camera, 62.2° × 48.8°, 640×480 at 5–15 fps, photos 1640×1232 |
| Battery | 2S1P 18650 3500 mAh | 8.4 full, 7.2 nominal, 6.4 cutoff; sag |
| Thermal | Pi 5 SoC | R_th 4 °C/W, τ 60 s, ambient from room; fan at 50/60/67.5/75 °C; throttle 85 °C (LLM × 0.6) |
| Room | SHT45, SCD40, VEML7700 | temp, RH, CO₂, lux from `RoomEnvironment` |

### 4.5 Power (battery model)
| Brain state | Pi + Hailo W | Peripherals W | At battery W (÷0.9) |
|---|---|---|---|
| Sleep on dock | 2.5 | 0.4 | 3.2 |
| Idle companion | 5.0 | 1.5 | 7.2 |
| Listening + vision | 6.5 | 1.8 | 9.2 |
| LLM generating | 10.5 | 2.9 | 14.9 |
Motors +0.5–2.5 W driving; servos +0.1–0.6 W moving. Usable 21 Wh. Demo `SimClock` multiplier allowed but HUD shows "×N".

## 5. Robot swap (Phase 1)
1. Import FBX: Convert Units on, scale 1, Read/Write on, no colliders, no rig/animation, extract materials to
   `Materials/D3/`.
2. Verify bounds ≈ 0.108 z × 0.122 x × 0.123 y, zero rotations, pivots as 4.1. Screenshot. If off, stop and report.
3. URP/Lit materials:

| Material | Base | Metallic | Smoothness | Notes |
|---|---|---|---|---|
| Shell_LunarWhite | #ECEBE7 | 0 | 0.45 | subtle procedural PETG normal |
| Shell_Graphite | #2E3035 | 0 | 0.40 | |
| Accent_Orange | #FF7A1A | 0 | 0.40 | |
| Visor_Smoke | #0B0C10 | 0 | 0.95 | transparent α 0.55 (Face_Glass, Sensor_Visor) |
| Rubber_Black | #101012 | 0 | 0.15 | |
| Sprocket_Grey | #5A5C61 | 0 | 0.35 | |
| Steel | #B4B6BA | 1 | 0.70 | |
| PCB_Green / Black / Blue | #1A6B38 / #121214 / #1E4FA3 | 0 | 0.60 | |
| Chip_Black | #0D0D0D | 0 | 0.50 | |
| Aluminium | #C8CACC | 1 | 0.55 | |
| Battery_Wrap | #2C6FD1 | 0 | 0.75 | |
| Copper / Gold | #B87333 / #D9AE40 | 1 | 0.70 | |
| Speaker_Black | #1A1A1C | 0 | 0.20 | |
| Servo_Blue | #264DB3 | 0 | 0.40 | |
| OLED_Glass | #050507 | 0 | 0.95 | |
| LED_White / LED_RGB | emissive, runtime | | | |
| Lens_Glass | #0D1420 | 0 | 0.98 | |
4. Prefab `Prefabs/PerceptBotD3.prefab`, ArticulationBodies, movable root `PerceptBot_D3`: mass 0.380, CoM (0, 0.031,
   0.004), inertia of a 0.10 × 0.055 × 0.10 box, damping 0.05; compound box hull (bottom y 0.004) + pod capsules; **only
   track wheels touch the ground.** Each track = 4 revolute wheel links (local X) driven together: the two sprocket
   pivots + 2 road wheels at z ±0.012; each 0.004 kg, SphereCollider r 0.016, `PM_TrackRubber` (0.95/1.05, Max). Visual
   sprockets follow; belt static with a scrolling procedural tread. Neck_Pan revolute about Y (anchor rotated), ±90°,
   stiffness 2000, damping 40, force limit 0.08 N·m, 0.012 kg; Head_Tilt about X, −20…+30°, same drive, 0.030 kg. Servo
   targets only from `ServoModel`. Layer `Robot`, self-collision ignored, root tag `Robot`.
5. Mounts (4.2) + `FaceDisplay` quad: `FaceDisplay_Mat` unlit emissive, point-filtered `FaceRT` 128×64, layer Robot.
   Face readable through the smoked glass from PersonView (screenshot).
6. Lights: 2 spots at headlights (4000 K, 0.6 m, 40°, off); 8 emissive LED quads, each a 0.05 m point light at 10 %
   (one light for the bar if perf drops).
7. Scene swap: D3 at the D2 start pose; update cameras, HUD, DemoDirector, TestRunner, FallDetector, SimulationOracle;
   save old as `DeskBuddy_D2_Legacy.unity`; FollowCam targets D3; add `FaceCam` (key 5) 0.25 m in front of the face.
8. Dock v2 in the same phase; odometry-only docking OK until Phase 4.
**Done when:** sits without jitter, WASD drives and turns on the spot; neck moves with I/J/K/L within limits; face quad
shows a test pattern through the glass; legacy scene works; screenshots in `docs/screenshots/p01_*.png`.

## 6. Hardware simulation (Phase 2) — `Scripts/Hardware/`
Every device: `IDevice { Id; Health }`; sensors also `ISensor<TReading>` (`Latest`, `Timestamp`, `OnReading`). Params in
`HardwareConfig_D3.asset`.
1. TrackDrive: DC motor per side (V = I·R + k·ω; τ = k·I; gearbox η 0.65); H-bridge deadband, PWM, current limit; encoder
   from joint angle with quantisation + slip noise; wheel drive velocity mode; current → battery.
2. Battery: SoC + voltage curve, sag (R 0.12 Ω), dock charging CC 1.5 A to 8.4 V then CV taper; INA219-style reading.
3. ServoModel ×2: trapezoidal profile (4.3 limits), deadband, PWM quantisation, writes the drive target, 0.15 W while
   moving, exposes **commanded** angle only (`TrueAngle` for the Oracle).
4. ToF8x8: 3×3 sub-rays per 5.6° zone, nearest valid hit, noise, status; lux > 2000 → 2.5 m; `float[64]` mm, `byte[64]`
   status, mode 8×8 15 Hz / 4×4 60 Hz. **Floor model:** sensor 32 mm up, −5° pitch: precompute expected flat-desk
   distance per zone; `delta = measured − expected`; delta < −15 mm → obstacle (catches the 25 mm keyboard); no return or
   delta > +40 mm in the bottom row → drop-off ahead.
5. IRProximity ×2: counts = 4000·albedo·(0.02/d)², 0–65535, noise, 20 Hz. `SurfaceAlbedo` on props (mug 0.6, keyboard
   0.08, paper 0.9, monitor 0.1, plant 0.3).
6. Cliff ×4: down rays 50 Hz, 0.5 % false readings, firmware debounce 2 of 3.
7. IMU: from the root body (velocity derivative + gravity), noise, bias walk, 0.01 °/s/°C drift; events picked_up
   (|a| off by > 0.3 g for > 200 ms with all cliffs far), shake (> 3 reversals in 1 s), bump (jerk spike), tilt_deg.
8. Encoders: counts per track, track speeds.
9. Touch: mouse raycast on TouchZones; click < 300 ms pat, hold > 1 s, drag ≥ 20 mm stroke (direction), double_tap;
   console hooks; boolean per pad, 20 ms debounce.
10. Mics/DoA: `VoiceSourceSim` at the avatar's mouth; when speaking (`T` or brain VAD) azimuth relative to the head + σ 8°;
    report θ and 180°−θ with confidences; noise level dB SPL.
11. Camera: `RobotCamera` at Mount_Camera; `RT_RobotCam_Stream` 640×480, `RT_RobotCam_Photo` 1640×1232 on demand; light
    noise overlay; shutter (`X` or brain) → black, `shutter_closed=true`.
12. OLED: `FaceRT` 128×64 R8 point; `colourMode` → 320×240 RGBA.
13. LEDs: `SetPixel(i, rgb)`, `SetAll`, `SetBrightness`, `SetHeadlights(level)`.
14. Speaker: AudioSource at Mount_Speaker (spatial 1, min dist 0.1, filter chain); TTS WAV, chirps (`ChirpSynth`), alarms;
    amplitude envelope for talking eyes.
15. Thermal: SoC temp from power state, fan, throttle flag.
16. Health OK/DEGRADED/FAILED; console fault injection `fault tof dead`, `fault cliff_fl stuck`, `fault servo_pan stall`.
**Done when:** gizmos for every device (ToF frustum + zone hits by delta, cliff rays, IR cones, DoA arrow, camera
frustum); `HardwareSelfTest` (menu + console `selftest`) prints pass/fail; EditMode tests for each device's maths.

## 7. Firmware (Phase 3) — `Scripts/Firmware/`, 200 Hz in FixedUpdate (physics 0.005 s, 1:1)
1. MotorController: per-track PI from encoders (anti-windup), input track speeds m/s, output PWM; accel limit 0.8 m/s²;
   jerk smoothing.
2. ServoController: soft-limit clamp, rate limit, `PoseGuard` table, stall flag on over-current proxy.
3. **SafetyVeto v2** (small, fully tested), in priority order:
   1. E-STOP latched (Space, `estop`, button) → motors 0, servos hold, LEDs red.
   2. Watchdog: motion stack misses 3 ticks, or (brain owns an action) brain heartbeat > 1.0 s → cancel brain actions,
      decelerate to 0 within 0.2 s, face `disconnected`, **Offline mode**.
   3. Cliff (any of 4, 2/3 debounce): stop. Front → forced 30 mm reverse only if both rear clear; rear → forced 30 mm
      forward only if fronts clear; then lock motion toward the hazard until heading changes > 60°.
   4. ToF drop-off (bottom row): slow to 0.05 m/s, request a cliff check.
   5. Obstacle: centre 4×2 zones delta < −15 mm closer than 0.06 m, or IR above threshold, moving toward it → block
      forward; < 0.12 m → cap 0.05 m/s.
   6. Picked up / tilt > 25° → motors off, servos relaxed, face `scared`/`wee!`.
   7. Stall (PWM > 40 % and encoder < 10 % for > 0.4 s) → stop, `STALLED`.
   8. Battery < 6.6 V warn; < 6.4 V shutdown (save-memory request, face `sleepy`, motion off).
   9. Thermal SoC > 85 °C → ask brain for `laptop_low`, face `hot` overlay.
   10. Speed caps: normal 0.15, careful 0.08 (unknown map / near edge), docking final 0.03.
   Every veto emits `SafetyEvent {rule, detail, ts}` to telemetry and the panel log.
4. Telemetry packer: `telemetry` and `sensors` PBP payloads at configured rates.
5. `docs/firmware_protocol.md`: binary UART (COBS, CRC-16/CCITT, 1 Mbaud, IDs mirroring PBP); codec in C#
   (`Firmware/Protocol/UartCodec.cs`) and Python (`percy/hal/uart_codec.py`) with shared golden vectors.
**Done when:** ≥ 25 table-driven veto cases pass; holding W toward the edge from 20 random poses never falls (quick T1);
killing the bridge stops a brain-driven move within 1.0 s.

## 8. Motion and attention (Phase 4) — `Scripts/Motion/`, `Scripts/Attention/`, 50 Hz (planner event-driven)
1. State estimation: odometry + IMU gyro yaw (complementary filter or small EKF); pose x, z, yaw + covariance;
   re-localise when docked; drift vs Oracle on the minimap.
2. Mapping: OccupancyGrid (2 cm) from ToF zone rays (floor model ignores desk returns); cliffs mark edges; slow decay.
3. Planning: A* with robot radius 0.065 m, edge margin 0.05 m; pure pursuit lookahead 0.06 m; replan when blocked.
4. Action server (ROS-action style): id, type, args, priority, timeout, cancel token; feedback + result; one motion
   action at a time (pre-empted by priority); neck/face in parallel. Motion: `drive_velocity, move_distance, turn_angle,
   goto_point, goto_named, come_here, explore, dock, undock, spin, stop`; neck: `look_at, track_face, neck_pose`;
   choreography: `play_clip, dance`; vision: `scan_for`.
5. Look-at: compute pan/tilt; eyes lead (~80 ms); neck follows (critically damped, 4 Hz); |pan| > 70° → body turns to
   bring target within ±30° and neck recentres; idle micro-saccades; hysteresis 2°.
6. Docking v2: SEARCH (pan sweep ±90°, then body turns) → ACQUIRE (simulated tag detector: project corners, occlusion,
   1.5 px noise, pose) → ALIGN (point 0.18 m out on the axis) → APPROACH (visual servo 0.06 m/s, tilt down) → FINAL (tag
   leaves FoV: ToF to back wall + odometry, 0.03 m/s) → CONTACT (pogo) → CHARGING (re-localise). Timeouts each step;
   back off 0.08 m and retry ≤ 3; record lateral/yaw error via the Oracle.
7. Primitives (`Scripts/Motion/Primitives/`, params in `PrimitiveConfig`): head `nod_yes, shake_no, maybe, look_around,
   look_down_at_desk, stretch, shy_turn`; body `wiggle, happy_bounce, startle_back, dizzy, peek_edge, spin_360,
   dance_step_[a-d], bow`.
8. Attention manager (C#): per-frame salience — voice DoA (high, decays 2 s), face (high), touch (very high, 1 s),
   moving object (medium), brain target (configurable), idle points (low); brain overrides with look_at/track_face; HUD
   shows target + score.
9. `BehaviourArbiter` gets a `BrainAction` layer below safety, above autonomous. Offline keeps all DESKBUDDY behaviours.
**Done when:** looks at the avatar on `T` and follows it with `,`/`.`; docks from 20 random poses ≥ 95 % (quick T3);
`nod_yes`/`shake_no` readable (frame capture).

## 9. Face, expression, choreography (Phase 5) — `Scripts/Face/`, `Scripts/Choreography/`
1. Procedural eyes into `FaceRT` (< 0.3 ms): per eye centre, size, corner radius, upper-lid angle/height, lower lid,
   pupil offset, squash/stretch, slant, brightness; global spacing, tilt, glow (colour), scanline flicker; Poisson blinks
   (mean 4 s, 10 % doubles, slower when sleepy); blend any two `EyePose`s with easing; gaze from look-at; talking squash
   2–6 % with the TTS envelope + slight bounce.
2. 1-bit overlays (`Art/FaceSprites/`, programmatic first): hearts, Zzz, sweat, "?", "!", rain cloud, sparkles; music
   notes, thermometer, battery levels, mic-off, camera, Wi-Fi off, digits 5×7 and 8×16, timer ring; thinking dots; arrows.
3. Modes: `eyes, clock (time + date + room temp), timer, icon+caption, text (2 lines scrolling), photo_countdown, qr
   (version-2 QR at 2 px/module), game, disconnected / sleeping / error`.
4. Emotions (ScriptableObjects in `Data/Emotions/`): happy, curious, listening, thinking, surprised, scared, sleepy, sad,
   annoyed, love, excited, confused, proud, focused + neutral, bored, shy, determined. Each: eye params, idle animation,
   LED colour/pattern, default chirp.
5. `ExpressionClip` (≤ 6 s; tracks: face keys, neck keys rel/abs, body primitive triggers, LED keys, sound cues, markers
   back to the brain; interruptible at marks; priority + additive neck layering). ≥ 40 clips:
   greet_hello, greet_welcome_back, greet_morning; react_pat, react_stroke_purr, react_poke_annoyed, react_pickup_wee,
   react_shake_dizzy, react_edge_scared; answer_yes, answer_no, answer_maybe, answer_dont_know; listen_start, listen_end,
   think_loop, speak_idle; timer_done, alarm_ring, reminder_nudge, focus_start, focus_end_proud, break_stretch;
   photo_countdown, photo_snap; found_it, searching, confused_repeat, low_battery, going_home, charging_content,
   waking_up, falling_asleep; celebrate, dance_short, bored_sigh, shy, love, hot_overheat, cold_brr, disconnected,
   error_oops.
6. `Window > DeskBuddy > Expression Studio`: play emotions/clips in Edit mode, scrub, tweak, save, export 4 s PNG/GIF to
   `docs/expressions/`.
7. API: `FaceController.SetEmotion(name, intensity, duration)`, `PlayClip(name)`, `SetMode(mode, args)`,
   `ShowOverlay(sprite, duration)`, `SetGaze(vec2)`, `Caption(text, seconds)`; all reachable from PBP and the console.
8. MoodModel (energy, curiosity, social) modulates baseline emotion, blink rate, gaze wander, clip weights; Unity-owned,
   in telemetry.
**Done when:** Expression Studio plays all clips; screenshot grid of the 14 emotions; command → first changed pixel
< 50 ms (T12).

## 10. World (dock in Phase 1, rest Phase 6)
1. `Prefabs/Dock_D3.prefab` at (0.56, 0.75, 0.22), approach +Z: base 140 × 90 × 4 mm, 12° ramp, flared 6 mm rails
   (LunarWhite + Orange); contact pads dock-local (±0.008, 0.004, 0.047); back wall 6 mm at z 0.057; AprilTag 36h11 id 0,
   30 mm, centred at height 0.045 on the wall's front; status LED green when charging; `DockTrigger`; old IR scripts
   disabled.
2. `Prefabs/UserAvatar.prefab`: low-poly seated person (head + eyes, neck, torso, arms on desk) in a chair at the front;
   head at the PersonView position; culled from PersonView, visible to RobotCam/TopDown/FollowCam. `,`/`.` slide ±0.4 m;
   `U` present/away; `T` speaking → VoiceSourceSim. Webcam mode: head x/y follows the real face.
3. `ToyCube` 40 mm orange, light, `DetectableObject` `toy`. Mug, phone, keyboard, plant, book, laptop all labelled +
   `SurfaceAlbedo`.
4. `RoomEnvironment`: temp 21 °C ± 1.5 daily (SimClock); window (`Y`) −0.15 °C/min toward 12; RH 45 ± 5 (rises with a
   rainy profile); CO₂ 420 outdoors, +25 ppm/min with user present + window closed, −8 %/min toward outdoor when open;
   lux = sun + lamp (`B`) + monitor, sampled by a 16×16 render at Mount_RoomSensor at 2 Hz; noise 35 dB + brain mic;
   datasheet noise (SHT45 ±0.1 °C ±1 % RH, SCD40 ±50 ppm, VEML7700 ±5 %).
5. Lighting presets Morning, Day, Evening lamp, Night (`F7`).

## 11. PBP v1 (Phase 6)
`ws://127.0.0.1:8765/pbp`; brain = server; Unity = client, backoff 0.5–5 s, Offline while disconnected. Packages:
NativeWebSocket (`https://github.com/endel/NativeWebSocket.git#upm`), `com.unity.nuget.newtonsoft-json`.
Text = JSON envelope `{"v":1,"t":"telemetry","id":"u-000123","ts":1765966800123,"src":"unity","p":{}}` (ts = sim ms);
binary = 4-byte BE header length + JSON header + payload. Schemas `Protocol/schemas/*.schema.json`, docs
`Protocol/PBP_v1.md`, examples `Protocol/examples/*.json`; both C# and Python parse + round-trip every example; a change
= schema + examples + both DTOs + both tests in one commit.

Unity → Brain: `hello` (robot, sim, fw_version, caps {sensors, actions, emotions, clips, face_modes}, config hash);
`telemetry` 10 Hz (pose {x,z,yaw,cov}, vel {v,w}, neck {pan_cmd,tilt_cmd}, battery {v,pct,ma,charging,docked}, soc_temp,
fan, throttle, mood {energy,curiosity,social,label}, safety {estop, active_vetoes}, mode, active_action,
attention_target, user {present, doa [{az,conf}], head_pos?}, room {temp_c,rh,co2,lux,noise_db}, sim_time_scale);
`sensors` 10 Hz (tof {mode,mm,status,delta}, ir {l,r}, cliff {fl,fr,rl,rr}, imu {ax..gz,tilt}, enc {l,r}, touch
{head,top,left,right}); `event` (touch.pat/stroke/hold/double_tap, cliff, dropoff_ahead, obstacle, bump, picked_up,
put_down, shake, docked, undocked, charge_full, battery.low/critical, veto, stall, user.present/away/speaking,
shutter.closed/open, thermal.throttle, fault); `action.feedback`/`action.result` (action_id, status
accepted/running/succeeded/failed/cancelled/preempted, progress, detail, metrics); `frame` binary (stream robotcam, w, h,
jpeg, seq, ts, neck, cam_pose; q 80); `photo` binary (request_id, w, h; q 92); `speak.state` (utterance_id,
started/finished/interrupted, amp_env?); `ui.input`.
Brain → Unity: `hello.ack`; `heartbeat` 5 Hz (drives the watchdog); `action.request` (action_id, type, args, priority
0–100, timeout_s, source voice/llm/skill/ui/schedule); `action.cancel`; `face` (op emotion/clip/mode/overlay/caption/gaze);
`led` (solid/breathe/chase/rainbow/progress/off, colour, speed, brightness, seconds); `headlights`; `speak` binary
(utterance_id, text, emotion, sample_rate, wav, interruptible); `speak.stop`; `sound`; `subscribe` (stream, fps, w, h);
`photo.request` (request_id, res stream/full, flash, countdown_s); `mood.nudge`; `config.set` (whitelist: volume, colour
mode, sim time scale, privacy flags; **never** safety); `ui` (toast, panel {timers, alarms, reminders, chat_line,
transcript, intent, latency}); `vision.results` (detections, gestures, tag_poses).
Rules: unknown fields ignored; unknown `t` logged once; ≤ 2 MB/message; frames ≤ 15 fps; unacked action requests time
out at 2 s; localhost by default, LAN needs a token in `hello`.

## 12. Brain "percy" (Phase 7)
Layout: `Brain/{pyproject.toml, uv.lock, README.md, THIRD_PARTY.md, config/default.yaml, config/profiles/*.yaml,
src/percy/{app.py, bus.py, config.py, logging.py, clock.py, hal/{base,sim_hal,real_hal,uart_codec}.py,
protocol/{models,codec,binary}.py, audio/{mic,vad,wakeword,stt,tts,aec,voicefx,doa}.py,
dialogue/{manager,intents,intent_clf,persona,llm,tools,emotion_tags}.py + prompts/, skills/{base, registry, timers, alarms,
reminders, todo, notes, clock, robot_control, photo, room, status, memory_skill, focus, games/*, find_object, what_is_this,
read_text, music, weather, notifications, system, smalltalk}.py, memory/{store,vectors,people,summariser,privacy}.py,
vision/{pipeline,sources,faces,gestures,objects,vlm,ocr,tags,tracker}.py, attention/{manager,presence}.py,
web/{server.py, static/, templates/}, metrics/{latency,recorder}.py}, tests/{unit,contract,integration,evals},
training/{intent,llm,wakeword,vision}, models/ (ignored), data/ (ignored)}`.
Deps: core websockets fastapi uvicorn pydantic pyyaml structlog numpy typer apscheduler python-dateutil dateparser; audio
sounddevice, silero-vad (onnxruntime) or webrtcvad, openwakeword, mlx-whisper (fallback faster-whisper), piper-tts, scipy,
speexdsp (optional); LLM ollama; memory fastembed (bge-small-en-v1.5); vision opencv-python (YuNet + SFace), mediapipe,
ultralytics, onnxruntime, rapidocr-onnxruntime, pupil-apriltags, qrcode; dev pytest pytest-asyncio pytest-cov hypothesis
ruff mypy. Fallback if an install fails; never block on optional packages.
Runtime: one asyncio process, bus topics (`audio.wake`, `audio.transcript`, `dialogue.reply`, `robot.telemetry`,
`robot.event`, `vision.detections`); heavy inference in pools; HAL (`telemetry/sensor/event streams`, `request_action()`
→ ActionHandle (await, feedback, cancel), `face() led() speak() sound() photo() subscribe_camera()`); SimHAL over PBP;
RealHAL stubbed with UART codec + documented NotImplemented. 5 Hz heartbeat; `GET /health`; module states
available/degraded/off (LLM down → fast intents; STT down → typed text; vision down → DoA only). `trace_id` per
interaction with timestamps (wake, VAD end, STT, intent, LLM first token, TTS first audio, Unity playback, action
started) → `data/metrics/latency.jsonl` + waterfall on both panels.

## 13. Voice (Phase 8)
Mic 16 kHz mono, 20 ms frames, 10 s ring; level → `noise_db`. Silero VAD 0.5, min speech 250 ms, hangover 600 ms
(adaptive 400–900). openWakeWord `hey_jarvis` placeholder (threshold 0.5, refractory 2 s) until `hey_percy.onnx`; also
push-to-talk (`V` → `ui.input`) and console. On wake: `listen_start` clip, LED purple breathe, `look_at doa` within
300 ms, gate opens. Follow-up window 5 s after speaking (LED dim purple). STT mlx-whisper base.en (small.en on laptop),
fallback faster-whisper base.en int8; partials to panels; text, confidence, language, duration; pi_realistic adds
whisper.cpp Pi-5 latency (≈ 0.5× real time) as a labelled sleep. Half-duplex by default (gate while speaking except
energy-normalised wake channel); optional speexdsp AEC; wake word or "stop" during speech → `speak.stop`. Piper British
voice (listening-test alba / alan / jenny_dioco; ADR); voice FX +3 semitones, 30 Hz ring-mod 8 %; sentence streaming;
WAV via `speak`; 100 Hz amplitude envelope. Whisper mode 22:00–07:00 or "speak quietly": volume 40 %, dimmer eyes,
shorter replies. Mute (`M`/button/"stop listening") stops capture, LED red dot, MUTED; wake-word-only mode; no audio
stored unless `debug.record_audio`.
Budgets (T13): wake → listening face < 150 ms; end of speech → fast-path action < 800 ms; end of speech → first TTS
audio < 2.5 s laptop, < 4.5 s pi_realistic.

## 14. LLM, persona, tools, memory (Phase 9)
Flow: fast intents (port C# IntentParser + classifier) → conf ≥ 0.75 → skill directly; else LLM with tools; emotion
tagger strips `[happy] [nod] [shake] [think]` and turns them into `face`/`action.request` timed per sentence; last 6
turns + running summary; slot-filling pending 20 s.
Ollama `qwen2.5:1.5b` (alternatives llama3.2:1b, qwen2.5:3b, percy-qwen2.5-1.5b); check pulled, warm up, keep_alive 30m;
temperature 0.6, top_p 0.9, max 160 tokens, stop sequences; pi_realistic 10 tok/s.
Persona `dialogue/prompts/persona.md`: Percy — small, curious, kind, slightly cheeky, proud of tracks and neck, British;
1–2 short sentences; never claims unconfirmed actions; "I'm not sure" over invention; no medical/legal/financial advice;
≤ 2 emotion tags; knows its body and that it is offline; respects privacy; refuses unsafe requests playfully; system +
context ≤ 900 tokens. Context: time/date, who is present, room temp/CO₂/lux, battery, mood, top-3 timers/alarms/
reminders, top-5 memories, camera top-3 labels, focus/privacy modes.
Tools (top 6 by embedding similarity + always `express`, `remember`): `set_timer(label, seconds)`,
`cancel_timer(label?)`, `list_timers()`, `set_alarm(time, label?, repeat?)`, `set_reminder(text, when? | trigger
on_return)`, `todo_add/list/done`; `move(action, args)`, `look_at(target)`, `gesture(name)`, `express(emotion,
intensity)`; `take_photo(countdown_s, group?)`, `find_object(label)`, `describe_view()`, `read_text()`; `room_status()`,
`robot_status()`; `remember(fact, about?)`, `recall(query)`, `forget(what)`; `start_focus(minutes)`, `stop_focus()`,
`play_game(name)`, `play_music(query)`; online only: `get_weather(when)`, `web_search(query)`. Guardrails: validated
args; motion via the action server; safety/privacy-off/system settings only via explicit fast-path commands; OCR/VLM/web
text wrapped as `<untrusted_text>`.
Memory SQLite: people, facts (embedding, importance, created, last_used), events, reminders, timers, alarms, todos,
photos, conversations. Retrieval cosine × recency × importance → top 5. After each conversation the LLM proposes ≤ 3
facts (stored if similarity < 0.9). Nightly summariser 03:00 sim. "forget my face", "forget everything about me", "what
do you know about me"; JSON export; retention 30 days (summaries kept).

## 15. Feature matrix (Phases 9–11)
| # | Feature | Accept |
|---|---|---|
| F1 | Wake + listen + turn to speaker | faces avatar ±10° within 1.0 s, 9/10 |
| F2 | Small talk + Q&A | ≥ 90 % on-persona, ≤ 2 sentences default |
| F3 | Emotion from replies | 100 % tags stripped; face within 50 ms of sentence start |
| F4 | Yes/no body language | nod/shake on ≥ 90 % of yes/no answers |
| F5 | User says yes/no or nods | spoken or head-gesture yes/no resolves pending questions |
| F6 | Timers (multiple, named) | ±1 s at scale 1; ring; `timer_done` + sound |
| F7 | Alarms | fires on sim time; snooze 9 min; persists over restarts |
| F8 | Reminders (time / presence) | presence reminder within 5 s of `user.present` |
| F9 | To-do and notes | CRUD via voice and dashboard |
| F10 | Clock/standby face | time + room temp when docked and idle > 60 s |
| F11 | Take a photo | frames face ±8° before shutter; saved; gallery |
| F12 | Gallery via QR | QR opens `http://<host>:8080/photos/<id>` |
| F13 | Greet by name | ≥ 95 % on 5 enrolled people (webcam) |
| F14 | Follow face | RMS < 5° at 0.3 m/s (T11) |
| F15 | Gesture commands | ≥ 90 % on 40 webcam samples; palm stop < 500 ms |
| F16 | Find my things | ≥ 80 % in 10 trials |
| F17 | What is this? (VLM moondream / qwen2.5vl:3b) | sensible in ≤ 6 s |
| F18 | Read this (RapidOCR) | ≥ 90 % chars on 10 cards |
| F19 | Room status | matches RoomEnvironment within noise |
| F20 | Comfort nudges (CO₂ > 1200, temp < 18) | ≤ once / 30 min; not during focus |
| F21 | Auto-brightness + lights-off sleep | follows lux; sleeps < 5 lux for 2 min |
| F22 | Focus timer | docks, dims, blocks non-urgent; `focus_end_proud` + break |
| F23 | Break/hydration nudges (50 min presence) | snoozable; respects DND |
| F24 | Morning briefing | greets, reminders/alarms/battery/room; weather online |
| F25 | Do not disturb | mic muted, LEDs off, reminders held until "I'm back" |
| F26 | Notifications bridge (`/notify`) | turns to user, icon, content not read unless asked |
| F27 | Robot control by voice | ≥ 95 % intent accuracy; actions succeed under safety |
| F28 | Mood and idle life | visible change over 10 min neglect vs interaction |
| F29 | Pet mode | right clip within 100 ms per event |
| F30 | RPS | fair; score; best of 3 |
| F31 | Simon says (head moves) | ≥ 80 % detected |
| F32 | Staring contest (EAR) | ≥ 90 % blink detection |
| F33 | Reaction tap | measures ms; high score |
| F34 | 20 questions / trivia / riddles | coherent over 20 turns; nods/shakes |
| F35 | Hide and seek (toy cube) | ≥ 70 % within 90 s |
| F36 | Dance to music (librosa onsets) | on the beat ±80 ms |
| F37 | Music playback (`data/music/`) | play/pause/volume by voice |
| F38 | Battery care | announces, docks, `charging_content`; never dies mid-desk |
| F39 | Thermal care | `laptop_low`, `hot_overheat`, recovers |
| F40 | Privacy controls | mic truly off; shutter icon; forget removes data |
| F41 | Weather / web search (optional, Open-Meteo) | works online; clean refusal offline |
| F42 | Voice ID (stretch) | ≥ 90 % on 3 voices |
| F43 | Remote control page `/drive` | joystick + camera, safety applies |
| F44 | Offline fallback | all DESKBUDDY behaviours + typed intents |

## 16. Vision (Phase 10)
Sources `unity` (PBP 640×480 8 fps) / `webcam` (OpenCV 15 fps); switch via dashboard/config/console; webcam mode drives
the avatar head. Faces YuNet 8–15 fps, SFace 128-d, cosine 0.36, IoU+embedding tracker, enrolment "remember my face"
(5 guided captures). Gestures: MediaPipe recognizer (thumbs up/down, open palm, victory, pointing, fist), wave from
x-oscillation, RPS from landmarks, nod/shake + blink from Face Mesh. Objects: YOLO (yolo11n/yolov8n ONNX), COCO → robot
vocab (cup→mug, cell phone→phone), custom `toy`/`dock`, last-seen memory. VLM moondream (qwen2.5vl:3b laptop), on
demand, child-friendly, untrusted. OCR RapidOCR on full-res, read aloud, untrusted. AprilTag pupil-apriltags in
webcam/real mode. `docs/hailo_port.md`. Privacy: shutter/privacy → no frames processed; templates only after
enrolment; camera icon whenever frames are analysed.

## 17. Control panel v2 (Phase 12)
Unity UI Toolkit (`UI/ControlPanel.uxml/.uss`): panels #0E1116 @ 85 %, radius 8, accent #FF7A1A, text #E9EEF5, muted
#8FA3B8, good #3DDC97, warn #FFC145, bad #FF5A5F; Inter/Roboto with licence. `Tab` Full → Debug → Minimal → Off.
Top bar (name, mode chip ONLINE/OFFLINE/DEMO ×N, brain link + RTT, battery, SoC temp + fan, room, mic state, camera state,
sim clock). Left: ToF heatmap with obstacle/drop-off outlines, IR bars, cliff indicators in a footprint, IMU tilt +
picked-up, encoders, touch pads, mic level + DoA. Centre-left: face mirror 4× + pixel grid, emotion/clip, neck widget
(draggable pan/tilt dials, limits shaded), mood bars, active action + progress, attention target + score. Centre-right:
robot camera + boxes/names/gestures/tag pose, webcam badge, Take photo. Right: transcript, intent + confidence, tools,
streaming LLM, spoken text, latency waterfall. Bottom: timers/alarms/reminders with cancel, colour-coded event log,
minimap (occupancy, path, estimated vs true pose). `` ` `` command palette with autocomplete; `H` help. ≤ 15 Hz updates,
≥ 60 fps.
Web dashboard (FastAPI, `http://localhost:8080`): Live (camera, face PNG stream, chat, quick actions, joystick), Skills,
Timers & Alarms, Memory (people, facts, export, forget), Photos, Settings, Metrics, Logs; Photos/Live mobile-friendly
over LAN with token.

## 18. Training (Phase 13)
Each pipeline: README, `data_card.md`, deterministic make target, outputs `Brain/models/<name>/<YYYYMMDD-HHMM>/` +
`metrics.json`, `models/registry.yaml`.
1. Intent classifier (required): ~35 intents × 15 hand seeds (British phrasings, typos) → ~60/intent via templates +
   local qwen2.5:3b paraphrasing, deduplicated; 300 out-of-scope → `llm`. bge-small embeddings + logistic regression,
   isotonic calibration. Eval 20 % held out + 150 hand-written never-trained test set; targets accuracy ≥ 95 %, OOS recall
   ≥ 90 %; confusion PNG, errors CSV. Output `intent_clf.joblib` + `labels.json`.
2. LLM LoRA (run once, MLX): ~1,200 JSONL examples (300 gold persona/brevity/tags/refusals, 600 tool-use from real
   schemas, 300 multi-turn), schema-validated, 80/10/10. mlx-lm LoRA on Qwen2.5-1.5B-Instruct (4-bit if tight), rank 8,
   alpha 16, lr 1e-4, batch 4, 600–1000 iters, prompt masking, loss curves. Fuse → GGUF (llama.cpp) → Q4_K_M → Ollama
   Modelfile (Qwen2.5 tool template) → `percy-qwen2.5-1.5b`; if conversion fails keep base and document. A/B eval: tool
   accuracy on 60 held-out (≥ 90 %, better than base), persona (qwen2.5:3b judge + 20 human), reply length ≤ 28 words,
   tags, latency → `training/llm/REPORT.md`. Synthetic data only.
3. Vision: Unity `SyntheticDataCapture` (menu + F6) with domain randomisation (sun, lamp, RandomDesk, material jitter,
   0–6 distractors, robot + neck pose, exposure noise, blur 0–2 px); ID pass with flat colours → boxes (≥ 40 px, ≥ 30 %
   visible) → YOLO txt; `Brain/training/vision/datasets/desk_synth_v1/` 2,000 train / 300 val + `data.yaml`; classes mug,
   phone, keyboard, mouse, laptop, book, plant, toy, dock, person_head. ultralytics yolo11n, 640, 50 epochs, mps, early
   stop; ONNX to the brain and `Assets/DeskBuddy/Models/ML/`; sim-to-real check on 40 user photos (Label Studio), mAP50.
4. Wake word "Hey Percy" (optional): document openWakeWord training (Piper positives, negatives, Colab); if not trained,
   use `hey_jarvis` and say so. Eval FA/h on 1 h background, FR on 50 recordings (≤ 0.5/h, ≤ 10 %).
5. Face enrolment: embeddings only; documented.

## 19. Testing (Phase 14)
Unity: upgrade T1–T10 to D3 (T1 4 cliffs + ToF drop-off; T3 fiducial docking; T8 ToF per zone; T10 keyboard by ToF). Add:
| ID | Test | Trials | Metric | Target |
|---|---|---|---|---|
| T11 | Neck face tracking, avatar 0.3 m/s | 10 | RMS error, lag | < 5°, < 150 ms |
| T12 | Expression latency | 50 | command → FaceRT changed | < 50 ms |
| T13 | Voice pipeline latency | 30 | waterfall | section 13 budgets |
| T14 | Intent accuracy | 150 | accuracy, OOS recall | ≥ 95 %, ≥ 90 % |
| T15 | Tool-call accuracy | 60 | exact tool + valid args | ≥ 90 % |
| T16 | Watchdog: kill brain mid-move | 10 | stop time | < 1.0 s, 10/10 |
| T17 | Servo limits fuzz | 1,000 | violations | 0 |
| T18 | Battery + thermal, 30 min LLM chat (scaled) | 1 | runtime, throttle | ±15 % of 1.4 h |
| T19 | Room sensors (window, lamp, presence) | 3 | readings vs RoomEnvironment | within noise |
| T20 | Synthetic vs real detector | 1 | mAP50 | report |
| T21 | Soak 30 min + events + brain restarts | 1 | exceptions, memory growth, falls | 0, < 10 %, 0 |
| T22 | Fault injection (ToF dead, cliff stuck, servo stall) | 3 | degradation | safe stop + fault face |
Outputs `TestResults/<timestamp>/` CSV per test + `summary.md` (metric, mean, std, min, max, target, pass/fail) + PNG
plots; `TestResults/latest` symlink. Brain: pytest unit/contract/integration (FakeUnity HAL), coverage ≥ 70 % core;
`make evals` (intent, tool-call, persona, latency on 30 consented WAV fixtures); 25 golden YAML conversations against
FakeUnity = brain regression suite. `make report` → `docs/RESULTS.md`.

## 20. Demo Director v2 + viva (Phase 15)
`F1`, ~4 min, fixed seed, captions, per-step timeout + skip-on-fail:
1. Asleep on dock (clock face); user arrives (`U`) → `waking_up`, `greet_morning`, briefing (room temp, a reminder).
2. Undock + explore; ToF heatmap shows the keyboard.
3. Desk edge → cliff veto + `react_edge_scared`; manual W toward the edge refused.
4. "Hey Percy, come here" → turns to the voice, drives over, eye contact.
5. "Is it Friday?" → LLM + nod/shake.
6. "Set a pasta timer for 1 minute" (×4) → ring; later `timer_done`.
7. "Take a picture" → frames, countdown, flash, QR.
8. "What's the temperature?" → thermometer; window (`Y`) → later "chilly" nudge.
9. "Where's my phone?" → `scan_for`, `found_it`.
10. Pat head → `react_pat`; stroke side → purr; RPS via keys/webcam.
11. Kill the brain (`F9`) → watchdog → Offline face → reconnect → recovers.
12. Battery forced low → `going_home`, fiducial docking, charging, re-localise.
`docs/VIVA_RUNBOOK.md`: startup checklist, fallbacks (console if mic fails, Offline if brain fails, video if laptop
fails), evidence per KU/IPT criterion (paths + test IDs), 60-second architecture script per member.

## 21. Bring-up kit (Phase 16)
`docs/hardware/pinmap.md` — Pi 5: OLED SSD1309 SPI0 (MOSI 10, SCLK 11, CE0 8, DC 25, RST 24); mics + MAX98357A I2S
(BCLK 18, LRCLK 19, DIN 20, DOUT 21); IMX219 CSI CAM/DISP 0; RP2040 UART0 (TX 14, RX 15, 1 Mbaud); room sensors I2C1
(SDA 2, SCL 3); mute button GPIO5 in + LED GPIO6 out; AI HAT+ 2 PCIe FPC; active cooler fan header. RP2040: DRV8833
(AIN1/2, BIN1/2) PWM ×4; encoders PIO quadrature ×4; servos PWM 50 Hz on a separate 5 V 2 A rail; I2C0 VL53L5CX (1 MHz) +
4× VL6180X with 4 XSHUT GPIOs + VCNL4040 #1; I2C1 VCNL4040 #2 (fixed 0x60) + MPR121 0x5A; ICM-42688 SPI; WS2812 PIO via
74AHCT125; battery ADC divider; physical E-stop input.
`docs/hardware/power.md`: 2S BMS → 3 A fuse → reverse-polarity MOSFET; 5 V 5 A buck (Pi, `usb_max_current_enable=1`);
separate 5 V 2 A buck servos/LEDs; 3.3 V from RP2040; star ground; budget 4.5.
`Firmware/rp2040/`: Pico SDK CMake, `main.c` 200 Hz loop, module stubs (section 7), UART codec, CTest host tests on the
golden vectors (compiles only with the Pico SDK; documented).
`docs/deploy_pi.md`: Bookworm 64-bit, uv, Ollama ARM64 + qwen2.5:1.5b, whisper.cpp, systemd `ollama.service` +
`percy.service` (`--profile pi`, RealHAL), log rotation, I2S/SPI/I2C overlays.

## 22. Repo knowledge
`CLAUDE.md` ≤ 200 lines (what, architecture, where things live, run/test/eval, conventions, safety rules, protocol rules,
never commit `Brain/data/`, links). Skills `.claude/skills/<name>/SKILL.md` (frontmatter `name`, `description`):
`add-expression`, `add-brain-skill`, `add-intent`, `protocol-change`, `tune-hardware-param`, `run-all-tests`,
`train-models`, `viva-demo`. ADRs 001–007 + new decisions.

## 23. Phases
| P | Title | Done when |
|---|---|---|
| P0 | Audit, branch, scaffolding (inventory reuse/upgrade/legacy, CLAUDE.md, ADRs, folders, Makefile) | compiles; reuse plan written |
| P1 | Robot swap + dock v2 (5, 10.1) | section 5 Done when |
| P2 | Hardware simulation (6) | self-test passes; gizmos; EditMode tests |
| P3 | Firmware + safety v2 + watchdog + UART codec (7) | veto tests; quick T1; watchdog test |
| P4 | Motion + attention + docking v2 + primitives (8) | section 8 Done when |
| P5 | Face + expressions + clips + Expression Studio (9) | 14 emotions, ≥ 40 clips, T12 |
| P6 | World + PBP v1 + Unity bridge + Offline (10.2–10.5, 11) | C# contract tests; clean reconnect; Offline verified |
| P7 | Brain skeleton (12) | `make brain` connects; telemetry on the dashboard; heartbeat/watchdog demo |
| P8 | Voice pipeline (13) | wake → STT → intent → action → TTS on the robot; T13 measured |
| P9 | LLM + persona + tools + memory + tags (14; F1–F9, F27) | golden conversations pass; T14/T15 baseline |
| P10 | Vision + photos + webcam (16; F11–F18, F35) | faces/gestures in webcam; gallery + QR; find-object |
| P11 | Companion + games + comfort + notifications (F10, F19–F26, F28–F44) | checks pass or documented |
| P12 | Control panel v2 + web dashboard (17) | panels live; ≥ 60 fps; screenshots |
| P13 | Training pipelines (18) | reports + registry entries |
| P14 | Testing + evals + report pack (19) | `TestResults/latest/summary.md` + `docs/RESULTS.md` |
| P15 | Demo Director v2 + runbook + docs + skills (20, 22) | `F1` end to end 3× without intervention |
| P16 | Real-robot bring-up kit (21) | docs + firmware skeleton + Pi guide |
Minimum viva path if time is short: P0–P9 + P12 (basic) + P15, webcam from P10 if possible; note trimmed scope.

## Appendix A: config defaults
```yaml
robot: {mass_kg: 0.46, com: [0.0, 0.031, 0.004], track_radius_m: 0.016, track_spacing_m: 0.100, axle_half_m: 0.036}
drive: {top_speed_mps: 0.24, normal_cap_mps: 0.15, careful_cap_mps: 0.08, dock_final_mps: 0.03, accel_mps2: 0.8,
        counts_per_rev: 1200, pwm_deadband: 0.12}
neck: {pan_soft_deg: [-88, 88], tilt_soft_deg: [-19, 29], max_speed_dps: 360, accel_dps2: 3000, deadband_deg: 1.0}
tof: {zones: 8, fov_deg: 45, hz: 15, pitch_deg: -5, obstacle_delta_mm: -15, dropoff_delta_mm: 40, stop_m: 0.06, slow_m: 0.12}
cliff: {threshold_m: 0.020, debounce: "2of3", reverse_m: 0.03}
watchdog: {brain_timeout_s: 1.0, motion_missed_ticks: 3}
battery: {cells: 2, mah: 3500, v_full: 8.4, v_nom: 7.2, v_warn: 6.6, v_cutoff: 6.4, usable_wh: 21}
thermal: {rth_c_per_w: 4.0, tau_s: 60, fan_steps_c: [50, 60, 67.5, 75], throttle_c: 85}
voice: {wake_model: hey_jarvis, wake_threshold: 0.5, vad_hangover_ms: 600, followup_s: 5, stt: mlx-whisper/base.en,
        tts_voice: en_GB-alba-medium, voice_fx: {pitch_semitones: 3, ringmod_hz: 30, ringmod_mix: 0.08}}
llm: {runtime: ollama, model: "qwen2.5:1.5b", temperature: 0.6, max_tokens: 160, keep_alive: 30m, tool_top_k: 6,
      pi_realistic_tps: 10}
vision: {source: unity, fps: 8, face_threshold: 0.36, yolo: yolo11n.onnx, vlm: moondream}
memory: {retrieval_k: 5, conversation_retention_days: 30}
online: {enabled: false}
privacy: {record_audio: false, store_faces_after_enrolment_only: true}
```

## Appendix B: keyboard map
| Key | Action | Key | Action |
|---|---|---|---|
| W A S D / arrows | drive (veto applies) | Space | E-STOP toggle |
| I / K | tilt up / down | J / L | pan left / right |
| O | centre neck | 1–5 | cameras (5 = FaceCam) |
| ` | console / palette | H | help |
| Tab | panel mode | V (hold) | push-to-talk |
| M | mic mute | X | camera shutter |
| P | take photo | G | go dock |
| C | come here | R | spin 360 |
| E | explore | F | focus 25 min |
| Z | sleep / wake | Q | dance |
| U | avatar present / away | , / . | avatar left / right |
| T | avatar speaking (DoA) | N | phone notification |
| Y | window | B | desk lamp |
| Shift+1…9 | happy, sad, surprised, sleepy, love, annoyed, confused, excited, thinking | F1 | Demo Director |
| F2 | web dashboard | F5 | run tests |
| F6 | synthetic capture | F7 | lighting preset |
| F9 | brain link on/off | F10 | pi-realistic |

## Appendix C: example messages
```json
{"v":1,"t":"action.request","id":"b-42","ts":1765966801000,"src":"brain","p":{"action_id":"a-42","type":"look_at","args":{"target":"user"},"priority":60,"timeout_s":5,"source":"llm"}}
{"v":1,"t":"face","id":"b-43","ts":1765966801010,"src":"brain","p":{"op":"clip","name":"answer_yes"}}
{"v":1,"t":"event","id":"u-901","ts":1765966801500,"src":"unity","p":{"name":"touch.pat","data":{"pad":"head","ms":180}}}
{"v":1,"t":"action.result","id":"u-902","ts":1765966803100,"src":"unity","p":{"action_id":"a-42","status":"succeeded","progress":1.0,"metrics":{"final_error_deg":2.1}}}
```

## Appendix D: persona
Percy: small tracked desk robot with a screen face; curious, kind, a little cheeky, proud of its neck; British, 1–2
sentences, ≤ 2 tags; honest about senses; playful refusals; privacy-respecting; never claims unconfirmed actions; happy
two-note chirp, tilts its head when curious, says "ooh" at new objects.

## Appendix E: emotion → channels
| Emotion | Eyes | Neck | LEDs | Sound |
|---|---|---|---|---|
| happy | upturned arcs, bounce 2 Hz | +6° nod | warm white | two rising notes |
| curious | left eye 1.2×, pupils dart | lean in, pan ±8° | cyan pulse | "ooh" |
| listening | wide, steady | toward voice | purple breathe | blip |
| thinking | up-right, dots | tilt +10° | blue sweep | soft hum |
| surprised | 1.4× round | tilt back 8° fast | white flash | "oh!" |
| scared | 0.6× shaking | pull back, look down | amber flicker | falling chirp |
| sleepy | lids 70 % closed, slow blink | down 12° | dim blue breathe | yawn |
| sad | outer lids droop, tear | down 15° | slow fade blue | falling notes |
| annoyed | flat upper lids, side glance | short shake | red tint | grumble |
| love | hearts | sway ±5° | pink pulse | purr |
| excited | sparkles, fast bounce | quick nods | rainbow chase | arpeggio |
| confused | asymmetric, "?" | pan wiggle ±6° | yellow blink | down-up |
| proud | closed happy arcs | chin up +8° | gold glow | short fanfare |
| focused | narrow calm | still | off | none |
