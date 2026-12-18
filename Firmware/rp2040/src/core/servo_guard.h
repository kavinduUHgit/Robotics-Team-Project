/* Neck command guard: reject non-finite, clamp to soft limits, rate-limit. Angles in centi-degrees. */
#ifndef PERCY_SERVO_GUARD_H
#define PERCY_SERVO_GUARD_H
#include <stdbool.h>
#include <stdint.h>

typedef struct { int32_t pan_cdeg, tilt_cdeg; } neck_pose_t;

/* Clamp a requested pose to the soft limits. Returns false (and leaves *out unchanged) for a nonsense request. */
bool servo_guard_clamp(int32_t pan_cdeg, int32_t tilt_cdeg, neck_pose_t *out);
/* Move `cur` towards `goal` by at most speed_dps * dt; speed is capped at NECK_MAX_DPS. */
void servo_guard_rate(neck_pose_t *cur, const neck_pose_t *goal, uint16_t speed_dps, float dt);

#endif
