/* SafetyVeto v2 (spec 7.3), the same rules and order as Unity's Scripts/Firmware/SafetyVeto*.cs.
 * Not addressable from the UART: no message switches a rule off. Pure step function + small state, host-testable. */
#ifndef PERCY_SAFETY_H
#define PERCY_SAFETY_H
#include <stdbool.h>
#include <stdint.h>

enum safety_flag {
    SF_ESTOP = 1u << 0, SF_WATCHDOG = 1u << 1, SF_CLIFF_FRONT = 1u << 2, SF_CLIFF_BACK = 1u << 3, SF_DROPOFF = 1u << 4,
    SF_OBSTACLE = 1u << 5, SF_OBSTACLE_SLOW = 1u << 6, SF_PICKED_UP = 1u << 7, SF_STALLED = 1u << 8,
    SF_BATTERY_WARN = 1u << 9, SF_BATTERY_CUTOFF = 1u << 10, SF_THERMAL = 1u << 11, SF_SPEED_CAP = 1u << 12,
    SF_FORCED_MOVE = 1u << 13,
};

enum cliff_bit { CLIFF_FL = 1u << 0, CLIFF_FR = 1u << 1, CLIFF_RL = 1u << 2, CLIFF_RR = 1u << 3 };
enum drive_mode { MODE_NORMAL = 0, MODE_CAREFUL = 1, MODE_DOCK_FINAL = 2 };

typedef struct {
    float lin_mps, ang_rps;     /* requested (positive = forward / turn right) */
    uint8_t mode;               /* enum drive_mode */
    bool estop;                 /* latched (button, UART ESTOP, Pi) */
    uint8_t motion_ticks_missed;
    bool brain_owns_motion;
    uint32_t brain_hb_age_ms;
    uint8_t cliffs;             /* debounced, enum cliff_bit */
    bool tof_dropoff;
    float obstacle_m;           /* nearest ToF return in the path; >= 1e9 when none */
    bool ir_near;
    bool picked_up;
    float tilt_deg;
    bool stalled;
    uint16_t battery_mv;
    float soc_temp_c;
    float heading_deg;          /* the robot's own IMU/odometry heading (for the cliff lock) */
    float travelled_m;          /* signed distance since the last tick (odometry), for the forced move */
} safety_in_t;

typedef struct {
    float lin_mps, ang_rps;     /* what the motors may do */
    bool servos_relax;
    uint32_t flags;             /* enum safety_flag, all active rules */
    uint32_t new_flags;         /* rules that became active this tick (-> SAFETY_EVENT) */
} safety_out_t;

typedef struct {
    uint32_t prev_flags;
    float forced_remaining_m;   /* > 0 forward, < 0 reverse */
    int8_t lock_dir;            /* +1 forward locked (front cliff), -1 reverse locked, 0 none */
    float lock_heading_deg;
} safety_state_t;

void safety_init(safety_state_t *s);
safety_out_t safety_step(safety_state_t *s, const safety_in_t *in);

#endif
