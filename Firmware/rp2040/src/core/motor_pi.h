/* Per-track speed PI with anti-windup, acceleration limit and PWM dead-band compensation; stall detection. */
#ifndef PERCY_MOTOR_PI_H
#define PERCY_MOTOR_PI_H
#include <stdbool.h>
#include <stdint.h>

typedef struct {
    float target_mps;   /* after the accel limit */
    float integ;
    float pwm;          /* -1..1 */
    uint32_t stall_ms;
} motor_pi_t;

void motor_pi_init(motor_pi_t *m);
/* One control tick: desired track speed and measured speed (m/s), dt (s). Returns PWM -1..1. */
float motor_pi_step(motor_pi_t *m, float desired_mps, float measured_mps, float dt);
/* Watchdog stop: target ramps to 0 within STOP_DECEL_S (from top speed) and the loop's braking effort against
   remaining motion is capped at STOP_PLUG_PWM. Mirrors MotorDriver's fast stop in the Unity twin. */
float motor_pi_stop_step(motor_pi_t *m, float measured_mps, float dt);
bool motor_pi_stalled(const motor_pi_t *m);
/* Track speeds from body velocity (positive angular = turn right). */
void motor_mix(float lin_mps, float ang_rps, float *left_mps, float *right_mps);

#endif
