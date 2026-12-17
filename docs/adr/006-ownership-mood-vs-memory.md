# ADR 006: Mood is owned by Unity; timers, reminders and memory by the brain

**Status:** accepted (P0)

## Context
Two processes could each hold state about the robot's "life". Split ownership causes drift.

## Decision
| Data | Owner |
|---|---|
| Pose, sensors, safety state, battery, servo angles, **mood** | Unity (body) |
| Timers, alarms, reminders, to-do, memory, people, photos, conversation | Brain |
| Current expression/clip | Unity FX engine (brain requests) |
| Current high-level action | Unity action server (brain requests/cancels) |

Mood reacts to body events in milliseconds (pat, pick-up, edge scare) even when the brain is offline,
so it lives with the body; the brain nudges it with `mood.nudge`. Everything that must persist across
restarts lives in the brain's SQLite store.

## Consequences
- Offline mode keeps a living robot (mood, expressions, behaviours) without the brain.
- Unity only displays brain-owned lists (timers, reminders) from `ui.panel` messages.
