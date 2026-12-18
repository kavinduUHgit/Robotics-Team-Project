# PerceptBot D3: RP2040 firmware (skeleton)

The real-time MCU: a 200 Hz motor PI, servo limits, **SafetyVeto v2** and the watchdog. It mirrors the Unity firmware
model (`Assets/DeskBuddy/Scripts/Firmware/`) rule for rule. Link to the Pi: `docs/firmware_protocol.md`. Pins:
`docs/hardware/pinmap.md`.

```
include/percy_config.h   pins + every tunable (Appendix A); safety values are compile-time constants
src/core/                portable C, host-tested:
  uart_codec.c           COBS + CRC-16/CCITT framing (golden vectors shared with C# and Python)
  safety.c               SafetyVeto v2: E-stop, watchdog, cliffs (forced 30 mm + lock), ToF drop-off, obstacle,
                         picked-up, stall, battery, thermal, speed caps — in the spec's priority order
  motor_pi.c             per-track PI (anti-windup, accel limit, dead-band), stall detection, mixing
  servo_guard.c          neck soft-limit clamp + rate limit (centi-degrees)
  sensors.c              cliff 2-of-3 debounce, ToF obstacle (centre 4×2) and drop-off (bottom row vs calibration)
  config_table.c         CONFIG_SET whitelist (motion tunables only; no safety keys)
src/loop.c               the 200 Hz tick: UART in → sensors → veto → PI/servos → telemetry/events out
src/main.c               Pico entry
src/hw/hw.h              hardware interface; hw_pico.c (Pico SDK), tests/hw_fake.c (host)
src/hw/ws2812.pio        LED driver (pico-examples, BSD-3-Clause)
tests/                   host tests: golden vectors, ≥ 25 table-driven veto cases + guards, loop smoke test
```

## Build
- **Host tests** (no SDK). These ran on the dev Mac: 28 + 122 + 3 checks pass.
  ```bash
  make -C Firmware/rp2040 -f Makefile.host test
  # or with CMake:
  cmake -S Firmware/rp2040 -B build-host -DPERCY_HOST_TESTS=ON && cmake --build build-host && ctest --test-dir build-host
  ```
- **Firmware** (needs the Pico SDK 2.x and arm-none-eabi-gcc). `hw_pico.c` compiles only with the SDK and **has not
  been compiled yet** on this machine:
  ```bash
  export PICO_SDK_PATH=~/pico-sdk
  cmake -S Firmware/rp2040 -B build-fw && cmake --build build-fw -j   # → build-fw/percy_fw.uf2
  ```

## Bring-up TODOs (`TODO(bring-up)` in hw_pico.c)
1. **VL6180X ×4.** XSHUT readdress (FL 0x2A, FR 0x2B, RL 0x2C, RR 0x2D), ST's SR03 settings, continuous ranging at
   50 Hz.
2. **VL53L5CX.** ST ULD driver (firmware upload), 8×8 at 15 Hz.
3. **ICM-42688-P** over SPI: 200 Hz, ±2 g, ±500 dps.
4. **VCNL4040 ×2** (one per I2C bus, both 0x60) and the MPR121 touch controller.
5. **Encoders.** Replace the GPIO-IRQ fallback with the PIO quadrature program from pico-examples.
6. **Servos.** Calibrate `SERVO_US_PER_DEG` per servo.
7. **LED_SET.** Frame buffer to `hw_leds`.

## Safety
The veto runs every tick and has no off switch: no UART message disables it, and `CONFIG_SET` knows only
motion tunables. The physical E-stop latches; only an explicit `ESTOP 0` from the Pi releases it. Non-finite or corrupt
commands are ignored.
