# Data card: desk_synth_v1

- **Source:** rendered in Unity 6 URP from the project's own desk scene (no external images). Seed 1701.
- **Size:** 2,000 train / 300 val, 640×480 JPEG (q92), YOLO txt labels.
- **Classes (10):** mug, phone, keyboard, mouse, laptop, book, plant, toy, dock, person_head.
- **Labelling:** automatic from an ID render pass (ground truth by design: this is the synthetic-data labeller).
- **Domain randomisation:** props, lighting, colours, distractors, camera pose, exposure, noise, blur (see README).
- **Known gaps:** one desk model and prop set; procedural textures; the avatar head is a primitive. The sim-to-real
  check on real photos measures the gap.
