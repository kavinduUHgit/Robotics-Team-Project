# ADR 010: Demo Director v2 acts only as a user would, and skips on failure

**Status:** accepted (P15)

## Context
The viva demo must run end to end three times without anyone touching it (spec 20). The D2 director waited on
each step until its timeout and then carried on silently. D3 adds steps that depend on the Python brain (LLM
answer, brain-owned timer, watchdog), and the brain may be down on the day.

## Decision
- `DemoDirectorD3` (F1 on D3) does only what a person at the desk could do:
  - speak: `ui.input` panel `say` to the brain, or the Offline interpreter;
  - press scene keys (U avatar, Y window, F9 link, P photo), touch the pads, hold W.
  The single test hook is the forced-low battery (as in D2). It never reads ground truth to steer the robot.
- Every step has a success condition on robot-visible state (telemetry, event codes) and a timeout.
  - On timeout the step is marked *skipped*, the caption says so, active commands are cancelled, and the demo
    moves on.
  - Brain-only steps are skipped with a caption when the brain is not linked.
- Every run writes `TestResults/demo/demo_<ts>.csv`, so "3× without intervention" is measured, not claimed.
- Typed lines reuse the existing `ui.input` message (free `panel`/`value`), so the PBP schema is unchanged.
  The brain treats `panel == "say"`, `kind == "text"` exactly like a transcript.
- The D2 `DemoDirector` stays for the D2 scene and forwards F1 to v2 when v2 is present.

## Consequences
- The demo degrades instead of hanging; the CSV shows which subsystem failed.
- `say` lines skip the microphone and STT, so the demo doesn't prove the audio front end. T13 and live speech
  cover that.
