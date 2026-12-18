#include "servo_guard.h"

#include "percy_config.h"

static int32_t clampi(int32_t v, int32_t lo, int32_t hi) { return v < lo ? lo : v > hi ? hi : v; }

bool servo_guard_clamp(int32_t pan_cdeg, int32_t tilt_cdeg, neck_pose_t *out) {
    /* int16 on the wire, so values are finite; a pose far beyond any limit is treated as corrupt. */
    if (pan_cdeg < -36000 || pan_cdeg > 36000 || tilt_cdeg < -36000 || tilt_cdeg > 36000) return false;
    out->pan_cdeg = clampi(pan_cdeg, PAN_SOFT_MIN_CDEG, PAN_SOFT_MAX_CDEG);
    out->tilt_cdeg = clampi(tilt_cdeg, TILT_SOFT_MIN_CDEG, TILT_SOFT_MAX_CDEG);
    return true;
}

static int32_t towards(int32_t cur, int32_t goal, int32_t step) {
    int32_t d = goal - cur;
    return cur + (d > step ? step : d < -step ? -step : d);
}

void servo_guard_rate(neck_pose_t *cur, const neck_pose_t *goal, uint16_t speed_dps, float dt) {
    uint16_t sp = speed_dps == 0 || speed_dps > NECK_MAX_DPS ? NECK_MAX_DPS : speed_dps;
    int32_t step = (int32_t)(sp * 100.0f * dt + 0.5f);
    if (step < 1) step = 1;
    cur->pan_cdeg = clampi(towards(cur->pan_cdeg, goal->pan_cdeg, step), PAN_HARD_MIN_CDEG, PAN_HARD_MAX_CDEG);
    cur->tilt_cdeg = clampi(towards(cur->tilt_cdeg, goal->tilt_cdeg, step), TILT_HARD_MIN_CDEG, TILT_HARD_MAX_CDEG);
}
