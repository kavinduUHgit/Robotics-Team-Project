# Desk object detector (spec 18.3)

1. **Data (Unity):** open `DeskBuddy.unity`, menu **DeskBuddy → D3 → Synthetic Data Capture** (edit mode, progress bar)
   or press **F6** in Play mode. 1,200 train + 200 val images (settings on `SyntheticDataCapture`) to `datasets/desk_synth_v1/` with `data.yaml`.
   Randomised per image: desk props (RandomDesk), lighting preset, sun 0.2–1.4×, lamp, prop colour (±0.15 value),
   0–6 distractor primitives, robot position/heading on the desk + neck tilt (camera 10–16 cm above the desk),
   exposure 0.7–1.3×, noise σ 0.02, blur 0–2 px. Labels from an ID pass (flat colours): boxes ≥ 12 px and ≥ 30 % visible
   against the object rendered alone. Classes: mug, phone, keyboard, mouse, laptop, book, plant, toy, dock, person_head.
2. **Train:** `make train-vision` (ultralytics yolo11n, 640, 50 epochs, mps, patience 10) → ONNX in
   `Brain/models/desk_yolo/<ts>/` and `Assets/DeskBuddy/Models/ML/YOLO/desk_yolo11n.onnx`.
3. **Sim-to-real:** label ~40 of your own desk photos in Label Studio (YOLO export) into `datasets/real_check/`, run
   `uv run python -m training.vision.sim2real` → `real_map50`.
