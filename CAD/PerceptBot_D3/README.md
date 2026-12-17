# PerceptBot D3 (rev C): LOOI-style desk companion with on-device AI

Tracked desk companion with a **thin screen face floating forward on a 2-axis neck** (pan to look around,
tilt to look up/down), a smooth tapered body with soft track pods, its own camera, microphones and speaker,
and enough compute (Raspberry Pi 5 + Hailo-10H) to run a small LLM locally.

**Rev C changes**
- **Neck moved to the front** of the body top. The screen now sits over the front edge, like LOOI's phone.
- **Smaller body:** 108 mm long (was 124) and 55 mm high (was 58).
  - **Internals:** front sensors, cliff sensors, speaker and amp repacked closer to the Pi.
  - **Track axles:** 72 mm apart (was 76).
- **Weight:** 460 g.
- **Pan servo:** now lies forward from the pan axis, in a slim pocket clear of the AI HAT heatsink.

**Rev B (kept):**
- **Neck:** pan ±90° + tilt −20°…+30°, both servos hidden.
- **Screen:** 70 × 52 × 9.5 mm with edge-to-edge glass.
- **Body:** tapered hull with soft track pods.

## Files

| File | Use it for |
|---|---|
| `PerceptBot_D3.step` | **Fusion 360.** *File → Open → Open from my computer* (or upload to the Data Panel). 65 named components, nested as Body / Electronics / Track_L / Track_R / Neck_Pan ▸ Head, in mm with colours. |
| `PerceptBot_D3.fbx` | **Unity** (recommended). 1 unit = 1 m, +Y up, +Z forward, +X right, all rotations zero. |
| `PerceptBot_D3.glb` | glTF 2.0 (Unity glTFast, Blender, three.js, web viewers). Same hierarchy/pivots. |
| `PerceptBot_D3.obj` + `.mtl` | Universal fallback (no hierarchy). |
| `PerceptBot_D3.blend` | Blender scene with materials and the pan/tilt empties. |
| `STL_print/` | 14 printable parts at 1:1, in mm: hull ×2, track pods ×2, accent strips ×2, sprockets ×4, neck base, neck arm, screen shell, shutter. |
| `PerceptBot_D3_Blueprint.pdf` | 4 × A3 sheets: general arrangement, sections, annotated renders, spec/BOM/power. |
| `renders/` | Hero, rear, x-ray and exploded renders. |
| `src/` | Parametric source (Python/CadQuery). Edit `model.py`, re-run, and every file regenerates. |

## Unity hierarchy (FBX / GLB)

```
PerceptBot_D3              root on the ground under the robot's centre
├─ Body                    hull, pods, visor, neck base (fixed), pan servo, touch pads
├─ Electronics             Pi 5, AI HAT+ 2, battery, boards, motors, sensors, speaker…
├─ Track_L / Track_R       Track_Belt_* + Sprocket_*_Front/_Rear (pivot ON the axle → spin about local X)
└─ Neck_Pan                pivot (0, 0.0627, 0.026) m → rotate about local Y = look left/right (±90°)
   ├─ Neck_Arm, Tilt_Servo
   └─ Head_Tilt            pivot (0, 0.0862, 0.036) m → rotate about local X = look up/down (−20°…+30°)
      └─ Screen_Shell, Face_Glass, OLED panel, Camera, Mics, Mute_Button, Privacy_Shutter…
```
**Import settings:** Model → *Convert Units* ON, Scale Factor 1; Rig → None; Materials → *Extract Materials*.

**Physics:**
- **Mass and balance:** 0.460 kg, centre of mass ≈ (0.000, 0.031, 0.004) m.
- **Tracks:** simulate each track as two driven wheels. Put an ArticulationBody revolute joint on each `Sprocket_*` pivot
  (r = 0.016 m, 0.072 m apart), and scroll a texture on `Track_Belt_*` for the visual.
- **Neck:** drive `Neck_Pan` / `Head_Tilt` from a script, or with revolute joints (pan axis Y, tilt axis X)
  for physical head motion.
