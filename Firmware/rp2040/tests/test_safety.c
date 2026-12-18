/* Table-driven SafetyVeto v2 cases (mirrors Assets/DeskBuddy/Tests/EditMode/SafetyVetoV2Tests.cs). */
#include <math.h>
#include <string.h>

#include "../src/core/config_table.h"
#include "../src/core/motor_pi.h"
#include "../src/core/safety.h"
#include "../src/core/sensors.h"
#include "../src/core/servo_guard.h"
#include "percy_config.h"
#include "test_common.h"

static safety_in_t base(void) {
    safety_in_t in;
    memset(&in, 0, sizeof in);
    in.lin_mps = 0.10f;
    in.obstacle_m = 1e9f;
    in.battery_mv = 7600;
    in.soc_temp_c = 50.0f;
    return in;
}

typedef struct {
    const char *name;
    void (*setup)(safety_in_t *);
    float max_lin, min_lin;
    uint32_t must_flags;
    int relax;
} vcase_t;

static void c_clear(safety_in_t *in) { (void)in; }
static void c_estop(safety_in_t *in) { in->estop = true; }
static void c_wd_brain(safety_in_t *in) { in->brain_owns_motion = true; in->brain_hb_age_ms = 1200; }
static void c_wd_ok(safety_in_t *in) { in->brain_owns_motion = true; in->brain_hb_age_ms = 400; }
static void c_wd_ticks(safety_in_t *in) { in->motion_ticks_missed = 3; }
static void c_hb_no_owner(safety_in_t *in) { in->brain_owns_motion = false; in->brain_hb_age_ms = 60000; }
static void c_cliff_fl(safety_in_t *in) { in->cliffs = CLIFF_FL; }
static void c_cliff_back_rev(safety_in_t *in) { in->cliffs = CLIFF_RL; in->lin_mps = -0.10f; }
static void c_cliff_back_fwd(safety_in_t *in) { in->cliffs = CLIFF_RR; in->lin_mps = 0.05f; }
static void c_rev_clear(safety_in_t *in) { in->lin_mps = -0.10f; }
static void c_boxed(safety_in_t *in) { in->cliffs = CLIFF_FL | CLIFF_RR; }
static void c_dropoff(safety_in_t *in) { in->tof_dropoff = true; }
static void c_obst_close(safety_in_t *in) { in->obstacle_m = 0.04f; }
static void c_obst_slow(safety_in_t *in) { in->obstacle_m = 0.10f; }
static void c_obst_reverse(safety_in_t *in) { in->obstacle_m = 0.03f; in->lin_mps = -0.08f; }
static void c_ir(safety_in_t *in) { in->ir_near = true; }
static void c_pickup(safety_in_t *in) { in->picked_up = true; }
static void c_tilt(safety_in_t *in) { in->tilt_deg = 30.0f; }
static void c_stall(safety_in_t *in) { in->stalled = true; }
static void c_batt_warn(safety_in_t *in) { in->battery_mv = 6500; }
static void c_batt_cut(safety_in_t *in) { in->battery_mv = 6300; }
static void c_hot(safety_in_t *in) { in->soc_temp_c = 90.0f; }
static void c_fast(safety_in_t *in) { in->lin_mps = 0.30f; }
static void c_careful(safety_in_t *in) { in->lin_mps = 0.15f; in->mode = MODE_CAREFUL; }
static void c_dock(safety_in_t *in) { in->lin_mps = 0.15f; in->mode = MODE_DOCK_FINAL; }
static void c_nan(safety_in_t *in) { in->lin_mps = NAN; in->ang_rps = INFINITY; }

