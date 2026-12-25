# PerceptBot D3 / DeskBuddy — notes for Claude Code

A LOOI-style desk companion robot built as a **digital twin**: Unity 6 (URP) simulates the body and the world;
a Python brain ("percy") talks to it over the PBP protocol and will later run unchanged on the real robot
(Raspberry Pi 5 + Hailo-10H + RP2040).

- Spec: `docs/PERCEPTBOT_D3_SPEC.md` (D3, current). Older: DESKBUDDY (see `PROGRESS.md`).
- Progress and decisions: `PROGRESS_D3.md` (D3 phases P0–P16), `PROGRESS.md` (DESKBUDDY phases 0–9).
- Architecture decisions: `docs/adr/` (001–012). Protocol: `Protocol/PBP_v1.md`.
- Viva: `docs/VIVA_RUNBOOK.md` (F1 = Demo Director v2). Results: `docs/RESULTS.md` (`make report`).

## Architecture (one paragraph)
Unity layers mirror the robot: `Scripts/Hardware` (device models) → `Scripts/Firmware` (RP2040: 200 Hz motor PI,
servo limits, **SafetyVeto**, watchdog) → `Scripts/Motion` + `Scripts/Attention` + `Scripts/Brain` + `Scripts/Behaviours`
(the Pi's real-time stack and Offline-mode behaviours) → `Scripts/Face` + `Scripts/Choreography` (expressions).
`Scripts/Bridge` is the PBP WebSocket client. The Python brain (`Brain/src/percy`) does voice, LLM, skills, memory,
vision and the web dashboard, and only ever sends **high-level actions** (never PWM). See ADR 001 and 008.

| Owner | Data |
|---|---|
| Unity | pose, sensors, safety state, battery, servo angles, **mood**, current expression/action |
| Brain | timers, alarms, reminders, to-do, memory, people, photos, conversation |

## Where things live
- `Assets/DeskBuddy/Scripts/` C# (asmdefs: `DeskBuddy.Runtime`, `DeskBuddy.Editor`, tests in `Assets/DeskBuddy/Tests/`).
- `Assets/DeskBuddy/Config/` ScriptableObject configs (all tunables; D3 hardware in `HardwareConfig_D3.asset`).
- `Assets/DeskBuddy/Scenes/DeskBuddy.unity` (D3) and `DeskBuddy_D2_Legacy.unity` (D2 regression; never delete).
- `Assets/DeskBuddy/Models/PerceptBotD3/` the D3 FBX (import settings applied by `PerceptBotD3Importer`).
- `Brain/` Python brain (uv project). `Protocol/` schemas + golden examples. `Firmware/rp2040/` real firmware skeleton.
- `CAD/` is **read-only reference** (STEP, blueprint, renders). Don't edit it.
- `docs/` ADRs, screenshots, results, runbook, hardware notes.

## How to run
- Unity: open `DeskBuddy.unity`, Play. Works fully **Offline** (no brain needed). `H` shows the key map.
- Rebuild/repair the scene: menu `DeskBuddy/D3/Swap Scene To D3` (dock + robot + software, idempotent), or
  `DeskBuddy/D3/Build D3 Robot` then `DeskBuddy/Install Robot Software` (works in both scenes; mode from the robot root name).
- Realistic look (D3 scene only, visuals only, never colliders): menu `DeskBuddy/D3/Make Environment Realistic` (idempotent;
  code in `Scripts/Editor/Realism/`). `Shift+F7` = Cinematic (traced light) / Fast; `F7` = time of day; camera view 6 = Room.
  Only the view cameras use the cinematic renderer (index 1); the robot camera must stay on renderer 0.
- Brain: `make setup` once, then the HUD button "Turn on control panel" (`BrainLauncher`) or `make brain` (WebSocket `ws://127.0.0.1:8765/pbp`, dashboard `http://localhost:8081`; phones pair with the QR
  code under "Connect a phone", ADR 012).
  Port 8080 is taken by the MCP-for-Unity server on this machine (ADR 009).
- Tests: Unity Test Runner (EditMode + PlayMode); scenarios `F5` (D3: T1–T12, T16–T19, T21–T23 → `TestResults/latest/`);
  brain `make test` (pytest + golden conversations on FakeUnity + core coverage ≥ 70 %), `make evals`, `make report`.
- Demo: `F1` (Demo Director v2, 12 steps, skip-on-fail, log in `TestResults/demo/`).

## Conventions
- C#: namespaces `DeskBuddy.<Area>`; one class per file, < ~300 lines; `///` docs on public APIs; no magic numbers
  (put them in a config ScriptableObject); interfaces for swappable parts; events for decoupling; no
  `FindObjectOfType` in hot paths; no allocations in `FixedUpdate`.
- Input System only (`Keyboard.current`), never the legacy `Input` class.
- **Domain reload is disabled** in Play mode: reset every static with `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]`.
- Physics runs at 200 Hz (fixed timestep 0.005 s). ArticulationDrive targetVelocity is deg/s; damping is per rad/s.
- Python: 3.11 via uv, `src/` layout, type hints, ruff + mypy --strict on core, pytest, structlog, pydantic v2.
- Commit after each phase on branch `d3`: `feat(d3-pNN): ...`. Never rewrite history.

## Safety rules (never break these)
1. Robot logic (firmware, motion stack, brain) uses only simulated sensor readings, its own estimates and memory.
   Ground truth is allowed only in sensor simulators, `SimulationOracle`, gizmos and the synthetic-data labeller,
   with a comment at each access.
2. Nothing may bypass the firmware safety layer: no PBP message, LLM tool, console command or UI button may disable
   the SafetyVeto, the cliff veto, the servo limits or the watchdog. `config.set` has a whitelist that excludes safety.
   Review check: `grep -rn "Veto\|SafetyConfig\|EStop" Brain Assets/DeskBuddy/Scripts/Bridge` for new write paths.
3. Keep it runnable: after every change D3 still drives with WASD, stops at the desk edge and docks, without the brain.

## Protocol changes
One commit = schema (`Protocol/schemas`) + golden example (`Protocol/examples`) + C# DTO + Python model + both
contract tests. Use the `protocol-change` skill.

## Privacy
`Brain/data/` (memory DB, photos, face templates, recordings, logs) and `Brain/models/` are git-ignored: never commit
them. Raw audio is never written to disk unless `debug.record_audio: true`.

## Project skills
`.claude/skills/`: add-expression, add-brain-skill, add-intent, protocol-change, tune-hardware-param, run-all-tests,
train-models, viva-demo.
