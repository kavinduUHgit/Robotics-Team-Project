#include "loop.h"

#include <math.h>
#include <string.h>

#include "core/config_table.h"
#include "core/motor_pi.h"
#include "core/sensors.h"
#include "core/servo_guard.h"
#include "core/uart_codec.h"
#include "hw/hw.h"
#include "percy_config.h"

#define TICK_MS (1000 / CONTROL_HZ)
#define IR_NEAR_COUNTS 2000            /* VCNL4040 counts for "something right in front" (calibrate on the robot) */
#define DRIVE_TICK_MS 20               /* the Pi sends DRIVE_VELOCITY at 50 Hz while moving */

static struct {
    safety_state_t safety;
    safety_out_t out;
    motor_pi_t left, right;
    cliff_debounce_t cliffs;
    tof_floor_t floor;
    runtime_config_t cfg;
    uart_reader_t rx;
    neck_pose_t neck_cur, neck_goal;
    uint16_t neck_dps;
    float req_lin, req_ang;
    uint8_t mode;
    bool estop_latched, moving;
    uint32_t last_drive_ms, last_hb_ms, last_tel_ms, last_cliff_ms;
    int32_t enc_l, enc_r;
    float spd_l, spd_r, heading_deg, tilt_deg, obstacle_m;
    bool dropoff, ir_near, picked_up;
    uint8_t cliff_mm[4];
    uint8_t tx_seq;
} S;

static void send(uint8_t id, const uint8_t *body, size_t n) {
    uint8_t buf[UART_MAX_FRAME];
    size_t len = uart_encode(id, S.tx_seq++, body, n, buf);
    if (len) hw_uart_write(buf, len);
}

static void put16(uint8_t *p, int32_t v) { p[0] = (uint8_t)v; p[1] = (uint8_t)(v >> 8); }
static void put32(uint8_t *p, uint32_t v) { for (int i = 0; i < 4; i++) p[i] = (uint8_t)(v >> (8 * i)); }
static int16_t get16(const uint8_t *p) { return (int16_t)(p[0] | (p[1] << 8)); }

static void on_frame(const uart_frame_t *f, uint32_t now) {
    uint8_t ack = f->id;
    switch (f->id) {
        case MSG_HEARTBEAT: S.last_hb_ms = now; return;
        case MSG_DRIVE_VELOCITY:
            if (f->len < 5) return;
            S.req_lin = get16(f->body) / 1000.0f;
            S.req_ang = get16(f->body + 2) / 1000.0f;
            S.mode = f->body[4] <= MODE_DOCK_FINAL ? f->body[4] : MODE_CAREFUL;
            S.last_drive_ms = now;
            S.moving = S.req_lin != 0.0f || S.req_ang != 0.0f;
            return;   /* streamed at 50 Hz: not acked */
        case MSG_NECK_POSE:
            if (f->len < 6) return;
            if (servo_guard_clamp(get16(f->body), get16(f->body + 2), &S.neck_goal)) S.neck_dps = (uint16_t)(f->body[4] | (f->body[5] << 8));
            break;
        case MSG_ESTOP:
            if (f->len >= 1) S.estop_latched = f->body[0] != 0;
            break;
        case MSG_LED_SET:
            break;   /* TODO(P16 bring-up): LED frame buffer -> hw_leds */
        case MSG_CONFIG_SET: {
            float v;
            if (f->len < 5) return;
            memcpy(&v, f->body + 1, 4);
            if (!config_set(&S.cfg, f->body[0], v)) return;   /* unknown/safety key: no ACK */
            break;
        }
        default: return;
    }
    send(MSG_ACK, &ack, 1);
}

static void read_uart(uint32_t now) {
    uint8_t buf[64];
    uart_frame_t f;
    size_t n;
    while ((n = hw_uart_read(buf, sizeof buf)) > 0)
        for (size_t i = 0; i < n; i++)
            if (uart_reader_feed(&S.rx, buf[i], &f)) on_frame(&f, now);
}

static void read_sensors(uint32_t now, float dt) {
    int32_t l, r;
    hw_encoders(&l, &r);
    float m_per_count = 2.0f * 3.14159265f * TRACK_RADIUS_M / COUNTS_PER_REV;
    float dl = (l - S.enc_l) * m_per_count, dr = (r - S.enc_r) * m_per_count;
    S.enc_l = l; S.enc_r = r;
    S.spd_l = dl / dt; S.spd_r = dr / dt;
    float accel[3], gyro[3];
    if (hw_imu_read(accel, gyro)) {
        S.heading_deg += gyro[2] * dt;   /* z rate, + = right; the Pi fuses properly, this is only for the cliff lock */
        S.tilt_deg = atan2f(sqrtf(accel[0] * accel[0] + accel[1] * accel[1]), accel[2]) * 57.29578f;
        float g = sqrtf(accel[0] * accel[0] + accel[1] * accel[1] + accel[2] * accel[2]);
        S.picked_up = g < 0.6f || g > 1.6f;   /* free fall or lift; refined by the Pi */
    }
    if (now - S.last_cliff_ms >= 1000 / CLIFF_HZ && hw_cliff_read(S.cliff_mm)) {
        S.last_cliff_ms = now;
        cliff_update(&S.cliffs, S.cliff_mm);
    }
    uint16_t mm[64];
    uint8_t valid[64];
    if (hw_tof_read(mm, valid)) {
        if (!S.floor.calibrated) tof_calibrate(&S.floor, mm, valid);
        S.obstacle_m = tof_obstacle_m(mm, valid);
        S.dropoff = tof_dropoff(&S.floor, mm, valid);
    }
    uint16_t ir[2];
    if (hw_ir_read(ir)) S.ir_near = ir[0] > IR_NEAR_COUNTS || ir[1] > IR_NEAR_COUNTS;
}

