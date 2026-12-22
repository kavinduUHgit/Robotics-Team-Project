# Viva runbook: PerceptBot D3

A checklist for the day. The demo is `F1` in `DeskBuddy.unity`: about 4 minutes, 12 steps, fixed seed, captions.
Each step has a timeout; a step that doesn't happen in time is skipped and the demo moves on. Every run writes
`TestResults/demo/demo_<time>.csv`, recording each step as ok or skipped and how long it took.

## 1. Start-up checklist (T − 15 min)

| # | Check | How |
|---|---|---|
| 1 | Laptop on mains, Do Not Disturb on, notifications off | macOS Focus |
| 2 | Unity open on `Assets/DeskBuddy/Scenes/DeskBuddy.unity`, no console errors | Console window |
| 3 | Ollama running with the persona model | `ollama list` shows `qwen2.5:1.5b` (or the tuned `percy-*`) |
| 4 | Brain up | `make demo` (or `make brain`, or *Turn on control panel* in Unity); dashboard `http://localhost:8081` shows *robot connected* after Play |
| 5 | Mic permission granted, input level moves | dashboard Live tab, voice meter |
| 6 | Play, then `H`: key map shows; `Tab` cycles the panel | Unity Game view |
| 7 | Robot on the dock, battery > 60 %, top bar shows the brain linked (green) | control panel top bar |
| 8 | Dry run: `F1` once, then `F1` again to abort | captions appear |
| 9 | Backup video ready (see section 3) | `docs/screenshots/demo.mp4` |

**Panel on a phone:** choose *Connect a phone* and scan the code. University Wi-Fi often blocks devices from reaching each
other: join the Mac to the phone's hotspot first, and allow incoming connections if macOS asks.

Port 8080 belongs to the MCP-for-Unity server on this machine, so the dashboard is on **8081** (ADR 009).

## 2. The 12 steps (what to say while it runs)

| Step | What happens | What it proves | Evidence |
|---|---|---|---|
| 1 | Asleep on the dock (clock face); user arrives (`U`); "good morning" → wakes, greets, briefing | Presence, mood, brain briefing | T12, FaceLife |
| 2 | Undock + explore; ToF heatmap shows the keyboard | VL53L8CX 8×8 model, Offline behaviours | T8 (ToF bench) |
| 3 | Desk edge: cliff veto + scared face; holding W towards the edge is refused | Firmware safety cannot be bypassed | T1 (forward + **reverse**) |
| 4 | "Hey Percy, come here": turns to the voice, drives over, eye contact | Mic-array DoA, attention, neck | T11 |
| 5 | "Is it Friday?": LLM answer with a nod or shake | Local LLM, emotion tags → gestures | T15, golden conversations |
| 6 | "Set a pasta timer for 1 minute": rings later | Brain-owned timers, tools | golden `timer` |
| 7 | "Take a picture": frame, countdown, flash, QR | Camera, photo skill, LAN gallery | P10 |
| 8 | "What's the temperature?" then the window (`Y`): a "chilly" nudge later | Room sensors, companion nudges | T19 |
| 9 | "Where's my phone?": `scan_for`, `found_it` | Vision (YOLO), find-object skill | T7, T20 |
| 10 | Pat head → `react_pat`; stroke side → purr; rock-paper-scissors | Touch pads, games | P11 |
| 11 | Kill the brain (`F9`): watchdog, Offline face, reconnect, recovers | Watchdog, graceful degradation | T16 |
| 12 | Battery forced low: going home, fiducial docking, charging, re-localise | Battery model, docking v2 | T3, T18 |

## 3. Fallbacks

| Failure | Do this |
|---|---|
| Mic doesn't pick up | Type into the console (`` ` ``): the same interpreter and the same brain path. The demo itself never needs the mic |
| Brain crashes or won't start | Carry on: the robot works fully **Offline** (WASD, edge stop, docking, Offline voice). Steps 5, 6 and 11 are skipped with a caption |
| Ollama slow | Profile `pi_realistic` off (`F10`); or say "the model is warming up" and continue |
| A step stalls | It times out and is skipped. `F1` aborts; `F1` again restarts from step 1 |
| Robot falls or gets stuck | Rebuild: menu `DeskBuddy/D3/Swap Scene To D3`, Play again |
| Laptop dies | Backup video `docs/screenshots/demo.mp4`, plus `docs/RESULTS.md` on a second device |

