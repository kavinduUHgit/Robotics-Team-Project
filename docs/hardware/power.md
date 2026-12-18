# PerceptBot D3: power

## Tree
```
2S 18650 (3500 mAh, 7.2 V nom, 8.4 V full)
  └─ 2S BMS (balance, over-discharge 6.0 V, over-current)
       └─ 3 A blade fuse
            └─ reverse-polarity P-MOSFET (ideal-diode style, Vgs-protected)
                 ├─ Buck A: 5.1 V 5 A ─→ Pi 5 (USB-C PD not used: GPIO 5 V pins via a 5 A rated path)
                 │                       + AI HAT+ 2, camera, OLED, mics, amp, room sensors
                 ├─ Buck B: 5.0 V 2 A ─→ servos ×2 + WS2812 ×8 + headlights (noisy loads kept off the Pi rail)
                 ├─ DRV8833 VM (battery direct, 7.2 V; 10 µF + 100 µF bulk at the driver)
                 └─ divider 100 k / 33 k ─→ RP2040 ADC2 (battery sense)
RP2040 3.3 V: from its own LDO, fed by Buck A.  Dock: 8.4 V CC/CV charger via pogo pins into the BMS.
```
- Add `usb_max_current_enable=1` to `/boot/firmware/config.txt`. The Pi is not fed by a PD supply, so
  without it USB peripherals are limited to 600 mA.
- **Star ground.** Bring the battery negative, both bucks, the DRV8833 and the RP2040 together at one point.
  Keep servo and motor return currents out of the I2C/SPI ground path.
- The INA219 (0x40, Pi I2C1) sits on the battery positive after the fuse and reports pack current to the brain.

## Budget (spec 4.5)

| Brain state | Pi + Hailo W | Peripherals W | At battery W (÷ 0.9 buck efficiency) |
|---|---|---|---|
| Sleep on dock | 2.5 | 0.4 | 3.2 |
| Idle companion | 5.0 | 1.5 | 7.2 |
| Listening + vision | 6.5 | 1.8 | 9.2 |
| LLM generating | 10.5 | 2.9 | 14.9 |

Driving adds 0.5–2.5 W (motors); moving servos add 0.1–0.6 W. The usable energy is 21 Wh, so:
- about 1.4 h of continuous LLM chat (T18);
- about 2.9 h idle;
- docking at the low-battery threshold leaves margin for the trip home.

## Checks before first power-up
1. With the BMS disconnected, check continuity of the fuse and polarity at every connector.
2. Set Buck A to 5.10 V and Buck B to 5.00 V **with no load attached**.
3. Connect the RP2040 alone first: the E-stop LED pattern shows, and UART telemetry arrives on the Pi.
4. Then the servos (relaxed until the first NECK_POSE), then the motors with the tracks off the ground.
