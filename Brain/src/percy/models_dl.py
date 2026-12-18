"""`percy models`: fetch runtime models into Brain/models (git-ignored). Idempotent; skips files already present.

Sources and licences are listed in Brain/THIRD_PARTY.md. Downloads are plain HTTPS GETs of public files, with a
generic user agent and no personal information.
"""

from __future__ import annotations

import shutil
import subprocess
import urllib.request
from pathlib import Path

import structlog

_log = structlog.get_logger("models")
HF_PIPER = "https://huggingface.co/rhasspy/piper-voices/resolve/main/en/en_GB"
VOICES = {"en_GB-alba-medium": "alba/medium", "en_GB-alan-medium": "alan/medium", "en_GB-jenny_dioco-medium": "jenny_dioco/medium"}
SILERO = "https://github.com/snakers4/silero-vad/raw/master/src/silero_vad/data/silero_vad.onnx"
ZOO = "https://github.com/opencv/opencv_zoo/raw/main/models"
MP = "https://storage.googleapis.com/mediapipe-models"
VISION = {
    "face_detection_yunet_2023mar.onnx": f"{ZOO}/face_detection_yunet/face_detection_yunet_2023mar.onnx",
    "face_recognition_sface_2021dec.onnx": f"{ZOO}/face_recognition_sface/face_recognition_sface_2021dec.onnx",
    "gesture_recognizer.task": f"{MP}/gesture_recognizer/gesture_recognizer/float16/latest/gesture_recognizer.task",
    "face_landmarker.task": f"{MP}/face_landmarker/face_landmarker/float16/latest/face_landmarker.task",
}


def _get(url: str, dest: Path) -> None:
    if dest.exists() and dest.stat().st_size > 0:
        return
    dest.parent.mkdir(parents=True, exist_ok=True)
    tmp = dest.with_suffix(dest.suffix + ".part")
    req = urllib.request.Request(url, headers={"User-Agent": "percy-model-fetch/0.1"})
    with urllib.request.urlopen(req, timeout=60) as r, tmp.open("wb") as f:  # noqa: S310 - fixed https URLs
        shutil.copyfileobj(r, f)
    tmp.rename(dest)
    _log.info("model.downloaded", file=str(dest.name), bytes=dest.stat().st_size)


def fetch_all(models_dir: Path, llm_model: str | None = None, voices: list[str] | None = None) -> list[str]:
    done: list[str] = []
    for v in voices or list(VOICES):
        base = f"{HF_PIPER}/{VOICES[v]}/{v}"
        _get(base + ".onnx", models_dir / "piper" / f"{v}.onnx")
        _get(base + ".onnx.json", models_dir / "piper" / f"{v}.onnx.json")
        done.append(f"piper:{v}")
    _get(SILERO, models_dir / "silero_vad.onnx")
    done.append("silero_vad")
    for name, url in VISION.items():
        try:
            _get(url, models_dir / "vision" / name)
            done.append(f"vision:{name}")
        except Exception as e:
            _log.warning("model.vision_failed", file=name, error=str(e)[:100])
    try:
        from openwakeword.utils import download_models

        download_models(["hey_jarvis"])
        done.append("openwakeword:hey_jarvis")
    except Exception as e:
        _log.warning("model.wakeword_failed", error=str(e)[:120])
    if llm_model and shutil.which("ollama"):
        subprocess.run(["ollama", "pull", llm_model], check=False)
        done.append(f"ollama:{llm_model}")
    return done
