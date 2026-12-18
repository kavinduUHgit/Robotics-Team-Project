# Deploying percy on the Raspberry Pi 5

The target is a Raspberry Pi 5 (8 GB) + AI HAT+ 2 (Hailo-10H), Raspberry Pi OS **Bookworm 64-bit Lite**. The brain is the
same code as on the laptop; profile `pi5` selects RealHAL (UART to the RP2040, ADR 001), smaller models and lower
vision fps. Wiring: `docs/hardware/pinmap.md`. Power: `docs/hardware/power.md`. Firmware: `Firmware/rp2040/README.md`.

## 1. OS and interfaces
```bash
sudo apt update && sudo apt full-upgrade -y
sudo apt install -y git build-essential cmake libasound2-dev libportaudio2 i2c-tools python3-dev
sudo raspi-config nonint do_serial_hw 0      # UART hardware on
sudo raspi-config nonint do_serial_cons 1    # no login console on it
sudo raspi-config nonint do_spi 0
sudo raspi-config nonint do_i2c 0
```
Append to `/boot/firmware/config.txt`, then reboot:
```ini
usb_max_current_enable=1          # 5 A from the buck, not a PD supply (power.md)
dtparam=uart0=on                  # GPIO14/15 → RP2040, appears as /dev/ttyAMA0
dtparam=spi=on                    # SSD1309 OLED on SPI0 CE0 (DC GPIO25, RST GPIO24)
dtparam=i2c_arm=on                # room sensors + INA219 on I2C1 (GPIO2/3)
dtoverlay=googlevoicehat-soundcard   # I2S: ICS-43434 mics in + MAX98357A out (BCLK 18, LRCLK 19, DIN 20, DOUT 21)
camera_auto_detect=1              # IMX219 on CAM/DISP 0
dtparam=pciex1_gen=3              # AI HAT+ 2
```
Check: `ls /dev/ttyAMA0 /dev/spidev0.0`, `i2cdetect -y 1` (0x10, 0x40, 0x44, 0x62), `arecord -l`, `rpicam-hello -t 2000`,
`hailortcli fw-control identify`.

## 2. Brain
```bash
curl -LsSf https://astral.sh/uv/install.sh | sh
git clone <repo> ~/perceptbot && cd ~/perceptbot/Brain
uv sync --extra robot --extra stt --extra memory --extra vision --extra audio
uv run percy models --profile pi5          # vision, voices, embeddings into Brain/models (git-ignored)
```
**LLM.** Install Ollama for ARM64 (`curl -fsSL https://ollama.com/install.sh | sh`), then `ollama pull qwen2.5:1.5b`,
or `ollama create percy -f Modelfile` with the tuned GGUF from `make train-llm`.
**STT.** Profile `pi5` uses faster-whisper `base.en` int8. whisper.cpp is the faster option on the Pi: build it with
`cmake -B build && cmake --build build -j4`, then use `stt: whisper-cpp` once its adapter is added (see
`docs/hailo_port.md`).
**Vision.** The Hailo path is described in `docs/hailo_port.md` (compile the ONNX models with the Hailo Dataflow
Compiler, then run them through `hailo_platform`).

## 3. Services
`/etc/systemd/system/percy.service`:
```ini
[Unit]
Description=PerceptBot percy brain
After=network-online.target ollama.service sound.target
Wants=ollama.service

[Service]
User=pi
WorkingDirectory=/home/pi/perceptbot/Brain
ExecStart=/home/pi/.local/bin/uv run percy run --profile pi5
Restart=on-failure
RestartSec=3
Environment=PYTHONUNBUFFERED=1

[Install]
WantedBy=multi-user.target
```
The Ollama installer creates `ollama.service`. Add `Environment=OLLAMA_KEEP_ALIVE=30m` with
`sudo systemctl edit ollama`.
```bash
sudo systemctl daemon-reload && sudo systemctl enable --now ollama percy
journalctl -u percy -f
```
**Log rotation.** structlog writes to journald. Cap it in `/etc/systemd/journald.conf` with `SystemMaxUse=200M`.
Rotate `Brain/data/logs/` with `/etc/logrotate.d/percy`:
```
/home/pi/perceptbot/Brain/data/logs/*.log { weekly rotate 4 compress missingok notifempty copytruncate }
```

## 4. Bring-up order (one subsystem at a time)
1. **Firmware.** Flash `percy_fw.uf2`: hold BOOTSEL, plug in USB, copy the file. With the motors **unpowered**,
   start `percy run --profile pi5`. The dashboard shows *pbp available: UART /dev/ttyAMA0*, and
   `robot.mcu_telemetry` arrives at 50 Hz (battery mV, cliffs).
2. **E-stop.** Press it: telemetry safety flags show `ESTOP`. A DRIVE_VELOCITY is refused.
3. **Cliffs.** Hold each VL6180X over an edge: the cliff bit sets and a `CLIFF_*` safety event arrives.
4. **Motors.** Tracks off the ground: drive from the dashboard's remote-drive page (`/drive`, capped at 0.12 m/s).
   Check the encoder signs (forward = positive ticks on both sides) and that killing `percy` stops the tracks
   within 1 s (heartbeat watchdog).
5. **Neck.** Send `neck()` poses. Calibrate `SERVO_US_PER_DEG` per servo so ±88° reaches the soft limits without
   buzzing at the stops.
6. **ToF and IR.** Point at a box at 10, 20 and 40 cm. Compare with T8 (ToF bench) in the twin.
7. **Desk test.** On the real desk, hold drive towards the edge, forwards and **in reverse**: the robot must stop
   every time (T1 on hardware).

## 5. What is not ported yet
- **The Pi motion stack.** Odometry, mapping, the planner, the action server and look-at are C# in the twin
  (`Assets/DeskBuddy/Scripts/Motion`, `Scripts/Attention`). Until they are ported to Python on the Pi, RealHAL
  rejects high-level actions (`dock`, `move_distance`, `come_here`, ...) with that reason. Remote drive, neck poses,
  E-stop and every firmware safety rule already work.
- **Pi peripherals in RealHAL.** The SSD1309 face (luma.oled, using the same 128×64 frames the twin streams as PNG),
  I2S speech playback and the CSI camera to the vision module. Each is its own bring-up step.
- **Full PBP telemetry.** Pose and mood come from the motion stack. Until it is ported, `hal.telemetry` is `None`
  and skills that read it report "not available".
