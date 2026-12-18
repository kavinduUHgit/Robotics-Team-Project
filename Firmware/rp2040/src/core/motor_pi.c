#include "motor_pi.h"

#include <math.h>

#include "percy_config.h"

void motor_pi_init(motor_pi_t *m) { m->target_mps = m->integ = m->pwm = 0.0f; m->stall_ms = 0; }

static float pi_step(motor_pi_t *m, float desired_mps, float measured_mps, float dt, float accel, float cap);

float motor_pi_step(motor_pi_t *m, float desired_mps, float measured_mps, float dt) {
    return pi_step(m, desired_mps, measured_mps, dt, ACCEL_MPS2, 1.0f);
}

float motor_pi_stop_step(motor_pi_t *m, float measured_mps, float dt) {
    float accel = TOP_SPEED_MPS / STOP_DECEL_S;
    if (accel < ACCEL_MPS2) accel = ACCEL_MPS2;
    m->integ = 0.0f;   /* the push that kept us moving would fight the stop (wind-up): P + feed-forward only */
    float out = pi_step(m, 0.0f, measured_mps, dt, accel, STOP_PLUG_PWM);
    m->integ = 0.0f;
    return out;
}

static float pi_step(motor_pi_t *m, float desired_mps, float measured_mps, float dt, float accel, float cap) {
    float step = accel * dt, d = desired_mps - m->target_mps;
    m->target_mps += d > step ? step : d < -step ? -step : d;
    float err = m->target_mps - measured_mps;
    float u = MOTOR_KP * err + MOTOR_KI * (m->integ + err * dt);
    float ff = m->target_mps / TOP_SPEED_MPS;                     /* feed-forward */
    float out = ff + u;
    if (out > -1.0f && out < 1.0f) m->integ += err * dt;           /* anti-windup: integrate only when not saturated */
    if (out > 1.0f) out = 1.0f;
    if (out < -1.0f) out = -1.0f;
    if (fabsf(m->target_mps) < 1e-4f && fabsf(out) > cap) out = out > 0 ? cap : -cap;   /* braking effort cap */
    if (fabsf(m->target_mps) < 1e-4f && fabsf(measured_mps) < 1e-3f) { out = 0.0f; m->integ = 0.0f; }
    else if (out != 0.0f) out = (out > 0 ? 1.0f : -1.0f) * (PWM_DEADBAND + (1.0f - PWM_DEADBAND) * fabsf(out));
    m->pwm = out;
    bool pushing = fabsf(out) > STALL_PWM && fabsf(measured_mps) < STALL_ENC_FRAC * TOP_SPEED_MPS * fabsf(out);
    m->stall_ms = pushing ? m->stall_ms + (uint32_t)(dt * 1000.0f + 0.5f) : 0;
    return out;
}

bool motor_pi_stalled(const motor_pi_t *m) { return m->stall_ms > STALL_MS; }

void motor_mix(float lin_mps, float ang_rps, float *left_mps, float *right_mps) {
    float half = 0.5f * TRACK_SPACING_M * ang_rps;
    *left_mps = lin_mps + half;    /* turning right: left track faster */
    *right_mps = lin_mps - half;
}
