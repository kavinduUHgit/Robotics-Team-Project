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

![PerceptBot D3 on the desk](docs/screenshots/p01_d3_front_three_quarter.png)

---

## Screenshots

| Web control panel (laptop) | Web control panel (phone) |
|---|---|
| ![Home view of the web control panel](docs/screenshots/web_panel_home.jpg) | ![Adding a timer on a phone](docs/screenshots/web_panel_mobile.jpg) |

| Schedule: timers, alarms, reminders and tasks |
|---|
| ![Schedule view](docs/screenshots/web_panel_schedule.jpg) |

| Ring the phone: Percy has to hear it | System view: modules and settings |
|---|---|
| ![Phone view](docs/screenshots/web_panel_phone.jpg) | ![System view](docs/screenshots/web_panel_system.jpg) |

| Unity simulation with the slim HUD | Robot camera stream |
|---|---|
| ![Unity scene with the status HUD and action dock](docs/screenshots/unity_hud.jpg) | ![What the robot's camera sees](docs/screenshots/p02_robot_cam_stream.png) |

| Developer panel (Tab in Unity) | LED bar and headlights |
|---|---|
| ![Full developer panel](docs/screenshots/p12_panel_full.jpg) | ![LED bar and headlights](docs/screenshots/p02_led_bar_headlights.png) |

---

## What Percy can do

| Area | Features |
|---|---|
| **Moving safely** | Drives on rubber tracks; maps the desk with an 8×8 ToF sensor; 4 cliff sensors stop it at every edge, also when reversing; IR proximity and stall detection; a firmware watchdog stops it if the brain goes quiet (< 1 s). |
| **Docking** | Finds its dock by AprilTag, does the final approach on ToF, charges on pogo pins, and goes home by itself when the battery is low. |
| **Face and personality** | Procedural OLED eyes with emotions and expression clips (eyes, neck, LEDs, sound and caption together); a mood model (energy, curiosity, social) that changes how it behaves. |
| **Attention** | Turns its head to whoever is speaking (2-mic direction of arrival), tracks your face, and looks at things it finds. |
| **Voice** | Push-to-talk (web panel, keyboard or robot), local speech-to-text (Whisper), text-to-speech, half-duplex echo gate. |
| **Brain** | Fast rule-based routing for everyday commands, then a small local LLM (Ollama, qwen2.5 0.5B) with tools; emotion tags drive the face. |
| **Everyday tasks** | Timers, alarms (once, daily, weekdays, weekends), reminders (at a time or "when I'm back"), to-do list, notes, focus sessions, weather (opt-in), games, music. |
| **Memory** | People, faces, facts and photos, stored only on the machine; export and "forget everything". |
| **Vision** | Object detection (YOLO) and face recognition on the robot camera or a webcam; "where's my mug?" |
| **Phone** | Ring the desk phone and Percy *hears* the ringtone, turns towards it, finds the phone with its camera and tells you. Notifications from your phone are announced (who it's from; the content only when you ask). |
| **Control panel** | A modern web app served by the brain, for laptop and phone (below). |

## The web control panel

In Unity, press Play and click **Turn on control panel** (top left), or use the menu
**DeskBuddy > Control Panel > Turn On And Open**. From a terminal: `make brain`, then open **http://localhost:8081**.

Say or type "go near the mug" or "go to the plant and then the book" to send it somewhere. **Show sensors** (top left in Unity,
or the switch under Actions in the web panel) shows the ToF heatmap, camera with recognised objects, proximity, room and map
on the Unity screen. To use it from a phone or tablet on the same Wi-Fi, choose
**Connect a phone** and scan the code (once per device).

- **Status bar:** Brain and Robot online/offline (reconnects by itself), battery, and a global **Stop**.
- **Push-to-talk:** hold the mic button (or Space). Audio is transcribed locally and never stored.
- **Home:** live face, what Percy is doing, mood, safety, battery, Ask Percy, quick actions, what's next, room readings.
- **Drive:** touch joystick with a speed slider, the robot's camera, nudge and look buttons.
- **Schedule:** timers, alarms, reminders and to-do, with create, cancel and done.
- **Chat**, **Phone** (ring, silence, find, what Percy noticed, test notification), **Memory** (people, facts, photos,
  privacy), **System** (connection, modules, settings, latency, events, logs).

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
Open **http://localhost:8081**. Press Play in Unity and the robot connects by itself (the Robot chip turns green).
The Whisper speech model downloads on first use.

From a phone on the same Wi-Fi: set `web.host: 0.0.0.0` in `Brain/config/default.yaml`, then open
`http://<laptop-ip>:8081/?token=<web.token>` once.

### Keyboard (Unity)

| Key | Action | Key | Action |
|---|---|---|---|
| W A S D | drive (safety applies) | Space | E-STOP toggle |
| I / K, J / L, O | neck tilt, pan, centre | 1–5 | cameras (5 = face cam) |
| G | go dock | C | come here |
| E | explore | R | spin 360° |
| F | focus 25 min | Q | dance |
| P | take photo | V (hold) | push-to-talk |
| N / Shift+N | phone notification / ring the phone | Tab | panel mode (HUD → developer views) |
| F1 | Demo Director (12-step demo) | F5 | run the test scenarios |
| H | help | ` | console |

## Testing

```bash
make test      # brain: ruff, pytest (unit, contract, integration, golden conversations), core coverage ≥ 70 %
make evals     # intent routing, tool calls, persona, latency
make report    # collect everything into docs/RESULTS.md
```
In Unity: Test Runner (EditMode + PlayMode), and **F5** runs the scenario suite (T1–T12, T16–T19, T21–T23) into
`TestResults/<timestamp>/` with a CSV per scenario and a `summary.md`.

Latest checked results (2026-12-18):

| Check | Result |
|---|---|
| Unity EditMode tests | 319 / 319 pass |
| Brain tests | 170 pass, core coverage 91 % |
| RP2040 firmware host tests | all pass |
| T16 watchdog: brain killed mid-move | stops in ≤ 0.69 s, 10 / 10 (target < 1 s) |
| T7 find an object (simulated detector) | 100 % |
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

Textures from [ambientCG](https://ambientcg.com) (CC0), listed in
[`Assets/DeskBuddy/ThirdParty/CREDITS.md`](Assets/DeskBuddy/ThirdParty/CREDITS.md). The object detector uses
Ultralytics YOLOv8n weights (AGPL-3.0). Everything else (robot model, props, face, sounds) was made for this project.

Built by the PerceptBot team, with help from Claude Code.
