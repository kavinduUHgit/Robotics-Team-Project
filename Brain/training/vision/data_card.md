# Data card: desk_synth_v1

- **Source:** rendered in Unity 6 URP from the project's own desk scene (no external images). Seed 1701.
- **Size:** 914 train / 154 val (seeds 1701 and 9001), rendered at 640×480, stretched to 640×640 like the camera image in
  `YoloDetector`, YOLO txt labels. 85 % of the pictures look towards an object 0.18–0.75 m away; the rest are background.
- **Classes (10):** mug, phone, keyboard, mouse, laptop, book, plant, toy, dock, person_head.
- **Labelling:** automatic from an ID render pass (ground truth by design: this is the synthetic-data labeller).
- **Domain randomisation:** props, lighting, colours, distractors, camera pose, exposure, noise, blur (see README).
- **Known gaps:** one desk model and prop set; procedural textures; the avatar head is a primitive. The sim-to-real
  check on real photos measures the gap.

## Labelling bugs found before the first training run (2026-12-22)
Looking at the first pictures with their boxes drawn on showed four faults, all fixed in `SyntheticCapturer`:
1. In edit mode only the head and the dock were labelled (`DetectableObject.All` is empty there): mugs, books and
   keyboards were in the pictures without a box.
2. Dark ID colours were too alike, so objects took each other's pixels.
3. Ambient occlusion darkened the ID pass near the desk: boxes lost their bottom edge, keyboards lost their box.
4. The 40 px minimum box dropped nearly every phone (lying flat, it is ~20 px high half a metre away). Now 12 px.
