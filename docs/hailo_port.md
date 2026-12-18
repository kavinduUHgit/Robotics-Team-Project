# Porting percy's vision to the Raspberry Pi 5 + Hailo-10H

On the laptop every vision model runs on CPU through ONNX Runtime / OpenCV / MediaPipe. On the robot the heavy
models move to the Hailo-10H NPU; the Python interfaces in `Brain/src/percy/vision/` stay the same, so only the
engine classes change.

| Stage | Laptop (now) | Pi 5 + Hailo-10H (plan) | Notes |
|---|---|---|---|
| Face detection | YuNet ONNX (OpenCV DNN) | SCRFD-2.5g or YuNet compiled to HEF | Hailo model zoo ships SCRFD; same 5-point landmarks |
| Face embedding | SFace ONNX (128-d) | ArcFace-MobileFaceNet HEF (512-d) | re-enrol people after switching (templates differ) |
| Objects | YOLOv8n ONNX (fp16) | YOLOv8n / YOLO11n HEF | `hailo_model_zoo` has both; keep the COCO → robot vocabulary |
| Gestures, face mesh | MediaPipe tasks (CPU) | MediaPipe on CPU at 5 fps, or a hand-landmark HEF | the Pi's A76 cores manage ~5 fps |
| OCR | RapidOCR (CPU) | PaddleOCR det/rec HEF or CPU on demand | on demand only, latency is acceptable |
| VLM | Ollama moondream / qwen2.5vl:3b | Hailo-10H GenAI (LLM/VLM on the NPU's 8 GB) or CPU moondream | the Hailo-10H runs small generative models |
| AprilTag | pupil-apriltags (CPU) | same | cheap |

Steps:
1. Install HailoRT + `hailo-apps` on Raspberry Pi OS (Bookworm 64-bit); check `hailortcli fw-control identify`.
2. Fetch precompiled HEFs for Hailo-10H from the Hailo Model Zoo (or compile the ONNX files with the Dataflow
   Compiler on an x86 host).
3. Add `HailoFaceEngine` / `HailoObjectEngine` classes with the same `detect()` signatures and select them in
   `VisionModule.start` when `vision.backend: hailo` (profile `pi5`).
4. Camera: use `picamera2` (IMX708) instead of PBP frames (`vision.source: picam`), 640×480 at 15 fps for
   detection, full resolution for photos.
5. Measure with the dashboard's vision fps/ms readout; target faces ≥ 10 fps, objects ≥ 8 fps.