static const vcase_t CASES[] = {
    {"clear passes", c_clear, 0.10f, 0.10f, 0, 0},
    {"estop stops", c_estop, 0.0f, 0.0f, SF_ESTOP, 0},
    {"brain heartbeat late stops", c_wd_brain, 0.0f, 0.0f, SF_WATCHDOG, 0},
    {"brain heartbeat fresh passes", c_wd_ok, 0.10f, 0.10f, 0, 0},
    {"motion ticks missed stops", c_wd_ticks, 0.0f, 0.0f, SF_WATCHDOG, 0},
    {"no brain owner ignores heartbeat", c_hb_no_owner, 0.10f, 0.10f, 0, 0},
    {"front cliff forces reverse", c_cliff_fl, 0.0f, -1.0f, SF_CLIFF_FRONT | SF_FORCED_MOVE, 0},
    {"rear cliff blocks reverse", c_cliff_back_rev, 1.0f, 0.0f, SF_CLIFF_BACK, 0},
    {"rear cliff allows forward", c_cliff_back_fwd, 1.0f, 0.001f, SF_CLIFF_BACK, 0},
    {"reverse on clear desk passes", c_rev_clear, -0.10f, -0.10f, 0, 0},
    {"boxed in stops", c_boxed, 0.0f, 0.0f, SF_CLIFF_FRONT | SF_CLIFF_BACK, 0},
    {"tof drop-off slows", c_dropoff, DROPOFF_SLOW_MPS, 0.0f, SF_DROPOFF, 0},
    {"obstacle close blocks forward", c_obst_close, 0.0f, 0.0f, SF_OBSTACLE, 0},
    {"obstacle near slows", c_obst_slow, TOF_SLOW_MPS, 0.001f, SF_OBSTACLE_SLOW, 0},
    {"obstacle allows reverse", c_obst_reverse, -0.08f, -0.08f, 0, 0},
    {"ir near blocks forward", c_ir, 0.0f, 0.0f, SF_OBSTACLE, 0},
    {"picked up relaxes", c_pickup, 0.0f, 0.0f, SF_PICKED_UP, 1},
    {"tilted relaxes", c_tilt, 0.0f, 0.0f, SF_PICKED_UP, 1},
    {"stall stops", c_stall, 0.0f, 0.0f, SF_STALLED, 0},
    {"battery warn still drives", c_batt_warn, 0.10f, 0.10f, SF_BATTERY_WARN, 0},
    {"battery cutoff stops", c_batt_cut, 0.0f, 0.0f, SF_BATTERY_CUTOFF, 0},
    {"thermal flags only", c_hot, 0.10f, 0.10f, SF_THERMAL, 0},
    {"normal cap", c_fast, NORMAL_CAP_MPS, NORMAL_CAP_MPS, SF_SPEED_CAP, 0},
    {"careful cap", c_careful, CAREFUL_CAP_MPS, CAREFUL_CAP_MPS, SF_SPEED_CAP, 0},
    {"dock-final cap", c_dock, DOCK_FINAL_MPS, DOCK_FINAL_MPS, SF_SPEED_CAP, 0},
    {"non-finite request is zero", c_nan, 0.0f, 0.0f, 0, 0},
};

static void lock_and_unlock(void) {
    safety_state_t s;
    safety_init(&s);
    safety_in_t in = base();
    in.cliffs = CLIFF_FR;
    safety_step(&s, &in);
    in.cliffs = 0;
    in.travelled_m = -0.04f;              /* forced reverse done */
    safety_out_t o = safety_step(&s, &in);
    CHECK(o.lin_mps <= 0.0f, "forward stays locked after the cliff clears");
    in.travelled_m = 0.0f;
    in.heading_deg = 75.0f;               /* turned away > 60° */
    o = safety_step(&s, &in);
    CHECK(o.lin_mps > 0.0f, "lock released after turning away");
}

