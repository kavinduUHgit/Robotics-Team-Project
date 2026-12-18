/* Hardware abstraction: implemented by hw_pico.c (Pico SDK) and tests/hw_fake.c (host smoke test). */
#ifndef PERCY_HW_H
#define PERCY_HW_H
#include <stdbool.h>
#include <stddef.h>
#include <stdint.h>

void hw_init(void);
uint32_t hw_millis(void);
void hw_sleep_until_ms(uint32_t t);
void hw_motor_pwm(float left, float right);                 /* -1..1 per track, DRV8833 */
void hw_encoders(int32_t *left, int32_t *right);            /* cumulative counts (PIO quadrature) */
void hw_servos_cdeg(int32_t pan, int32_t tilt, bool relax); /* 50 Hz PWM; relax = no pulses */
bool hw_cliff_read(uint8_t mm[4]);                          /* VL6180X x4 (FL, FR, RL, RR); 0xFF = no target */
bool hw_tof_read(uint16_t mm[64], uint8_t valid[64]);       /* VL53L5CX 8x8, true when a new frame arrived */
bool hw_ir_read(uint16_t counts[2]);                        /* VCNL4040 left, right */
bool hw_imu_read(float accel_g[3], float gyro_dps[3]);      /* ICM-42688-P */
uint16_t hw_battery_mv(void);
int16_t hw_battery_ma(void);
bool hw_estop_pressed(void);
void hw_leds(const uint8_t rgb[8][3], float brightness);    /* WS2812 via PIO */
size_t hw_uart_read(uint8_t *buf, size_t max);              /* non-blocking */
void hw_uart_write(const uint8_t *buf, size_t n);

#endif
