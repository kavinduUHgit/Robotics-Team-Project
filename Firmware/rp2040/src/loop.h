/* The firmware's 200 Hz control tick: sensors -> SafetyVeto v2 -> motor PI / servos -> telemetry; UART commands in. */
#ifndef PERCY_LOOP_H
#define PERCY_LOOP_H
#include <stdint.h>

#include "core/safety.h"

void loop_init(void);
void loop_tick(uint32_t now_ms);
/* For tests and the smoke run. */
uint32_t loop_safety_flags(void);
float loop_out_lin(void);

#endif