- **Sensor origins:**
  - **ToF:** `ToF_VL53L5CX`
  - **Cliff:** `Cliff_ToF_FL/FR/RL/RR`
  - **Camera:** `Camera_Lens`, which pans and tilts with the head

## Design decisions

- **Form.** Following LOOI: a compact, low tracked base with the face held up at the front on a neck.
  - **Neck:** a pan turntable at the front of the top plus a slim arm leaning forward to the tilt hinge.
  - **Screen:** reads like a phone held up to look at you. It clears the body for every pan/tilt combination (checked in CAD).
- **Screen head.**
  - **Display:** a 2.42" OLED *bare glass panel on FPC* (SSD1309, 128×64) behind 1.1 mm smoked cover glass. Its driver board
    is thin, so the head is only 9.5 mm deep.
  - **Camera:** an 8 MP IMX219 "spy" camera (8.5 mm module) sits in the top bezel behind the glass.
  - **Top edge:** 2 MEMS mics, a hardware mic-mute button and the privacy shutter slider.
- **Compute.** Raspberry Pi 5 (8 GB; 16 GB if budget allows) + active cooler, plus a Raspberry Pi AI HAT+ 2
  (Hailo-10H, 40 TOPS, 8 GB).
  - **LLM:** runs on the Pi CPU with llama.cpp. Gemma 3 1B / Llama 3.2 1B / Qwen2.5 1.5B at Q4 run ≈10–11 tok/s.
  - **Vision:** YOLO, face and gesture detection, and the VLM run on the Hailo.
  - **Real-time:** an RP2040 MCU runs motors, encoders, the cliff/ToF safety veto and the IMU.
- **Servos.** Two micro digital servos (ES9051 class, 4.3 g). The pan servo lies in a slim pocket under the front of the top, ahead of the AI HAT heatsink;
  the tilt servo is enclosed in the neck arm, with its shaft on the hinge axis.
- **Audio.** 28 mm 2 W rear-firing speaker via MAX98357A. Mics are 44 mm apart for sound direction, with WebRTC echo cancellation.
- **Power.** 2S 18650 (7.2 V, ≈25 Wh) → 5 V 5 A buck.
  - **Runtime:** ≈2.9 h idle, ≈1.4 h continuous AI chat.
  - **Charging:** auto-docks on the pogo pins.
- **Privacy.** A physical camera shutter, a hardware mic mute with a red LED, and no cloud.

## Next steps / limits
1. Screw bosses, snap fits, cable routing and the dock aren't modelled yet. These are good next jobs for M1/M2.
2. Print the hull in PETG (Pi 5 + Hailo get warm). Print the tracks in TPU 95A, or buy a 12 mm micro track and update `model.py`.
3. The cover glass is a 1.1 mm smoked acrylic or glass part. Laser-cut it from the `Face_Glass` outline.
4. M2 should price the BOM on sheet 4.

## Regenerating
```bash
pip install cadquery bpy cairocffi
cd src
python model.py && python check.py      # build + interference + pan/tilt sweep + mass
python export_cad.py                     # STEP, STL, meshes
python blender_build.py                  # FBX, GLB, OBJ, .blend
python render.py && python anchors.py    # renders (Cycles, CPU)
python blueprint.py                      # A3 blueprint PDF
```

## Research sources
- LOOI L-01 product page: https://looirobot.com/products/looi-robot
- LOOI review (dual tracks, cliff sensors, 3D ToF): https://keyirobot.com/blogs/buying-guide/looi-robot-charger-review
- LOOI sensors: https://bikmantech.com/blogs/blogs/looi-robot-the-ultimate-ai-desk-companion
- Raspberry Pi AI HAT+ 2: https://raspberrypi.com/products/ai-hat-plus-2
- AI HAT+ 2 vs Pi 5 CPU for LLMs: https://jeffgeerling.com/blog/2026/raspberry-pi-ai-hat-2
- Pi 5 LLM benchmarks: https://stratospherelinuxips.readthedocs.io/en/develop/immune/research_rpi_llm_performance.html
