# ADR 001: Digital-twin split and the hardware abstraction layer

**Status:** accepted (P0, 2026-12-17)

## Context
PerceptBot D3 has three compute tiers on the real robot: an RP2040 (real-time motor control, safety),
a Raspberry Pi 5 + Hailo-10H (motion stack, AI) and its peripherals. We must develop and grade the
software before the hardware exists, and the same brain must later run on the robot unchanged.

## Decision
Unity is the **body and the world** (a digital twin). Its code is layered like the robot:
- `Scripts/Hardware/`: device models (what the sensors and actuators physically do);
- `Scripts/Firmware/`: what the RP2040 runs (200 Hz motor PI, servo limits, safety veto, watchdog);
- `Scripts/Motion/`, `Scripts/Attention/`: the real-time stack the Pi runs (odometry, mapping, planner,
  action server, look-at). It is C# here because it needs physics access in the sim.
The Python brain (`Brain/src/percy`) talks to the body only through a **HAL** interface
(`percy/hal/base.py`). `SimHAL` speaks PBP over a WebSocket to Unity; `RealHAL` speaks the binary UART
protocol to the RP2040 and drives the Pi's own peripherals. The brain sends **high-level actions** only
and never raw motor PWM.

## Consequences
- Swapping the sim for the robot means writing `RealHAL`, not changing the brain.
- The UART codec is implemented in C# and Python with shared golden vectors, which proves the swap.
- Robot logic may only read simulated sensors; ground truth is limited to sensor simulators,
  `SimulationOracle`, gizmos and the synthetic-data labeller (each access is commented).
