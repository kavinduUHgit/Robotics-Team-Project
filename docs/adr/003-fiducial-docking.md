# ADR 003: Fiducial (AprilTag) docking replaces the IR beacon

**Status:** accepted (P0)

## Context
D2 docked with a 38 kHz IR beacon (two coded fans) and a TSOP receiver. The D3 bill of materials has
no IR receiver, but it has a camera in the face, a VL53L5CX 8×8 ToF and pogo pins.

## Decision
The D3 dock carries an **AprilTag 36h11 id 0** (30 mm) on its back wall. Docking is a state machine:
SEARCH (neck sweep, then body turns) → ACQUIRE (tag pose from the camera) → ALIGN (approach point
0.18 m out on the dock axis) → APPROACH (visual servo, 0.06 m/s) → FINAL (tag out of view: ToF to the
back wall + odometry, 0.03 m/s) → CONTACT (pogo) → CHARGING (re-localise). In Unity the tag detector is
simulated by projecting the tag corners into the robot camera with an occlusion check and 1.5 px noise;
in webcam/real mode the brain can supply `pupil-apriltags` detections.

## Consequences
- One less board; the camera is used for something it is good at.
- Docking needs light and line of sight; the ToF final approach covers the last few cm where the tag
  leaves the field of view.
- The D2 IR beacon scripts stay in the repo, disabled, for the legacy scene.
