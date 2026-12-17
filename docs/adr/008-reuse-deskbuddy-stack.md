# ADR 008: Upgrade the DeskBuddy C# stack in place rather than rewrite it

**Status:** accepted (P0)

## Context
DESKBUDDY phases 0–9 built a working C# robot stack: an in-process firmware loop with a safety veto,
sensor models, a 10 Hz brain with a subsumption arbiter, occupancy grid + A*, docking, perception,
commands/intents, mood, HUD, scenario tests T1–T11 and 207 EditMode tests. D3 changes the body
(tracks, neck, face, many sensors) and adds a Python brain.

## Decision
Keep the architecture and upgrade it:
- `FirmwareLoop` stays the RP2040 layer (now 200 Hz) and gains the D3 devices; `SafetyVeto` grows to v2.
- The C# `RobotBrain` + behaviours become the **motion stack's Offline mode** (all DESKBUDDY behaviours)
  and host the new `BrainAction` layer (below safety, above autonomous behaviours).
- `IRobotLink` remains the firmware ↔ motion-stack boundary; PBP is the motion-stack ↔ brain boundary.
- D2-only parts (sonar, IR beacon, wheel drive) are kept for `DeskBuddy_D2_Legacy.unity`.

## Consequences
- Every phase stays runnable (WASD, edge safety, docking) and the existing tests keep guarding it.
- Some names keep their D2 history (e.g. `PerceptBot` prefab for D2, `PerceptBotD3` for D3).
