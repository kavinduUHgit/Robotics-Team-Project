/* PerceptBot D3 RP2040 firmware entry: init, then the 200 Hz control loop forever. Pico SDK only. */
#include "hw/hw.h"
#include "loop.h"
#include "percy_config.h"

int main(void) {
    hw_init();
    loop_init();
    uint32_t next = hw_millis();
    for (;;) {
        loop_tick(next);
        next += 1000 / CONTROL_HZ;
        hw_sleep_until_ms(next);
    }
}
