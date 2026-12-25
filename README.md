# PerceptBot D3: a desk companion robot and its digital twin

PerceptBot D3 ("Percy") is a small tracked desk robot with an expressive OLED face on a pan/tilt neck. It lives
on your desk, never drives off it, docks itself to charge, looks at you when you talk, keeps your timers, alarms,
reminders and to-do list, hears your phone ring and goes to find it, and answers questions with a local language
model: no cloud needed.

This repository is the complete software stack, built as a **digital twin**:

- **Unity 6 (URP)** simulates the robot's body and the world: physics at 200 Hz, every sensor, the motors and
  servos, the battery, the desk, the room and you.
- **"percy"**, a Python brain, does voice, the language model, skills, memory, vision and the web control panel.
  It talks to Unity over a WebSocket protocol (PBP v1). The same brain is designed to run **unchanged** on the
  real robot (Raspberry Pi 5 + Hailo-10H + RP2040): only the hardware layer (HAL) is swapped.
- **RP2040 firmware** (C) holds the motor control loop and the safety layer; Unity runs a C# mirror of it.

![PerceptBot D3 on the desk, light bar on, smiling](docs/screenshots/robot_front.jpg)

---

## The robot

These are pictures of the robot in the Unity simulation, built from the CAD model in [`CAD/`](CAD/).

| Side: tracks and neck | Back: vents, speaker and USB-C |
|---|---|
| ![The robot from the side](docs/screenshots/robot_side.jpg) | ![The robot from behind](docs/screenshots/robot_rear.jpg) |

