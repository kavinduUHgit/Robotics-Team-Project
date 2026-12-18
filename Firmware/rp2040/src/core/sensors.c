#include "sensors.h"

#include <string.h>

#include "percy_config.h"

#define DROPOFF_DELTA_MM 40   /* Appendix A tof.dropoff_delta_mm */

void cliff_init(cliff_debounce_t *c) { memset(c, 0, sizeof(*c)); }

uint8_t cliff_update(cliff_debounce_t *c, const uint8_t mm[4]) {
    c->mask = 0;
    for (int i = 0; i < 4; i++) {
        uint8_t raw = mm[i] > CLIFF_THRESHOLD_MM ? 1 : 0;
        c->hist[i] = (uint8_t)(((c->hist[i] << 1) | raw) & ((1u << CLIFF_DEBOUNCE_OF) - 1));
        int n = 0;
        for (int b = 0; b < CLIFF_DEBOUNCE_OF; b++) n += (c->hist[i] >> b) & 1;
        if (n >= CLIFF_DEBOUNCE_NEED) c->mask |= (uint8_t)(1u << i);
    }
    return c->mask;
}

/* Row 0 = top of the field of view, row 7 = bottom (looking at the desk just ahead). */
#define Z(r, c) ((r) * TOF_ZONES + (c))

void tof_calibrate(tof_floor_t *f, const uint16_t mm[TOF_ZONES * TOF_ZONES], const uint8_t valid[TOF_ZONES * TOF_ZONES]) {
    f->calibrated = true;
    for (int c = 0; c < TOF_ZONES; c++) {
        f->floor_mm[c] = valid[Z(TOF_ZONES - 1, c)] ? mm[Z(TOF_ZONES - 1, c)] : 0;
        if (!f->floor_mm[c]) f->calibrated = false;
    }
}

float tof_obstacle_m(const uint16_t mm[TOF_ZONES * TOF_ZONES], const uint8_t valid[TOF_ZONES * TOF_ZONES]) {
    float best = 1e9f;
    for (int r = TOF_ZONES / 2 - 1; r <= TOF_ZONES / 2; r++)
        for (int c = TOF_ZONES / 4; c < TOF_ZONES - TOF_ZONES / 4; c++)
            if (valid[Z(r, c)] && mm[Z(r, c)] / 1000.0f < best) best = mm[Z(r, c)] / 1000.0f;
    return best;
}

bool tof_dropoff(const tof_floor_t *f, const uint16_t mm[TOF_ZONES * TOF_ZONES], const uint8_t valid[TOF_ZONES * TOF_ZONES]) {
    if (!f->calibrated) return false;
    int hits = 0;
    for (int c = TOF_ZONES / 4; c < TOF_ZONES - TOF_ZONES / 4; c++) {
        int z = Z(TOF_ZONES - 1, c);
        if (!valid[z] || mm[z] > f->floor_mm[c] + DROPOFF_DELTA_MM) hits++;
    }
    return hits >= 2;   /* two centre zones agree */
}
