# Third-party software used by percy

Installed with `uv` from PyPI (versions pinned in `uv.lock`). Optional extras are only installed when asked for.

| Package | Licence | Used for |
|---|---|---|
| pydantic | MIT | PBP models, config |
| websockets | BSD-3-Clause | PBP server |
| fastapi, uvicorn | MIT, BSD-3-Clause | web dashboard (port 8081) |
| structlog | MIT / Apache-2.0 | logging |
| PyYAML | MIT | config files |
| numpy | BSD-3-Clause | audio / vision maths |
| typer | MIT | command line |
| APScheduler | MIT | timers, alarms, reminders |
| python-dateutil, dateparser | Apache-2.0 / BSD-3-Clause | natural-language times |
| pytest, pytest-asyncio, hypothesis, ruff, mypy (dev) | MIT / Apache-2.0 / MPL-2.0 | tests and checks |

## Voice (Phase 8)

| Package / model | Licence | Used for |
|---|---|---|
| sounddevice | MIT | microphone capture |
| onnxruntime | MIT | Silero VAD, openWakeWord |
| openWakeWord (+ `hey_jarvis` pre-trained model) | Apache-2.0 (code), CC BY-NC-SA 4.0 (pre-trained models: coursework/demo use only) | wake word |
| Silero VAD (`silero_vad.onnx`, github.com/snakers4/silero-vad) | MIT | voice activity detection |
| mlx-whisper (+ `mlx-community/whisper-*-mlx` weights, OpenAI Whisper) | MIT | speech-to-text on Apple silicon |
| faster-whisper (optional fallback) | MIT | speech-to-text elsewhere |
| piper-tts | GPL-3.0 (piper1-gpl) | text-to-speech engine (run as a separate library, unmodified) |
| Piper voices en_GB alba / alan / jenny_dioco (huggingface.co/rhasspy/piper-voices) | see each voice's MODEL_CARD on Hugging Face (dataset licences differ per voice; check before redistributing) | robot voice |
| scipy | BSD-3-Clause | signal processing |
| torch (pulled in by openWakeWord/mlx-whisper deps) | BSD-3-Clause | model runtime dependency |

## LLM and memory (Phase 9)

| Package / model | Licence | Used for |
|---|---|---|
| Ollama (Homebrew, models in Brain/models/ollama) + qwen2.5:0.5b (laptop default) / qwen2.5:1.5b / llama3.2 | MIT (Ollama); Apache-2.0 (Qwen2.5 0.5B, 1.5B); Llama 3.2 Community Licence | local LLM |
| ollama (Python client, optional) / httpx | MIT / BSD-3-Clause | Ollama HTTP API |
| fastembed + BAAI/bge-small-en-v1.5 | Apache-2.0 / MIT | memory embeddings, tool selection, intent classifier |

## Vision (Phase 10)

| Package / model | Licence | Used for |
|---|---|---|
| opencv-python (+ YuNet, SFace from opencv_zoo) | Apache-2.0 (code and both models) | face detection + recognition, JPEG |
| mediapipe (+ gesture_recognizer.task, face_landmarker.task) | Apache-2.0 | gestures, nod/shake, blink |
| YOLOv8n ONNX (reused from `Assets/DeskBuddy/Models/ML/YOLO`) | GPL-3.0 (Ultralytics) — coursework use | objects |
| rapidocr-onnxruntime | Apache-2.0 | OCR |
| pupil-apriltags | BSD-2-Clause (AprilTag 3: BSD) | AprilTags in webcam/real mode |
| qrcode | BSD | QR helpers |
| Ollama VLM moondream / qwen2.5vl:3b (optional, pulled by the user) | Apache-2.0 / Qwen licence | "what is this?" |
