# PerceptBot D3: pin map

The single source for wiring. Firmware constants: `Firmware/rp2040/include/percy_config.h`. Pi overlays:
`docs/deploy_pi.md`. Physical pin numbers refer to the 40-pin header; "GPIO" is the BCM number.

## Raspberry Pi 5 (with AI HAT+ 2 on a stacking header)

| Function | Part | Bus / signal | GPIO | Header pin |
|---|---|---|---|---|
| Face display | SSD1309 128×64 | SPI0 MOSI | 10 | 19 |
| | | SPI0 SCLK | 11 | 23 |
| | | SPI0 CE0 | 8 | 24 |
| | | DC | 25 | 22 |
| | | RST | 24 | 18 |
| Microphones ×2 | ICS-43434 (L/R by SEL pin) | I2S BCLK | 18 | 12 |
| | | I2S LRCLK | 19 | 35 |
| | | I2S DIN (mics → Pi) | 20 | 38 |
| Speaker amp | MAX98357A | I2S DOUT (Pi → amp) | 21 | 40 |
| Camera | IMX219 | CSI ribbon **CAM/DISP 0** | — | — |
| RP2040 link | UART0 | TX → RP2040 RX (GPIO1) | 14 | 8 |
| | | RX ← RP2040 TX (GPIO0) | 15 | 10 |
| Room sensors | SHT45 0x44, SCD40 0x62, VEML7700 0x10, INA219 0x40 | I2C1 SDA | 2 | 3 |
| | | I2C1 SCL | 3 | 5 |
| Mute button | momentary to GND | input, pull-up | 5 | 29 |
| Mute LED | red LED + 330 Ω | output | 6 | 31 |
| AI accelerator | Hailo-10H (AI HAT+ 2) | PCIe FPC | — | — |
| Cooling | Active Cooler | fan header (4-pin JST) | — | — |

The UART is 1 Mbaud 8N1 (`Protocol`: `docs/firmware_protocol.md`). Disable the serial console on it
(`raspi-config` → Interface → Serial: login shell **no**, hardware **yes**).

## RP2040 (motion/safety MCU)

| Function | Part | Signal | GPIO | Notes |
|---|---|---|---|---|
| Pi link | UART0 | TX / RX | 0 / 1 | 1 Mbaud, COBS + CRC-16 |
| Left track | DRV8833 | AIN1 / AIN2 | 2 / 3 | 20 kHz PWM, slow decay |
| Right track | DRV8833 | BIN1 / BIN2 | 4 / 5 | |
| Left encoder | magnetic, 1200 cpr at sprocket | A / B | 6 / 7 | PIO quadrature (IRQ fallback for bring-up) |
| Right encoder | | A / B | 8 / 9 | |
| Pan servo | ES9051 | PWM 50 Hz | 10 | **separate 5 V 2 A rail**, common ground |
| Tilt servo | ES9051 | PWM 50 Hz | 11 | |
| Depth + cliffs + IR #1 | VL53L5CX 0x29 → readdress, 4× VL6180X, VCNL4040 #1 0x60 | I2C0 SDA / SCL | 12 / 13 | 1 MHz (Fm+), 2.2 kΩ pull-ups |
| Cliff XSHUT | VL6180X FL / FR / RL | XSHUT | 14 / 15 / 21 | RR has no XSHUT and is readdressed last |
| IMU | ICM-42688-P | SPI0 MISO / CS / SCK / MOSI | 16 / 17 / 18 / 19 | 10 MHz |
| E-stop | latching mushroom switch to GND | input, pull-up | 20 | active low; latches the veto |
| LEDs | 8× WS2812B-2020 | PIO data via 74AHCT125 | 22 | 3.3 → 5 V level shift, 330 Ω series |
| IR #2 + touch | VCNL4040 #2 0x60, MPR121 0x5A | I2C1 SDA / SCL | 26 / 27 | 400 kHz |
| Battery sense | 2S pack | ADC2 via 100 k / 33 k | 28 | ×4.03; 100 nF to GND |

I2C addresses after bring-up: VL53L5CX 0x29 (initialise it **after** the VL6180X readdress, or hold its LPn low),
VL6180X FL 0x2A, FR 0x2B, RL 0x2C, RR 0x2D, VCNL4040 0x60 (one per bus), MPR121 0x5A.
