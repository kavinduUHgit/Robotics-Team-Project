# ADR 005: Procedural face rendering with sprite overlays

**Status:** accepted (P0)

## Context
The face is a 128×64 monochrome OLED. Expressions must blend, track gaze, blink, "talk" with the TTS
amplitude and be driven by events, mood and the LLM. Hand-drawn frame animations can't blend or
track gaze.

## Decision
Eyes are **parametric** (`EyePose`: centre, size, corner radius, lids, pupil offset, squash, slant,
brightness) and rasterised every frame into `FaceRT` (CPU into a `Texture2D`, then blitted;
< 0.3 ms). Emotions are `EyePose` presets with idle micro-animations; choreography clips are
multi-track timelines (face, neck, body primitives, LEDs, sound, markers). 1-bit sprite overlays
(hearts, Zzz, icons, digits) are drawn programmatically and can be replaced by artists' PNGs.

## Consequences
- Any two poses blend; gaze and talking are just parameter offsets.
- The same renderer can run on the Pi (numpy) driving the SSD1309 over SPI.
