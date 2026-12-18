---
name: tune-hardware-param
description: Tune a PerceptBot D3 hardware or control parameter (ToF thresholds, cliff debounce, neck speed limits, drive caps, battery, thermal, watchdog) in the ScriptableObject configs, keeping tests and docs in step. Use when asked to change how a sensor, motor, servo or safety threshold behaves.
---

# Tune a hardware parameter

All tunables live in ScriptableObjects; there are no magic numbers in code.

| What | Class | D3 asset |
|---|---|---|
| Body, neck, drive, ToF, cliff, IR, IMU, touch, mics, camera, OLED, LEDs, battery, thermal | `Scripts/Hardware/HardwareConfigD3.cs` | `Assets/DeskBuddy/Config/D3/HardwareConfig_D3.asset` |
| Safety (veto distances, speed caps, watchdog) | `Core/Config/SafetyConfig.cs` | `Config/D3/SafetyConfig_D3.asset` |
| Motion (PI gains, primitives, docking) | `Scripts/Motion/MotionConfigD3.cs` | `Config/D3/MotionConfig_D3.asset` |
| Sensors, nav, behaviours, demo | `SensorConfig`, `NavConfig`, `BehaviourConfig`, `DemoConfig` | `Config/D3/*_D3.asset` |

The defaults match spec Appendix A (`docs/PERCEPTBOT_D3_SPEC.md`).

## Steps
1. Find the field (`grep -rn "fieldName" Assets/DeskBuddy/Scripts`). Change it in the **asset** (Inspector, or the YAML
   in the `.asset`). Change the C# initialiser only if the default itself is wrong.
2. Respect the physics conventions:
   - 200 Hz fixed step.
   - ArticulationDrive targetVelocity is in deg/s; damping is per rad/s.
   - Servo hard limits are the mechanical stops.
3. **Safety parameters.** Safety limits may only get **stricter** without an ADR: cliff threshold, `stop_m`, watchdog
   timeout, servo soft limits. Loosening one needs a new ADR in `docs/adr/` explaining why, plus updated T1/T16/T17
   targets. No runtime path (PBP `config.set`, console, UI, LLM) may write safety fields.
4. Update the hardware notes in `docs/hardware/` if a real-part value changed.
5. Verify:
   - EditMode `D3HardwareTests`, `D3MotionTests`, `D3NeckTests`, `SafetyVetoV2Tests`.
   - Scenario T1 (edge forward and reverse), plus the scenario for the part (T8 ToF, T11 neck, T16 watchdog,
     T18 battery).
   - Then WASD, edge stop and dock still work without the brain.
