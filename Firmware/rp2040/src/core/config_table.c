#include "config_table.h"

#include <math.h>

#include "percy_config.h"

void config_defaults(runtime_config_t *c) {
    c->motor_kp = MOTOR_KP;
    c->motor_ki = MOTOR_KI;
    c->accel_mps2 = ACCEL_MPS2;
    c->led_brightness = 0.6f;
    c->telemetry_hz = TELEMETRY_HZ;
}

static bool in(float v, float lo, float hi) { return isfinite(v) && v >= lo && v <= hi; }

bool config_set(runtime_config_t *c, uint8_t key, float value) {
    switch (key) {
        case CFG_MOTOR_KP: if (!in(value, 0.0f, 20.0f)) return false; c->motor_kp = value; return true;
        case CFG_MOTOR_KI: if (!in(value, 0.0f, 100.0f)) return false; c->motor_ki = value; return true;
        case CFG_ACCEL: if (!in(value, 0.1f, ACCEL_MPS2)) return false; c->accel_mps2 = value; return true;   /* gentler only */
        case CFG_LED_BRIGHTNESS: if (!in(value, 0.0f, 1.0f)) return false; c->led_brightness = value; return true;
        case CFG_TELEMETRY_HZ: if (!in(value, 1.0f, 100.0f)) return false; c->telemetry_hz = value; return true;
        default: return false;
    }
}
