#include "safety.h"

#include <math.h>

#include "percy_config.h"

static float minf(float a, float b) { return a < b ? a : b; }
static float maxf(float a, float b) { return a > b ? a : b; }
static float clampf(float v, float lo, float hi) { return v < lo ? lo : v > hi ? hi : v; }

static float wrap180(float d) {
    while (d > 180.0f) d -= 360.0f;
    while (d < -180.0f) d += 360.0f;
    return d;
}

void safety_init(safety_state_t *s) {
    s->prev_flags = 0;
    s->forced_remaining_m = 0.0f;
    s->lock_dir = 0;
    s->lock_heading_deg = 0.0f;
}

safety_out_t safety_step(safety_state_t *s, const safety_in_t *in) {
    safety_out_t o = {0};
    float lin = in->lin_mps, ang = in->ang_rps;
    if (!isfinite(lin)) lin = 0.0f;   /* a non-finite request is no request */
    if (!isfinite(ang)) ang = 0.0f;

    /* 1. E-STOP latched: everything stops, servos hold. */
    if (in->estop) {
        o.flags |= SF_ESTOP;
        lin = ang = 0.0f;
    }
    /* 2. Watchdog: motion stack silent, or the brain owns motion and its heartbeat is late. */
    if (in->motion_ticks_missed >= MOTION_MISSED_TICKS || (in->brain_owns_motion && in->brain_hb_age_ms > BRAIN_TIMEOUT_MS)) {
        o.flags |= SF_WATCHDOG;
        lin = ang = 0.0f;   /* the motor layer ramps to 0 within STOP_DECEL_S (motor_pi_stop_step) */
    }
    /* 3. Cliffs: stop towards the hazard; forced 30 mm away only if the other side is clear; lock until turned > 60°. */
    bool front = in->cliffs & (CLIFF_FL | CLIFF_FR), back = in->cliffs & (CLIFF_RL | CLIFF_RR);
    if (front) o.flags |= SF_CLIFF_FRONT;
    if (back) o.flags |= SF_CLIFF_BACK;
    if (front && !(s->prev_flags & SF_CLIFF_FRONT)) {
        s->lock_dir = +1;
        s->lock_heading_deg = in->heading_deg;
        s->forced_remaining_m = back ? 0.0f : -CLIFF_REVERSE_M;
    }
    if (back && !(s->prev_flags & SF_CLIFF_BACK)) {
        s->lock_dir = front ? s->lock_dir : -1;
        s->lock_heading_deg = in->heading_deg;
        s->forced_remaining_m = front ? 0.0f : CLIFF_REVERSE_M;
    }
    if (front && back) s->forced_remaining_m = 0.0f;   /* boxed in: just stop */
    if (s->lock_dir != 0 && fabsf(wrap180(in->heading_deg - s->lock_heading_deg)) > CLIFF_UNLOCK_DEG && !front && !back) s->lock_dir = 0;
    if (s->lock_dir > 0 || front) lin = minf(lin, 0.0f);
    if (s->lock_dir < 0 || back) lin = maxf(lin, 0.0f);
    if (s->forced_remaining_m != 0.0f && !(o.flags & (SF_ESTOP | SF_WATCHDOG))) {
        float dir = s->forced_remaining_m > 0.0f ? 1.0f : -1.0f;
        s->forced_remaining_m -= in->travelled_m;
        if (s->forced_remaining_m * dir <= 0.0f) s->forced_remaining_m = 0.0f;
        else {
            o.flags |= SF_FORCED_MOVE;
            lin = dir * CAREFUL_CAP_MPS * 0.5f;
            ang = 0.0f;
        }
    }
    /* 4. ToF drop-off ahead: slow (the cliff sensors make the final call). */
    if (in->tof_dropoff) {
        o.flags |= SF_DROPOFF;
        lin = minf(lin, DROPOFF_SLOW_MPS);
    }
    /* 5. Obstacle in the path (ToF centre zones or IR): block forward close in, slow further out. */
    if (lin > 0.0f && (in->obstacle_m < TOF_STOP_M || in->ir_near)) {
        o.flags |= SF_OBSTACLE;
        lin = 0.0f;
    } else if (lin > 0.0f && in->obstacle_m < TOF_SLOW_M) {
        o.flags |= SF_OBSTACLE_SLOW;
        lin = minf(lin, TOF_SLOW_MPS);
    }
    /* 6. Picked up / tilted: motors off, servos relaxed. */
    if (in->picked_up || fabsf(in->tilt_deg) > TILT_PICKUP_DEG) {
        o.flags |= SF_PICKED_UP;
        o.servos_relax = true;
        lin = ang = 0.0f;
    }
    /* 7. Stall (decided by the motor layer: PWM high, encoders still). */
    if (in->stalled) {
        o.flags |= SF_STALLED;
        lin = ang = 0.0f;
    }
    /* 8. Battery. */
    if (in->battery_mv > 0 && in->battery_mv < BATTERY_CUTOFF_MV) {
        o.flags |= SF_BATTERY_CUTOFF;
        lin = ang = 0.0f;
    } else if (in->battery_mv > 0 && in->battery_mv < BATTERY_WARN_MV) {
        o.flags |= SF_BATTERY_WARN;
    }
    /* 9. Thermal: report only (the Pi lowers its load). */
    if (in->soc_temp_c > THERMAL_THROTTLE_C) o.flags |= SF_THERMAL;
    /* 10. Speed caps by mode. */
    float cap = in->mode == MODE_DOCK_FINAL ? DOCK_FINAL_MPS : in->mode == MODE_CAREFUL ? CAREFUL_CAP_MPS : NORMAL_CAP_MPS;
    if (fabsf(lin) > cap) o.flags |= SF_SPEED_CAP;
    lin = clampf(lin, -cap, cap);
    float max_ang = 2.0f * TOP_SPEED_MPS / TRACK_SPACING_M;
    ang = clampf(ang, -max_ang, max_ang);

    o.lin_mps = lin;
    o.ang_rps = ang;
    o.new_flags = o.flags & ~s->prev_flags;
    s->prev_flags = o.flags;
    return o;
}