static void guards(void) {
    neck_pose_t p = {0, 0};
    CHECK(servo_guard_clamp(12000, -5000, &p) && p.pan_cdeg == PAN_SOFT_MAX_CDEG && p.tilt_cdeg == TILT_SOFT_MIN_CDEG, "neck clamp");
    CHECK(!servo_guard_clamp(32767 * 2, 0, &p), "corrupt neck pose rejected");
    neck_pose_t cur = {0, 0}, goal = {8800, 2900};
    servo_guard_rate(&cur, &goal, 2000, 0.005f);
    CHECK(cur.pan_cdeg == 180, "neck rate capped at 360 deg/s (got %d)", (int)cur.pan_cdeg);
    runtime_config_t c;
    config_defaults(&c);
    CHECK(!config_set(&c, 99, 1.0f), "unknown key (no safety keys) rejected");
    CHECK(!config_set(&c, CFG_ACCEL, 5.0f), "accel may only get gentler");
    CHECK(config_set(&c, CFG_MOTOR_KP, 3.0f) && c.motor_kp == 3.0f, "kp settable");
    CHECK(!config_set(&c, CFG_MOTOR_KI, NAN), "NaN rejected");
    motor_pi_t m;
    motor_pi_init(&m);
    float pwm = motor_pi_step(&m, 0.15f, 0.0f, 0.005f);
    CHECK(m.target_mps <= ACCEL_MPS2 * 0.005f + 1e-6f && pwm > 0.0f, "accel limited, pushing forward");
    for (int i = 0; i < 200; i++) motor_pi_step(&m, 0.15f, 0.0f, 0.005f);
    CHECK(motor_pi_stalled(&m), "stall after > 0.4 s of push with no motion");
    motor_pi_t w;
    motor_pi_init(&w);
    for (int i = 0; i < 100; i++) motor_pi_step(&w, TOP_SPEED_MPS, TOP_SPEED_MPS * 0.8f, 0.005f);   /* cruising, wound up */
    int ticks = 0;
    while (w.target_mps > 0.0f && ticks < 1000) { motor_pi_stop_step(&w, TOP_SPEED_MPS * 0.5f, 0.005f); ticks++; }
    CHECK(ticks * 0.005f <= STOP_DECEL_S + 0.01f, "watchdog stop ramps to 0 within STOP_DECEL_S");
    float brake = motor_pi_stop_step(&w, 0.1f, 0.005f);
    CHECK(brake < 0.0f && brake >= -STOP_PLUG_PWM - 1e-6f, "watchdog stop brakes against motion, capped");
    CHECK(w.integ == 0.0f, "watchdog stop drops the wound-up integral");
    CHECK(motor_pi_stop_step(&w, 0.0f, 0.005f) == 0.0f, "watchdog stop idles once still");
    float l, r;
    motor_mix(0.0f, 1.0f, &l, &r);
    CHECK(l > 0.0f && r < 0.0f, "positive angular turns right");
}

static void sensors(void) {
    cliff_debounce_t c;
    cliff_init(&c);
    uint8_t desk[4] = {5, 5, 5, 5}, drop_fl[4] = {60, 5, 5, 5};
    CHECK(cliff_update(&c, drop_fl) == 0, "one drop reading is not a cliff (2 of 3)");
    CHECK(cliff_update(&c, drop_fl) == CLIFF_FL, "two drop readings are");
    cliff_update(&c, desk);
    CHECK(cliff_update(&c, desk) == 0, "clears after two desk readings");
    uint16_t mm[64];
    uint8_t valid[64];
    for (int i = 0; i < 64; i++) { mm[i] = 300; valid[i] = 1; }
    for (int col = 0; col < 8; col++) mm[56 + col] = 90;   /* bottom row sees the desk at 9 cm */
    tof_floor_t f;
    tof_calibrate(&f, mm, valid);
    CHECK(f.calibrated && !tof_dropoff(&f, mm, valid), "calibrated floor: no drop-off");
    valid[58] = valid[59] = 0;                              /* centre bottom zones: no target (edge) */
    CHECK(tof_dropoff(&f, mm, valid), "drop-off when the centre bottom row loses the desk");
    mm[27] = 50;
    CHECK(tof_obstacle_m(mm, valid) < 0.051f, "obstacle in the centre zones");
}

int main(void) {
    sensors();
    for (size_t i = 0; i < sizeof CASES / sizeof CASES[0]; i++) {
        safety_state_t s;
        safety_init(&s);
        safety_in_t in = base();
        CASES[i].setup(&in);
        safety_out_t o = safety_step(&s, &in);
        const vcase_t *c = &CASES[i];
        CHECK(o.lin_mps <= c->max_lin + 1e-6f && o.lin_mps >= c->min_lin - 1e-6f, "%s: lin %.3f not in [%.3f, %.3f]", c->name, o.lin_mps,
              c->min_lin, c->max_lin);
        CHECK((o.flags & c->must_flags) == c->must_flags, "%s: flags 0x%x lack 0x%x", c->name, (unsigned)o.flags, (unsigned)c->must_flags);
        CHECK(o.servos_relax == (bool)c->relax, "%s: relax", c->name);
        CHECK(isfinite(o.lin_mps) && isfinite(o.ang_rps), "%s: finite output", c->name);
    }
    lock_and_unlock();
    guards();
    return DONE();
}
