# ADR 007: Webcam mode for perception (hardware-in-the-loop)

**Status:** accepted (P0)

## Context
Face recognition, gestures, nods and blinks need a real person. The Unity avatar is good for geometry
(look-at, framing) but not for perception models trained on real faces.

## Decision
The brain's vision pipeline has two sources: `unity` (robot-camera frames over PBP) and `webcam` (the
Mac camera via OpenCV). In webcam mode perception results come from the real camera, and the real
user's face position drives the avatar's head in Unity so the simulated robot looks at the real person.

## Consequences
- Demos show real perception; sim-only runs stay fully reproducible.
- macOS asks for camera permission on first use (documented in the runbook).