| A timer finishing, shown on its face | Exploded view (CAD render) |
|---|---|
| ![Hourglass alert on the robot's screen](docs/screenshots/robot_alert.jpg) | ![Every part of the robot](CAD/PerceptBot_D3/renders/04_exploded.png) |

## Control panel

The names, reminders and chat in these pictures are sample data.

| Home (dark) | Home (light) |
|---|---|
| ![Home page in dark mode](docs/screenshots/web_panel_home.jpg) | ![Home page in light mode](docs/screenshots/web_panel_home_light.jpg) |

| Drive, with the robot's own camera | Schedule: timers, alarms, reminders and tasks |
|---|---|
| ![Drive page](docs/screenshots/web_panel_drive.jpg) | ![Schedule page](docs/screenshots/web_panel_schedule.jpg) |

| Chat | Ring the phone: Percy has to hear it |
|---|---|
| ![Chat page](docs/screenshots/web_panel_chat.jpg) | ![Phone page](docs/screenshots/web_panel_phone.jpg) |

| System: settings, connection and robot state |
|---|
| ![System page](docs/screenshots/web_panel_system.jpg) |

On a phone:

| Home | Schedule | Add a timer | Drive |
|---|---|---|---|
| ![Home on a phone](docs/screenshots/web_panel_mobile_home.jpg) | ![Schedule on a phone](docs/screenshots/web_panel_mobile_schedule.jpg) | ![Adding a timer on a phone](docs/screenshots/web_panel_mobile_add.jpg) | ![Driving from a phone](docs/screenshots/web_panel_mobile_drive.jpg) |

## Unity simulation

The desk is a realistic room: scanned walnut, plants and walls, a live monitor that types code and shows the robot's own
event log, an RGB keyboard and mouse, and light that bounces around the room.

![The room by day](docs/screenshots/room_day.jpg)

| Evening, desk lamp on | Night |
|---|---|
| ![The room in the evening](docs/screenshots/room_evening.jpg) | ![The room at night](docs/screenshots/room_night.jpg) |

![The desk with the RGB keyboard, mouse and robot](docs/screenshots/desk_setup.jpg)

**F7** changes the time of day. **Shift+F7** switches between *Cinematic* (ray-traced bounce light and screen-space
reflections, about 30 fps on an M1) and *Fast* (about 42 fps). The light is traced in compute shaders, so no ray-tracing
hardware is needed. The robot's own camera doesn't use these effects.

| Normal view | Show sensors: ToF heatmap, camera with recognised objects, proximity, room, map |
|---|---|
| ![Unity with the status box and action bar](docs/screenshots/unity_hud.jpg) | ![Unity with the sensor view on](docs/screenshots/unity_sensors.jpg) |

---

## What Percy can do

| Area | Features |
|---|---|
| **Moving safely** | Drives on rubber tracks; maps the desk with an 8×8 ToF sensor; 4 cliff sensors stop it at every edge, also when reversing; IR proximity and stall detection; a firmware watchdog stops it if the brain goes quiet (< 1 s). |
| **Going to things** | "Go near the mug", "go to the plant and then the book": drives up beside the object and faces it. Knows the mug, plant, phone, book, keyboard, mouse, laptop, monitor and toy cube, the middle of the desk, its dock and you. Copes with small typos and says so if it doesn't know a place. |
| **Docking** | Finds its dock by AprilTag, does the final approach on ToF, charges on pogo pins, and goes home by itself when the battery is low. |
| **Face and personality** | Procedural OLED eyes with emotions and expression clips (eyes, neck, LEDs, sound and caption together); a mood model (energy, curiosity, social) that changes how it behaves. |
| **Attention** | Turns its head to whoever is speaking (2-mic direction of arrival), tracks your face, and looks at things it finds. |
| **Voice** | Push-to-talk (web panel, keyboard or robot), local speech-to-text (Whisper), text-to-speech, half-duplex echo gate. |
| **Brain** | Fast rule-based routing for everyday commands, then a small local LLM (Ollama, qwen2.5 0.5B) with tools; emotion tags drive the face. |
| **Everyday tasks** | Timers, alarms (once, daily, weekdays, weekends), reminders (at a time or "when I'm back"), to-do list, notes, focus sessions, weather (opt-in), games, music. |
| **Alerts on its face** | A full-screen animation when something needs you: hourglass (timer), ringing clock (alarm), swinging bell (reminder), buzzing phone (message). It stays until you clear it from the panel, by voice or with a pat; alarms and timers can be snoozed. |
| **Memory** | People, faces, facts and photos, stored only on the machine; export and "forget everything". |
| **Vision** | Object detection (YOLO) and face recognition on the robot camera or a webcam; "where's my mug?" |
| **Phone** | Ring the desk phone and Percy *hears* the ringtone, turns towards it, finds the phone with its camera and tells you. Notifications from your phone are announced (who it's from; the content only when you ask). |
| **Control panel** | A web app served by the brain, for laptop, tablet and phone (below). Turn it on and off from Unity. |
| **Sensor view** | One switch shows or hides the ToF heatmap, camera with object boxes, proximity, room and map on the Unity screen. |

## Using the control panel

1. In Unity, press **Play** and click **Turn on control panel** (top left). You can also use the menu
   **DeskBuddy > Control Panel > Turn On And Open**, or run `make brain` in a terminal.
2. It opens at **http://localhost:8081**. The dot beside the page title turns green when the robot is connected.
3. For a phone or tablet on the same Wi-Fi, choose **Connect a phone** and scan the QR code, once per device.
   **Unpair all devices** makes old links stop working. Use a network you trust: the link is plain HTTP.

| Page | What it does |
|---|---|
| **Every page** | Connection and battery, and a **Stop** button that is always in reach. Follows your device's light or dark mode. |
| **Home** | Live face, mood, what's coming up, quick actions, Ask Percy, room readings, and the **Show sensors** switch for Unity. |
| **Schedule** | Timers, alarms (once, daily, weekdays, weekends), reminders and tasks in one list. Add, edit, delete and undo. |
| **Drive** | Joystick with a speed slider, the robot's camera, small moves and look buttons. Letting go stops it. |
| **Chat** | Type, or hold the mic button (or Space) to talk. Speech is transcribed locally and never stored as audio. |
| **Phone** | Ring or silence the desk phone, ask Percy to find it, send a test notification. |
| **Memory** | People, facts and photos, plus export and "forget everything". |
| **System** | Settings, connection, robot state, modules, latency, events and logs. |

Robot safety is not reachable from the panel: Stop cancels what the robot is doing, and E-STOP is released only on
the robot itself.

---

## Hardware (D3)

| Part | Choice |
|---|---|
| Body | 108 × 122 × 123 mm, 0.46 kg, rubber tracks |
| Compute | Raspberry Pi 5 + Hailo-10H (AI), RP2040 (real-time firmware) |
| Drive | 2× N20 6 V 150 rpm with magnetic encoders, DRV8833 driver |
| Neck | 2 micro servos: pan ±90°, tilt −20…+30° |
| Face | SSD1309 128×64 OLED (optional ST7789 colour) |
| Sensors | VL53L5CX 8×8 ToF, 4× VL6180X cliff ToF, 2× VCNL4040 IR proximity, ICM-42688 IMU, 4 touch pads, camera, 2 mics |
| Output | Speaker, RGB LED bar, headlights |
| Power | 2S Li-ion (7.2 V) with battery and thermal model |
| Dock | AprilTag fiducial + pogo pins |

The CAD (STEP, STL, renders) is in [`CAD/`](CAD/) (read-only reference).

## Architecture

```mermaid
flowchart LR
  subgraph Unity["Unity: body and world (digital twin)"]
    World["World<br/>desk, props, dock, room, user avatar, phone"]
    HW["Hardware sim<br/>tracks, servos, ToF, cliff, IR, IMU,<br/>mics + DoA, camera, OLED, LEDs, battery, thermal"]
    FW["Firmware 200 Hz<br/>motor PI, servo limits,<br/>SafetyVeto, watchdog"]
    Motion["Motion + attention 50 Hz<br/>odometry + IMU, ToF map, planner,<br/>docking, look-at, behaviours"]
    Face["Face + choreography"]
    World --> HW --> FW --> Motion --> Face
  end
  subgraph Brain["percy: Python brain (Mac now, Pi later)"]
    HAL["HAL<br/>SimHAL (PBP/WebSocket) · RealHAL (UART)"]
    Voice["Voice<br/>VAD, Whisper STT, TTS"]
    Dialogue["Dialogue<br/>rules → classifier → local LLM + tools"]
    Skills["Skills + memory<br/>timers, alarms, reminders, to-do, people, photos"]
    Vision["Vision<br/>objects, faces, gestures"]
    Web["Web control panel :8081"]
  end
  Motion <-- "PBP v1: telemetry, events ↑ / high-level actions ↓" --> HAL
  HAL --- Voice --- Dialogue --- Skills
  HAL --- Vision
  Web --- HAL
```

- The brain only ever sends **high-level actions** (go dock, look at, scan for…), never motor PWM.
- **Unity owns** pose, sensors, safety state, battery, servo angles, mood and the current expression.
  **The brain owns** timers, alarms, reminders, to-do, memory, people, photos and the conversation.
- **No cheating:** the robot's logic (firmware, motion stack, brain) only uses simulated sensor readings, its own
  estimates and its memory. Ground truth is used only by sensor simulators, the `SimulationOracle` (scoring), gizmos
  and the synthetic-data labeller, and every such access is commented.
- **Safety can never be bypassed:** no protocol message, LLM tool, console command or UI button can disable the
  safety veto, the cliff veto, the servo limits or the watchdog.

Design decisions are recorded as ADRs in [`docs/adr/`](docs/adr/), and the protocol is specified in
[`Protocol/PBP_v1.md`](Protocol/PBP_v1.md) with JSON schemas and golden examples.

## Repository layout

| Path | What |
|---|---|
| `Assets/DeskBuddy/Scripts/` | Unity C#: `Hardware`, `Firmware`, `Motion`, `Attention`, `Brain`, `Behaviours`, `Face`, `Choreography`, `Bridge` (PBP client), `World`, `UI`, `Testing` |
| `Assets/DeskBuddy/Config/` | ScriptableObject configs: every tunable (D3 hardware in `HardwareConfig_D3.asset`) |
| `Assets/DeskBuddy/Scenes/` | `DeskBuddy.unity` (D3) and `DeskBuddy_D2_Legacy.unity` (D2 regression) |
| `Assets/DeskBuddy/Tests/` | EditMode and PlayMode tests |
| `Brain/` | The Python brain "percy" (uv project, `src/` layout, tests, training pipelines) |
| `Protocol/` | PBP v1 spec, JSON schemas, golden examples, UART vectors |
| `Firmware/rp2040/` | Real RP2040 firmware skeleton in C, with host tests |
| `CAD/` | Mechanical design reference (read-only) |
| `docs/` | Spec, ADRs, results, viva runbook, hardware notes, screenshots |

## Getting started

**Requirements:** macOS on Apple Silicon (developed there; Linux works for the brain), Unity **6000.6.9f1** with URP,
[uv](https://docs.astral.sh/uv/) (installs Python 3.11), optionally [Ollama](https://ollama.com) for the local LLM.

### 1. The simulation (works on its own)
1. Open the project folder in Unity Hub (Unity 6000.6.9f1).
2. Open `Assets/DeskBuddy/Scenes/DeskBuddy.unity` and press **Play**.
3. Drive with **WASD**, press **H** for every key. The robot runs fully in Offline mode without the brain.

If the scene ever needs rebuilding: menu **DeskBuddy → D3 → Swap Scene To D3** (idempotent).

### 2. The brain and the control panel
```bash
make setup     # once: create the Python env and install dependencies
make ollama    # optional: start the local LLM and pull the light model
make brain     # PBP server ws://127.0.0.1:8765/pbp + control panel http://localhost:8081
```
Open **http://localhost:8081**. Press Play in Unity and the robot connects by itself.
The Whisper speech model downloads on first use.

After `make setup` you can skip the terminal and use **Turn on control panel** in Unity instead. To use a phone, see
[Using the control panel](#using-the-control-panel).

### Keyboard (Unity)

| Key | Action | Key | Action |
|---|---|---|---|
| W A S D | drive (safety applies) | Space | E-STOP toggle |
| I / K, J / L, O | neck tilt, pan, centre | 1–6 | cameras (5 = face cam, 6 = room) |
| G | go dock | C | come here |
| E | explore | R | spin 360° |
| F | focus 25 min | Q | dance |
| P | take photo | V (hold) | push-to-talk |
| N / Shift+N | phone notification / ring the phone | Tab | panel mode (HUD → developer views) |
| F1 | Demo Director (12-step demo) | F5 | run the test scenarios |
| F7 | time of day | Shift+F7 | graphics: Cinematic / Fast |
| H | help | ` | console |

## Testing

```bash
make test      # brain: ruff, pytest (unit, contract, integration, golden conversations), core coverage ≥ 70 %
make evals     # intent routing, tool calls, persona, latency
make report    # collect everything into docs/RESULTS.md
```
In Unity: Test Runner (EditMode + PlayMode), and **F5** runs the scenario suite (T1–T12, T16–T19, T21–T23) into
`TestResults/<timestamp>/` with a CSV per scenario and a `summary.md`.

Latest checked results (tests, T1, T3, T7, T16 and T22: 2026-12-25; the rest 2026-12-18):

| Check | Result |
|---|---|
| Unity tests | EditMode 344 / 344, PlayMode 3 / 3 pass |
| Brain tests | 203 pass, 12 skipped |
| Brain core coverage | 91 % |
| RP2040 firmware host tests | all pass |
| T1 driving at the desk edge | 0 falls in 30 runs |
| T3 docking from beside each object | 13 / 13 |
| T16 watchdog: brain killed mid-move | stops in ≤ 0.70 s, 10 / 10 (target < 1 s) |
| T22 fault injection | 0 falls, safe stop 3 / 3 |
| T7 find the phone, simulated detector | 9 / 10 |
| T7 find the phone, trained detector | 6 / 10 (target 7 / 10, still being improved) |
| T8 ToF accuracy per distance | all pass |
| T19 room sensors (light, CO₂, window) | all pass |
| T11 neck face tracking | lag 142 ms (pass); RMS 6.9° (target < 5°, still being tuned) |

See [`docs/RESULTS.md`](docs/RESULTS.md) for the full report.

## Privacy

Everything runs locally. `Brain/data/` (memory database, photos, face templates, logs) and `Brain/models/` are
git-ignored and never committed. Raw audio is never written to disk unless `debug.record_audio: true`.

## Documentation

- [`docs/PERCEPTBOT_D3_SPEC.md`](docs/PERCEPTBOT_D3_SPEC.md): the full build specification
- [`PROGRESS_D3.md`](PROGRESS_D3.md): phases P0–P16, decisions and deviations
- [`docs/adr/`](docs/adr/): architecture decision records
- [`Protocol/PBP_v1.md`](Protocol/PBP_v1.md): the brain ↔ robot protocol
- [`docs/VIVA_RUNBOOK.md`](docs/VIVA_RUNBOOK.md): how to run the demo
- [`docs/deploy_pi.md`](docs/deploy_pi.md), [`docs/hailo_port.md`](docs/hailo_port.md): moving to the real robot
- [`README_DeskBuddy.md`](README_DeskBuddy.md): the earlier D2 robot (DeskBuddy)

## Credits

Textures from [ambientCG](https://ambientcg.com) and plants, textures and the garden view from
[Poly Haven](https://polyhaven.com) (all CC0), listed in
[`Assets/DeskBuddy/ThirdParty/CREDITS.md`](Assets/DeskBuddy/ThirdParty/CREDITS.md). The object detector is
Ultralytics YOLO11n (AGPL-3.0), trained further on synthetic pictures of this desk; the stock YOLOv8n weights
(AGPL-3.0) are kept as a fallback. Everything else (robot model, other props, face, sounds) was made for this project.

Built by the PerceptBot team, with help from Claude Code.
