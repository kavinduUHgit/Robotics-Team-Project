---
name: viva-demo
description: Prepare and run the PerceptBot D3 viva demo - start-up checklist, Demo Director v2 (F1, 12 steps), fallbacks, evidence map. Use when asked to rehearse, run or troubleshoot the demo, or to prepare viva material.
---

# Viva demo

The full runbook is `docs/VIVA_RUNBOOK.md`. Read it first.

## Start
1. `ollama serve`, and check `ollama list` shows the persona model.
2. `make demo`: the brain, with the dashboard at `http://localhost:8081` (8080 is the MCP-for-Unity server).
3. Unity: open `Assets/DeskBuddy/Scenes/DeskBuddy.unity` and press Play. The top bar should show the brain linked.
4. If the scene is broken, rebuild it with menu `DeskBuddy/D3/Swap Scene To D3` (idempotent).
5. Press `F1`. That is Demo Director v2: `Scripts/Testing/Demo/DemoDirectorD3.cs`, 12 steps, about 4 minutes.
   `F1` again aborts.

## How it works
- Each step only does what a person could do:
  - speak (to the brain via `ui.input` panel `say`, or to the Offline interpreter);
  - press scene keys (U, Y, F9, P), touch the pads, hold W;
  - the one test hook is the forced-low battery.
- Each step has a timeout (`DemoConfig.v2StepTimeout`, docking `v2DockTimeout`) and is skipped on failure.
- Steps 5, 6 and 11 need the brain. Without it they are skipped with a caption.
- Every run writes `TestResults/demo/demo_<ts>.csv`.
  - **Done when** three consecutive runs show 12/12 ok without anyone touching anything.

## Troubleshooting
| Symptom | Check |
|---|---|
| F1 does nothing | `brain.Ready`? Is a `DemoDirectorD3` on the App object, enabled? Re-run `DeskBuddy/Install Robot Software` |
| Step 3 skipped | `DemoConfig.edgeSpot` / `edgeHeadingDeg` for the D3 desk layout; T1 should pass |
| Step 9 skipped | Is the phone visible to the camera? Detector registered (`make train-vision`) or the COCO fallback |
| Step 11 fails "no reconnect" | Brain still running? `F9` toggles the link; reconnect within `brainReconnectTimeout` |
| Step 12 times out | Docking v2: is the marker visible (T3 counts marker sightings)? Battery forced to `forcedBatteryPercent` |
