# PBP v1 — PerceptBot Protocol

The link between the brain (**percy**, server) and the robot (Unity digital twin today, the real robot later; client).

- Endpoint `ws://127.0.0.1:8765/pbp`. Unity reconnects with backoff 0.5 → 5 s and runs **Offline** while the link is
  down or the heartbeat is older than 1 s (brain actions cancelled; the firmware watchdog stops motion the brain owned).
- Localhost by default. On a LAN the client sends `token` in `hello`; the brain refuses a wrong token in `hello.ack`.
- Source of truth for the message shapes: `Brain/src/percy/protocol/models.py`. The JSON schemas in `schemas/` are
  generated from it (`cd Brain && uv run python -m percy.protocol.gen_schemas`), and `examples/` holds one golden
  message per type. C# DTOs: `Assets/DeskBuddy/Scripts/Bridge/Protocol/`.
- Contract tests: `Brain/tests/contract/test_pbp_examples.py` and `Assets/DeskBuddy/Tests/EditMode/PbpContractTests.cs`
  parse and round-trip every example on both sides. **A change = schema + example + both DTOs + both tests in one
  commit** (skill `protocol-change`).

## Framing

| Kind | Format |
|---|---|
| Text | one JSON envelope `{"v":1,"t":"<type>","id":"u-000123","ts":<sim ms>,"src":"unity"\|"brain"\|"robot","p":{...}}` |
| Binary | 4-byte big-endian header length, the JSON envelope as header, then the payload bytes (JPEG / WAV) |

A binary message's first byte is always 0 (header < 16 MiB) and a text message starts with `{`, so receivers can tell
them apart even if their WebSocket library does not. Limits: ≤ 2 MB per message, camera frames ≤ 15 fps.

Rules: unknown fields are ignored; an unknown `t` is logged once and dropped; an action request with no
`action.feedback`/`action.result` within 2 s counts as lost on the brain side.

## Unity → brain

| t | When | Payload (see the schema for every field) |
|---|---|---|
| `hello` | on connect | robot, sim, fw_version, caps {sensors, actions, emotions, clips, face_modes}, config_hash, token? |
| `telemetry` | 10 Hz | pose {x,z,yaw,cov}, vel {v,w}, neck, battery, soc_temp, fan, throttle, mood, safety {estop, active_vetoes}, mode, active_action, attention_target, user {present, speaking, doa[], head_pos?}, room {temp_c,rh,co2,lux,noise_db}, sim_time_scale, emotion |
| `sensors` | 10 Hz | tof {mode, mm[], status[], delta[]}, ir {l,r}, cliff {fl,fr,rl,rr}, imu, enc {l,r}, touch |
| `event` | on change | kind (touch.pat/stroke/hold/double_tap, cliff, dropoff_ahead, obstacle, bump, picked_up, put_down, shake, docked, undocked, charge_full, battery.low/critical, veto, stall, user.present/away/speaking, shutter.closed/open, thermal.throttle, fault, clip.marker), detail, data |
| `action.feedback` / `action.result` | per brain action | action_id, status (accepted, running, succeeded, failed, cancelled, preempted, rejected, timed_out), progress, detail, metrics |
| `frame` (binary) | after `subscribe` | stream, w, h, seq, ts, neck, cam_pose, q 80 + JPEG |
| `photo` (binary) | after `photo.request` | request_id, w, h, q 92 + JPEG |
| `speak.state` | TTS playback | utterance_id, started/finished/interrupted, amp_env? |
| `ui.input` | control panel | kind, panel, value |

Everything in `telemetry`/`sensors` is the robot's own reading or estimate (pose = odometry + markers,
`user.present` = the robot's presence model), never simulator ground truth.

## Brain → Unity

| t | Payload | Unity does |
|---|---|---|
| `hello.ack` | brain_version, session_id, accepted, reason | brain online once heartbeats flow |
| `heartbeat` | 5 Hz: seq, brain_state, modules {stt, llm, vision…} | feeds the firmware brain watchdog |
| `action.request` | action_id, type, args, priority 0–100, timeout_s, source | `ActionServer.Submit` (arbiter, SafetyVeto and watchdog still apply); rejected → `action.result` rejected |
| `action.cancel` | action_id, reason | `ActionServer.Cancel` |
| `face` | op emotion/clip/mode/overlay/caption/gaze + fields | `FaceController` |
| `led` | pattern solid/breathe/chase/rainbow/progress/off, colour, speed, brightness, seconds | LED override |
| `headlights` | level 0–1 | `LedBar.SetHeadlights` |
| `sim.world` | event phone_ring/phone_silence, seconds 0–120 | **simulation only**: the desk phone rings (`PhoneRinger`); the robot has to hear/see it like anything else. RealHAL never sends it |
| `speak` (binary) | utterance_id, text, emotion, sample_rate, interruptible + WAV PCM16 | plays on the robot speaker, lip sync |
| `speak.stop` / `sound` | utterance_id / chirp name, volume | stop / chirp |
| `subscribe` | stream, enabled, fps ≤ 15, w, h | starts/stops `frame` |
| `photo.request` | request_id, res stream/full, flash, countdown_s | countdown on the face, then `photo` |
| `mood.nudge` | energy, curiosity, social (each clamped ±0.2), reason | nudges curiosity/social (energy stays battery-driven) |
| `config.set` | key, value | **whitelist only**: volume, colour_mode, sim_time_scale, privacy.camera/mic/memory, ui.sensors (sensor view on the Unity screen; Unity reports its state with `ui.input` panel `sensors`, value `on`/`off`). Safety settings can never be set; anything else is refused and reported as a `veto` event |
| `ui` | kind toast/panel, toast {text}, panel {timers, alarms, reminders, todos (open to-do items {id, text, done}; optional), chat_line, transcript, intent, latency} | toast / control panel |
| `vision.results` | frame_seq, detections [label, conf, bbox, track_id, name, az, el], gestures, tag_poses | faces become an attention source |

### Alert face
`face {"op":"mode","mode":"alert","args":"kind|title|detail"}` shows a full-screen animation. `kind` is timer, alarm,
reminder or message; `detail` may be empty. The brain repeats it every 2 s while the alert is active, and Unity goes back
to the eyes after 12 s without a repeat. Example: `Protocol/examples/variants/face.alert.json`.

### Face mirror stream (D3 P12)
`subscribe {"stream":"face","fps":5}` makes Unity send `frame` binaries with `stream: "face"`, `format: "png"`,
128×64: the OLED as the robot shows it, for the web dashboard's Live tab. These frames never reach vision.
Example: `Protocol/examples/variants/frame.face.json`. Subscriptions are per stream (`robotcam` and `face` independent).
