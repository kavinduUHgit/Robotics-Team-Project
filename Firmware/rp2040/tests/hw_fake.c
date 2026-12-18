/* Host fake of hw.h for the loop smoke test: a flat desk, then the front-left cliff sensor sees a drop. */
#include <string.h>

#include "../src/hw/hw.h"

uint32_t g_now;
uint8_t g_cliff_mm[4] = {5, 5, 5, 5};
uint8_t g_rx[256];
size_t g_rx_n, g_rx_pos;
float g_pwm_l, g_pwm_r;

void hw_init(void) {}
uint32_t hw_millis(void) { return g_now; }
void hw_sleep_until_ms(uint32_t t) { g_now = t; }
void hw_motor_pwm(float l, float r) { g_pwm_l = l; g_pwm_r = r; }
void hw_encoders(int32_t *l, int32_t *r) { *l = *r = 0; }
void hw_servos_cdeg(int32_t pan, int32_t tilt, bool relax) { (void)pan; (void)tilt; (void)relax; }
bool hw_cliff_read(uint8_t mm[4]) { memcpy(mm, g_cliff_mm, 4); return true; }
bool hw_tof_read(uint16_t mm[64], uint8_t valid[64]) { (void)mm; (void)valid; return false; }
bool hw_ir_read(uint16_t c[2]) { c[0] = c[1] = 10; return true; }
bool hw_imu_read(float a[3], float g[3]) { a[0] = a[1] = 0; a[2] = 1; g[0] = g[1] = g[2] = 0; return true; }
uint16_t hw_battery_mv(void) { return 7600; }
int16_t hw_battery_ma(void) { return 600; }
bool hw_estop_pressed(void) { return false; }
void hw_leds(const uint8_t rgb[8][3], float b) { (void)rgb; (void)b; }
size_t hw_uart_read(uint8_t *buf, size_t max) {
    size_t n = g_rx_n - g_rx_pos < max ? g_rx_n - g_rx_pos : max;
    memcpy(buf, g_rx + g_rx_pos, n);
    g_rx_pos += n;
    return n;
}
void hw_uart_write(const uint8_t *buf, size_t n) { (void)buf; (void)n; }
