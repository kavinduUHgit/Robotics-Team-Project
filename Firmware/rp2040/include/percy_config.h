/* PerceptBot D3 RP2040 firmware: pins and tunables (spec 21 + Appendix A). One place for every number. */
#ifndef PERCY_CONFIG_H
#define PERCY_CONFIG_H

/* ---- loop rates ---- */
#define CONTROL_HZ 200            /* motor PI + SafetyVeto */
#define TELEMETRY_HZ 50
#define CLIFF_HZ 50
#define TOF_HZ 15

/* ---- pins (RP2040 GPIO) — see docs/hardware/pinmap.md ---- */
#define PIN_UART_TX 0             /* UART0 to the Pi (Pi side: GPIO14/15) */
#define PIN_UART_RX 1
#define UART_BAUD 1000000
#define PIN_MOTOR_AIN1 2          /* DRV8833 */
#define PIN_MOTOR_AIN2 3
#define PIN_MOTOR_BIN1 4
#define PIN_MOTOR_BIN2 5
#define PIN_ENC_L_A 6             /* PIO quadrature (A, A+1) */
#define PIN_ENC_R_A 8
#define PIN_SERVO_PAN 10          /* 50 Hz PWM, separate 5 V 2 A rail */
#define PIN_SERVO_TILT 11
#define PIN_I2C0_SDA 12           /* VL53L5CX (1 MHz), 4x VL6180X, VCNL4040 #1 */
#define PIN_I2C0_SCL 13
/* VL6180X XSHUT: hold three in reset, readdress the free one, release the next (RR has no XSHUT: it is readdressed last). */
#define PIN_XSHUT_CLIFF_FL 14
#define PIN_XSHUT_CLIFF_FR 15
#define PIN_XSHUT_CLIFF_RL 21
#define PIN_IMU_MISO 16           /* ICM-42688-P on SPI0 */
#define PIN_IMU_CS 17
#define PIN_IMU_SCK 18
#define PIN_IMU_MOSI 19
#define PIN_ESTOP 20              /* physical E-stop, active low, pull-up */
#define PIN_WS2812 22             /* PIO via 74AHCT125 level shifter */
#define PIN_I2C1_SDA 26           /* VCNL4040 #2 (0x60) + MPR121 (0x5A) */
#define PIN_I2C1_SCL 27
#define PIN_BATTERY_ADC 28        /* ADC2, divider 100k/33k */
#define BATTERY_DIVIDER 4.03f     /* (100k + 33k) / 33k */

/* ---- drive (Appendix A) ---- */
#define TRACK_RADIUS_M 0.016f
#define TRACK_SPACING_M 0.100f
#define COUNTS_PER_REV 1200
#define TOP_SPEED_MPS 0.24f
#define NORMAL_CAP_MPS 0.15f
#define CAREFUL_CAP_MPS 0.08f
#define DOCK_FINAL_MPS 0.03f
#define ACCEL_MPS2 0.8f
#define PWM_DEADBAND 0.12f
#define MOTOR_KP 2.5f
#define MOTOR_KI 18.0f
#define STOP_DECEL_S 0.2f         /* watchdog: decelerate to 0 within this */
#define STOP_PLUG_PWM 0.6f        /* watchdog: active braking against remaining motion is capped at this PWM */

/* ---- neck ---- */
#define PAN_HARD_MIN_CDEG (-9000)
#define PAN_HARD_MAX_CDEG 9000
#define PAN_SOFT_MIN_CDEG (-8800)
#define PAN_SOFT_MAX_CDEG 8800
#define TILT_HARD_MIN_CDEG (-2000)
#define TILT_HARD_MAX_CDEG 3000
#define TILT_SOFT_MIN_CDEG (-1900)
#define TILT_SOFT_MAX_CDEG 2900
#define NECK_MAX_DPS 360
#define SERVO_STALL_MS 300

/* ---- safety (Appendix A). Not writable by CONFIG_SET. ---- */
#define CLIFF_THRESHOLD_MM 20
#define CLIFF_DEBOUNCE_OF 3       /* 2 of the last 3 readings */
#define CLIFF_DEBOUNCE_NEED 2
#define CLIFF_REVERSE_M 0.03f
#define CLIFF_UNLOCK_DEG 60.0f
#define TOF_STOP_M 0.06f
#define TOF_SLOW_M 0.12f
#define TOF_SLOW_MPS 0.05f
#define DROPOFF_SLOW_MPS 0.05f
#define TILT_PICKUP_DEG 25.0f
#define STALL_PWM 0.40f
#define STALL_ENC_FRAC 0.10f
#define STALL_MS 400
#define BRAIN_TIMEOUT_MS 500   /* 2.5 missed 5 Hz heartbeats: stop < 1.0 s after the last one (T16) */
#define MOTION_MISSED_TICKS 3
#define BATTERY_WARN_MV 6600
#define BATTERY_CUTOFF_MV 6400
#define THERMAL_THROTTLE_C 85.0f

#endif
