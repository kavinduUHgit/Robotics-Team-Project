/* hw.h on the RP2040 (Pico SDK). Peripherals and pins are set up here; device drivers marked TODO(bring-up) are
 * filled in on the bench, one at a time, following docs/hardware/pinmap.md and the README bring-up order. */
#include <string.h>

#include "hardware/adc.h"
#include "hardware/clocks.h"
#include "hardware/gpio.h"
#include "hardware/i2c.h"
#include "hardware/pio.h"
#include "hardware/pwm.h"
#include "hardware/spi.h"
#include "hardware/uart.h"
#include "hw.h"
#include "percy_config.h"
#include "pico/stdlib.h"
#include "ws2812.pio.h"

#define MOTOR_PWM_WRAP 6249u      /* 125 MHz / 6250 = 20 kHz, above hearing */
#define SERVO_PWM_WRAP 19999u     /* 1 µs ticks (clkdiv 125) -> 20 ms = 50 Hz */
#define SERVO_US_CENTRE 1500
#define SERVO_US_PER_DEG 10.0f    /* ES9051: ~1000..2000 µs over ±50°: calibrate per servo at bring-up */
#define ADC_VREF_MV 3300
#define I2C0_HZ 1000000           /* VL53L5CX supports 1 MHz Fm+ */
#define I2C1_HZ 400000
#define IMU_SPI_HZ 10000000

static PIO s_pio = pio0;
static uint s_ws_sm;
static volatile int32_t s_enc[2];

static void motor_pin(uint pin) {
    gpio_set_function(pin, GPIO_FUNC_PWM);
    uint slice = pwm_gpio_to_slice_num(pin);
    pwm_set_wrap(slice, MOTOR_PWM_WRAP);
    pwm_set_enabled(slice, true);
}

static void servo_pin(uint pin) {
    gpio_set_function(pin, GPIO_FUNC_PWM);
    uint slice = pwm_gpio_to_slice_num(pin);
    pwm_set_clkdiv(slice, (float)clock_get_hz(clk_sys) / 1000000.0f);
    pwm_set_wrap(slice, SERVO_PWM_WRAP);
    pwm_set_enabled(slice, true);
}

/* Quadrature by GPIO IRQ for bring-up; TODO(bring-up): switch to the PIO quadrature program (pico-examples) for 4x. */
static void enc_irq(uint gpio, uint32_t events) {
    (void)events;
    int side = gpio < PIN_ENC_R_A ? 0 : 1;
    uint a = side ? PIN_ENC_R_A : PIN_ENC_L_A;
    bool va = gpio_get(a), vb = gpio_get(a + 1);
    s_enc[side] += (gpio == a) == (va != vb) ? -1 : 1;
}

void hw_init(void) {
    stdio_init_all();
    uart_init(uart0, UART_BAUD);
    gpio_set_function(PIN_UART_TX, GPIO_FUNC_UART);
    gpio_set_function(PIN_UART_RX, GPIO_FUNC_UART);
    uart_set_format(uart0, 8, 1, UART_PARITY_NONE);
    uart_set_fifo_enabled(uart0, true);

    motor_pin(PIN_MOTOR_AIN1); motor_pin(PIN_MOTOR_AIN2); motor_pin(PIN_MOTOR_BIN1); motor_pin(PIN_MOTOR_BIN2);
    servo_pin(PIN_SERVO_PAN); servo_pin(PIN_SERVO_TILT);

    for (uint p = 0; p < 2; p++) { gpio_init(PIN_ENC_L_A + p); gpio_pull_up(PIN_ENC_L_A + p); gpio_init(PIN_ENC_R_A + p); gpio_pull_up(PIN_ENC_R_A + p); }
    gpio_set_irq_enabled_with_callback(PIN_ENC_L_A, GPIO_IRQ_EDGE_RISE | GPIO_IRQ_EDGE_FALL, true, enc_irq);
    gpio_set_irq_enabled(PIN_ENC_L_A + 1, GPIO_IRQ_EDGE_RISE | GPIO_IRQ_EDGE_FALL, true);
    gpio_set_irq_enabled(PIN_ENC_R_A, GPIO_IRQ_EDGE_RISE | GPIO_IRQ_EDGE_FALL, true);
    gpio_set_irq_enabled(PIN_ENC_R_A + 1, GPIO_IRQ_EDGE_RISE | GPIO_IRQ_EDGE_FALL, true);

    i2c_init(i2c0, I2C0_HZ);
    gpio_set_function(PIN_I2C0_SDA, GPIO_FUNC_I2C); gpio_set_function(PIN_I2C0_SCL, GPIO_FUNC_I2C);
    gpio_pull_up(PIN_I2C0_SDA); gpio_pull_up(PIN_I2C0_SCL);
    i2c_init(i2c1, I2C1_HZ);
    gpio_set_function(PIN_I2C1_SDA, GPIO_FUNC_I2C); gpio_set_function(PIN_I2C1_SCL, GPIO_FUNC_I2C);
    gpio_pull_up(PIN_I2C1_SDA); gpio_pull_up(PIN_I2C1_SCL);
    const uint xshut[3] = {PIN_XSHUT_CLIFF_FL, PIN_XSHUT_CLIFF_FR, PIN_XSHUT_CLIFF_RL};
    for (int i = 0; i < 3; i++) { gpio_init(xshut[i]); gpio_set_dir(xshut[i], GPIO_OUT); gpio_put(xshut[i], 0); }
    /* TODO(bring-up): VL6180X readdress: RR (no XSHUT) 0x29 -> 0x2D; release RL -> 0x2C, FR -> 0x2B, FL -> 0x2A;
     * then the ST "SR03 settings" register list on each, then continuous range mode at 50 Hz. */
    /* TODO(bring-up): VL53L5CX firmware upload (ULD driver, ~84 kB), 8x8 at 15 Hz, then poll data-ready. */
    /* TODO(bring-up): VCNL4040 #1 on i2c0 and #2 on i2c1 (both 0x60): PS on, 12-bit; MPR121 0x5A on i2c1. */

    spi_init(spi0, IMU_SPI_HZ);
    gpio_set_function(PIN_IMU_MISO, GPIO_FUNC_SPI); gpio_set_function(PIN_IMU_SCK, GPIO_FUNC_SPI); gpio_set_function(PIN_IMU_MOSI, GPIO_FUNC_SPI);
    gpio_init(PIN_IMU_CS); gpio_set_dir(PIN_IMU_CS, GPIO_OUT); gpio_put(PIN_IMU_CS, 1);
    /* TODO(bring-up): ICM-42688-P: PWR_MGMT0 = 0x0F (gyro+accel LN), ODR 200 Hz, ±2 g, ±500 dps. */

    adc_init();
    adc_gpio_init(PIN_BATTERY_ADC);
    gpio_init(PIN_ESTOP); gpio_set_dir(PIN_ESTOP, GPIO_IN); gpio_pull_up(PIN_ESTOP);

    uint offset = pio_add_program(s_pio, &ws2812_program);
    s_ws_sm = pio_claim_unused_sm(s_pio, true);
    ws2812_program_init(s_pio, s_ws_sm, offset, PIN_WS2812, 800000, false);
    hw_motor_pwm(0, 0);
    hw_servos_cdeg(0, 0, true);   /* relaxed until the first NECK_POSE */
}