## 4. Evidence per criterion

KU = knowledge and understanding, IPT = implementation, process and testing. Map the rows to your marking scheme's IDs.

| Criterion | Evidence (paths) | Tests |
|---|---|---|
| KU: system architecture and the digital twin | `CLAUDE.md`, `docs/adr/001`, `docs/adr/008`, `docs/PERCEPTBOT_D3_SPEC.md` | — |
| KU: sensors and their limits | `Assets/DeskBuddy/Scripts/Hardware/` (ToF, IR, IMU, cliff, mics, thermal, battery) | T8, T19, T18 |
| KU: safety design | `Scripts/Firmware/SafetyVeto*.cs`, `docs/adr/001`, CLAUDE.md safety rules | T1, T16, T17, T22, `SafetyVetoV2Tests` |
| KU: AI stack | `Brain/src/percy/` (voice, dialogue, LLM, memory, vision), `docs/adr/004` | T13, T14, T15 |
| IPT: protocol and contract tests | `Protocol/PBP_v1.md`, `Protocol/schemas`, `Protocol/examples`, both contract tests | `make test`, Unity EditMode |
| IPT: real-time control | `Scripts/Motion/`, `Scripts/Attention/`, `Scripts/Firmware/` | T2–T6, T11 |
| IPT: expression system | `Scripts/Face/`, `docs/expressions/` | T12 |
| IPT: training pipelines | `Brain/training/` (intent, LLM LoRA, vision), `Brain/models/registry.yaml` | T14, T15, T20 |
| IPT: testing and results | `Scripts/Testing/Scenarios/`, `Brain/tests/`, `TestResults/latest/summary.md`, `docs/RESULTS.md` | all; `make report` |
| IPT: process | `PROGRESS_D3.md`, git history on `d3` (one commit per phase), `.claude/skills/` | — |
| Real robot path | `docs/hardware/pinmap.md`, `docs/hardware/power.md`, `Firmware/rp2040/`, `docs/deploy_pi.md` | UART codec golden vectors |

## 5. 60-second architecture scripts (one per member)

**A: Body and firmware.** "The robot is a digital twin. Unity simulates every device we will fit: an 8×8 ToF, four
cliff sensors, two IR proximity sensors, an IMU, the neck servos, battery and thermal. Above them sits a model of the
RP2040 firmware: a 200 Hz motor loop, the servo limits, and the SafetyVeto. Every motion request, from the keyboard, the
behaviours or the brain, goes through that veto. No message, tool or button can switch it off, and T1, T16, T17 and
T22 test exactly that."

**B: Motion, attention and the face.** "On the Pi side the motion stack runs actions: move, turn, come-here, docking
on the fiducial. Attention picks what to look at: faces, voices, touch, motion. It points the neck with a trapezoid
profile. The face is procedural on a 128×64 OLED, with 14 emotions and over 40 clips. T11 measures tracking error and
lag, and T12 measures expression latency."

**C: The brain.** "Percy is a Python brain that talks to the body over our PBP protocol on a WebSocket, the same code
that will run on the Pi 5. Speech goes wake word, VAD, Whisper, then an intent router: rules first, then a trained
classifier, then the local LLM with tools for timers, memory, photos and games. It only sends high-level actions, never
PWM. T13 to T15 measure latency, intent accuracy and tool-call accuracy."

**D: Vision, training and testing.** "Vision runs face detection and recognition, gestures and a YOLO detector we
fine-tuned on synthetic images captured in Unity, with automatic labels from an ID pass. Every subsystem has a scenario:
22 tests in Unity, plus brain evals and 25 golden conversations against a fake Unity. `make report` turns them into
RESULTS.md, and the bring-up kit maps all of it onto the real Pi and RP2040."
