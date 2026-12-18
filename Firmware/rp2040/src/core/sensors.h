/* Sensor interpretation shared by the loop and host tests: cliff 2-of-3 debounce, ToF obstacle / drop-off. */
#ifndef PERCY_SENSORS_H
#define PERCY_SENSORS_H
#include <stdbool.h>
#include <stdint.h>

#define TOF_ZONES 8   /* 8x8 */

typedef struct { uint8_t hist[4]; uint8_t mask; } cliff_debounce_t;   /* hist: last 3 raw readings per sensor (bits) */

void cliff_init(cliff_debounce_t *c);
/* Feed one reading of the 4 cliff ranges (mm; 0xFF = no target = drop). Returns the debounced mask (enum cliff_bit). */
uint8_t cliff_update(cliff_debounce_t *c, const uint8_t mm[4]);

typedef struct { uint16_t floor_mm[TOF_ZONES]; bool calibrated; } tof_floor_t;   /* expected bottom-row ranges */

/* Calibrate the bottom row on a flat, clear desk (boot, or on the dock). */
void tof_calibrate(tof_floor_t *f, const uint16_t mm[TOF_ZONES * TOF_ZONES], const uint8_t valid[TOF_ZONES * TOF_ZONES]);
/* Nearest obstacle in the centre 4x2 zones just below the horizon (m), or 1e9 if none. */
float tof_obstacle_m(const uint16_t mm[TOF_ZONES * TOF_ZONES], const uint8_t valid[TOF_ZONES * TOF_ZONES]);
/* Bottom row reads much further than the calibrated floor (or no target) in the centre zones: a drop-off ahead. */
bool tof_dropoff(const tof_floor_t *f, const uint16_t mm[TOF_ZONES * TOF_ZONES], const uint8_t valid[TOF_ZONES * TOF_ZONES]);

#endif