uint32_t hw_millis(void) { return to_ms_since_boot(get_absolute_time()); }
void hw_sleep_until_ms(uint32_t t) { sleep_until(from_us_since_boot((uint64_t)t * 1000u)); }

static void bridge(uint in1, uint in2, float u) {
    /* DRV8833 slow decay: PWM one input, the other high. */
    uint16_t level = (uint16_t)((u < 0 ? -u : u) * MOTOR_PWM_WRAP);
    if (u >= 0) { pwm_set_gpio_level(in1, MOTOR_PWM_WRAP); pwm_set_gpio_level(in2, MOTOR_PWM_WRAP - level); }
    else { pwm_set_gpio_level(in1, MOTOR_PWM_WRAP - level); pwm_set_gpio_level(in2, MOTOR_PWM_WRAP); }
}

void hw_motor_pwm(float l, float r) { bridge(PIN_MOTOR_AIN1, PIN_MOTOR_AIN2, l); bridge(PIN_MOTOR_BIN1, PIN_MOTOR_BIN2, r); }
void hw_encoders(int32_t *l, int32_t *r) { *l = s_enc[0]; *r = s_enc[1]; }

void hw_servos_cdeg(int32_t pan, int32_t tilt, bool relax) {
    if (relax) { pwm_set_gpio_level(PIN_SERVO_PAN, 0); pwm_set_gpio_level(PIN_SERVO_TILT, 0); return; }
    pwm_set_gpio_level(PIN_SERVO_PAN, (uint16_t)(SERVO_US_CENTRE + pan / 100.0f * SERVO_US_PER_DEG));
    pwm_set_gpio_level(PIN_SERVO_TILT, (uint16_t)(SERVO_US_CENTRE + tilt / 100.0f * SERVO_US_PER_DEG));
}

bool hw_cliff_read(uint8_t mm[4]) { memset(mm, 0xFF, 4); return false; }        /* TODO(bring-up): VL6180X RESULT__RANGE_VAL 0x062 */
bool hw_tof_read(uint16_t mm[64], uint8_t valid[64]) { (void)mm; (void)valid; return false; }   /* TODO(bring-up): ULD get_ranging_data */
bool hw_ir_read(uint16_t c[2]) { c[0] = c[1] = 0; return false; }              /* TODO(bring-up): VCNL4040 PS_Data 0x08 */
bool hw_imu_read(float a[3], float g[3]) { (void)a; (void)g; return false; }   /* TODO(bring-up): ICM-42688 ACCEL_DATA_X1 0x1F.. */

uint16_t hw_battery_mv(void) {
    adc_select_input(PIN_BATTERY_ADC - 26);
    return (uint16_t)(adc_read() * ADC_VREF_MV / 4095.0f * BATTERY_DIVIDER);
}
int16_t hw_battery_ma(void) { return 0; }   /* no current sensor on the MCU; the Pi's INA219 reports it */
bool hw_estop_pressed(void) { return !gpio_get(PIN_ESTOP); }

void hw_leds(const uint8_t rgb[8][3], float b) {
    for (int i = 0; i < 8; i++) {
        uint32_t g = (uint32_t)(rgb[i][1] * b), r = (uint32_t)(rgb[i][0] * b), bl = (uint32_t)(rgb[i][2] * b);
        pio_sm_put_blocking(s_pio, s_ws_sm, ((g << 16) | (r << 8) | bl) << 8u);
    }
}

size_t hw_uart_read(uint8_t *buf, size_t max) {
    size_t n = 0;
    while (n < max && uart_is_readable(uart0)) buf[n++] = (uint8_t)uart_getc(uart0);
    return n;
}
void hw_uart_write(const uint8_t *buf, size_t n) { uart_write_blocking(uart0, buf, n); }
