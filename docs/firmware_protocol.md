# Pi ↔ RP2040 firmware protocol (UART)

The real robot's Pi 5 talks to the RP2040 over UART0 at **1 Mbaud, 8N1**. In the simulator the same messages
travel inside Unity (FirmwareLoop / IRobotLink); the codec is shared so the real link can be dropped in (P16).

## Framing
```
wire  = COBS( id | seq | body | crc16_be ) 0x00
crc16 = CRC-16/CCITT-FALSE (poly 0x1021, init 0xFFFF, no reflection, no xor-out) over id | seq | body
```
- `id` uint8 message id (table below), `seq` uint8 wrapping sequence (the receiver ACKs commands with the same seq).
- Body ≤ 250 bytes, little-endian fixed point. COBS guarantees no 0x00 inside a frame, so 0x00 resynchronises.
- Bad CRC / COBS → frame dropped and counted; the watchdog covers lost commands.
- Codecs: C# `Assets/DeskBuddy/Scripts/Firmware/Protocol/UartCodec.cs`, Python `Brain/src/percy/hal/uart_codec.py`.
  Golden vectors: `Protocol/uart_vectors.json` (both test suites check them; regenerate only with a codec change).

## Messages (ids mirror PBP)
| id | name | dir | body |
|---|---|---|---|
| 0x01 | HEARTBEAT | Pi→MCU | empty, ≥ 10 Hz, sent only while the brain is alive. Moving and no HEARTBEAT for > 1 s → MCU ramps to 0 |
| 0x10 | DRIVE_VELOCITY | Pi→MCU | int16 mm/s, int16 mrad/s, uint8 mode (0 normal, 1 careful, 2 dock-final); streamed at 50 Hz while moving, 3 missed ticks → MCU ramps to 0 |
| 0x11 | NECK_POSE | Pi→MCU | int16 pan c°, int16 tilt c°, uint16 °/s (MCU clamps to limits + PoseGuard) |
| 0x12 | ESTOP | Pi→MCU | uint8 1 = latch, 0 = release |
| 0x13 | LED_SET | Pi→MCU | 8 × (r,g,b) is too long for small frames: uint8 index, uint8 r, g, b (0xFF = all) |
| 0x14 | CONFIG_SET | Pi→MCU | uint8 key, float32 value. **Safety keys are not in the MCU's key table.** |
| 0x20 | TELEMETRY | MCU→Pi | int32 ticksL, int32 ticksR, int16 mm/s L, R, int8 pwm% L, R, uint16 mV, int16 mA, uint32 safety flags, uint8 cliffs (bit0 FL, bit1 FR, bit2 RL, bit3 RR) — 50 Hz |
| 0x21 | SAFETY_EVENT | MCU→Pi | uint8 rule, uint32 ms, then UTF-8 detail |
| 0x22 | SERVO_STATE | MCU→Pi | int16 pan c°, int16 tilt c°, uint8 flags (bit0 relaxed, bit1 stalled) |
| 0x23 | SENSORS_CLIFF | MCU→Pi | 4 × uint8 range mm |
| 0x7F | ACK | MCU→Pi | uint8 acked id |

## Safety
The MCU's SafetyVeto v2 runs on every 200 Hz tick and is not addressable: there is no message that disables
the cliff veto, servo limits, watchdog or E-STOP. `CONFIG_SET` only knows whitelisted motion tunables.
