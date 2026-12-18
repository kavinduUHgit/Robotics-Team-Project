/* Loop smoke test on fake hardware: UART drive command -> moves; front cliff -> forward vetoed; drive stream stops -> 0. */
#include <string.h>

#include "../src/core/safety.h"
#include "../src/core/uart_codec.h"
#include "../src/loop.h"
#include "test_common.h"

extern uint32_t g_now;
extern uint8_t g_cliff_mm[4], g_rx[256];
extern size_t g_rx_n, g_rx_pos;
extern float g_pwm_l;

static void queue(uint8_t id, const uint8_t *body, size_t n) {
    g_rx_n += uart_encode(id, 0, body, n, g_rx + g_rx_n);
}

static void run(int ticks) {
    for (int i = 0; i < ticks; i++) { loop_tick(g_now); g_now += 5; if (g_rx_pos == g_rx_n) g_rx_n = g_rx_pos = 0; }
}

int main(void) {
    loop_init();
    const uint8_t fwd[5] = {0x64, 0x00, 0x00, 0x00, 0x00};   /* 100 mm/s, normal */
    for (int i = 0; i < 10; i++) { queue(0x01, NULL, 0); queue(0x10, fwd, 5); run(4); }
    CHECK(loop_out_lin() > 0.09f && g_pwm_l > 0.0f, "drives forward on DRIVE_VELOCITY (lin %.3f)", loop_out_lin());
    g_cliff_mm[0] = 80;   /* front-left sees the drop */
    for (int i = 0; i < 4; i++) { queue(0x01, NULL, 0); queue(0x10, fwd, 5); run(4); }
    CHECK(loop_out_lin() <= 0.0f && (loop_safety_flags() & SF_CLIFF_FRONT), "front cliff vetoes forward (lin %.3f)", loop_out_lin());
    g_cliff_mm[0] = 5;
    run(200);   /* the Pi stops streaming */
    CHECK(loop_out_lin() == 0.0f, "no drive stream: stopped");
    return DONE();
}