static void send_telemetry(void) {
    uint8_t b[23];
    put32(b, (uint32_t)S.enc_l);
    put32(b + 4, (uint32_t)S.enc_r);
    put16(b + 8, (int32_t)lrintf(S.spd_l * 1000.0f));
    put16(b + 10, (int32_t)lrintf(S.spd_r * 1000.0f));
    b[12] = (uint8_t)(int8_t)lrintf(S.left.pwm * 100.0f);
    b[13] = (uint8_t)(int8_t)lrintf(S.right.pwm * 100.0f);
    put16(b + 14, hw_battery_mv());
    put16(b + 16, hw_battery_ma());
    put32(b + 18, S.out.flags);
    b[22] = S.cliffs.mask;   /* bit0 FL, bit1 FR, bit2 RL, bit3 RR (as percy/hal/uart_codec.py) */
    send(MSG_TELEMETRY, b, sizeof b);
}

void loop_init(void) {
    memset(&S, 0, sizeof S);
    safety_init(&S.safety);
    motor_pi_init(&S.left);
    motor_pi_init(&S.right);
    cliff_init(&S.cliffs);
    config_defaults(&S.cfg);
    uart_reader_init(&S.rx);
    S.obstacle_m = 1e9f;
    S.neck_dps = NECK_MAX_DPS;
}

void loop_tick(uint32_t now) {
    const float dt = TICK_MS / 1000.0f;
    read_uart(now);
    read_sensors(now, dt);
    if (hw_estop_pressed()) S.estop_latched = true;   /* the physical button latches; only the Pi's ESTOP 0 releases */

    safety_in_t in = {0};
    bool drive_fresh = now - S.last_drive_ms <= DRIVE_TICK_MS * MOTION_MISSED_TICKS;
    in.lin_mps = drive_fresh ? S.req_lin : 0.0f;
    in.ang_rps = drive_fresh ? S.req_ang : 0.0f;
    in.mode = S.mode;
    in.estop = S.estop_latched;
    in.motion_ticks_missed = S.moving && !drive_fresh ? MOTION_MISSED_TICKS : 0;
    in.brain_owns_motion = S.moving;                     /* the Pi only sends HEARTBEAT while the brain is alive */
    in.brain_hb_age_ms = now - S.last_hb_ms;
    in.cliffs = S.cliffs.mask;
    in.tof_dropoff = S.dropoff;
    in.obstacle_m = S.obstacle_m;
    in.ir_near = S.ir_near;
    in.picked_up = S.picked_up;
    in.tilt_deg = S.tilt_deg;
    in.stalled = motor_pi_stalled(&S.left) || motor_pi_stalled(&S.right);
    in.battery_mv = hw_battery_mv();
    in.heading_deg = S.heading_deg;
    in.travelled_m = 0.5f * (S.spd_l + S.spd_r) * dt;
    S.out = safety_step(&S.safety, &in);

    float tl, tr;
    motor_mix(S.out.lin_mps, S.out.ang_rps, &tl, &tr);
    bool wd = (S.out.flags & SF_WATCHDOG) != 0;   /* brain lost: fast stop with capped active braking */
    float pl = wd ? motor_pi_stop_step(&S.left, S.spd_l, dt) : motor_pi_step(&S.left, tl, S.spd_l, dt);
    float pr = wd ? motor_pi_stop_step(&S.right, S.spd_r, dt) : motor_pi_step(&S.right, tr, S.spd_r, dt);
    hw_motor_pwm(pl, pr);
    servo_guard_rate(&S.neck_cur, &S.neck_goal, S.neck_dps, dt);
    hw_servos_cdeg(S.neck_cur.pan_cdeg, S.neck_cur.tilt_cdeg, S.out.servos_relax);

    for (uint32_t f = S.out.new_flags, bit = 0; f; f >>= 1, bit++)
        if (f & 1) {
            uint8_t ev[5] = {(uint8_t)bit};
            put32(ev + 1, now);
            send(MSG_SAFETY_EVENT, ev, sizeof ev);
        }
    if (now - S.last_tel_ms >= (uint32_t)(1000.0f / S.cfg.telemetry_hz)) {
        S.last_tel_ms = now;
        send_telemetry();
    }
}

uint32_t loop_safety_flags(void) { return S.out.flags; }
float loop_out_lin(void) { return S.out.lin_mps; }
