/* CONFIG_SET whitelist: motion tunables only. Safety values (cliff, ToF stop, watchdog, limits) have no key. */
#ifndef PERCY_CONFIG_TABLE_H
#define PERCY_CONFIG_TABLE_H
#include <stdbool.h>
#include <stdint.h>

enum config_key { CFG_MOTOR_KP = 1, CFG_MOTOR_KI = 2, CFG_ACCEL = 3, CFG_LED_BRIGHTNESS = 4, CFG_TELEMETRY_HZ = 5 };

typedef struct { float motor_kp, motor_ki, accel_mps2, led_brightness, telemetry_hz; } runtime_config_t;

void config_defaults(runtime_config_t *c);
/* Apply a CONFIG_SET. False for unknown keys (including every safety value) or out-of-range values. */
bool config_set(runtime_config_t *c, uint8_t key, float value);

#endif
