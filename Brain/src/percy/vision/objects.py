"""Objects (spec 16): YOLOv8n ONNX (the same model the Unity twin uses), COCO → robot vocabulary, last-seen memory."""

from __future__ import annotations

import time
from dataclasses import dataclass
from pathlib import Path

import numpy as np

from percy.vision.geometry import bearing

ROBOT_VOCAB = {
    "cup": "mug",
    "cell phone": "phone",
    "tv": "monitor",
    "potted plant": "plant",
    "dining table": "desk",
    "laptop": "laptop",
    "book": "book",
    "keyboard": "keyboard",
    "mouse": "mouse",
    "bottle": "bottle",
    "scissors": "scissors",
    "person": "person",
    "teddy bear": "toy",
    "sports ball": "toy",
}
UNITY_YOLO = Path(__file__).resolve().parents[4] / "Assets" / "DeskBuddy" / "Models" / "ML" / "YOLO"


@dataclass
class Obj:
    label: str
    conf: float
    bbox: tuple[float, float, float, float]  # normalised x, y, w, h
    az: float
    el: float


@dataclass
class Sighting:
    label: str
    t: float
    az: float
    el: float
    neck_pan: float
    conf: float


class ObjectEngine:
    def __init__(self, models_dir: Path, conf: float = 0.35) -> None:
        import onnxruntime as ort

        model, names = self._trained(models_dir)  # P13 desk_yolo (synthetic desk classes) when trained
        if model is None:
            model = models_dir / "vision" / "yolov8n.onnx"
            if not model.exists():
                model = UNITY_YOLO / "yolov8n.onnx"
            names = (UNITY_YOLO / "classes.txt") if (UNITY_YOLO / "classes.txt").exists() else None
        if not model.exists():
            raise FileNotFoundError("yolov8n.onnx")
        self.sess = ort.InferenceSession(str(model), providers=["CPUExecutionProvider"])
        self.inp = self.sess.get_inputs()[0].name
        self.dtype = np.float16 if "float16" in self.sess.get_inputs()[0].type else np.float32
        self.names = names.read_text().split("\n") if names else [str(i) for i in range(80)]
        self.conf = conf
        self.memory: dict[str, Sighting] = {}

    @staticmethod
    def _trained(models_dir: Path) -> tuple[Path | None, Path | None]:
        import yaml

        reg = models_dir / "registry.yaml"
        entry = (yaml.safe_load(reg.read_text()) or {}).get("desk_yolo") if reg.exists() else None
        if not entry:
            return None, None
        d = models_dir / entry["path"]
        onnx, names = d / entry["files"]["onnx"], d / entry["files"]["names"]
        return (onnx, names) if onnx.exists() and names.exists() else (None, None)

    def detect(self, bgr: np.ndarray, neck_pan: float = 0.0, neck_tilt: float = 0.0) -> list[Obj]:
        import cv2

        h, w = bgr.shape[:2]
        x = (cv2.resize(bgr, (640, 640))[:, :, ::-1].transpose(2, 0, 1)[None].astype(np.float32) / 255.0).astype(self.dtype)
        out = self.sess.run(None, {self.inp: x})[0][0].astype(np.float32)  # (84, 8400)
        boxes, scores = out[:4].T, out[4:].T
        cls = scores.argmax(1)
        conf = scores.max(1)
        keep = conf >= self.conf
        boxes, cls, conf = boxes[keep], cls[keep], conf[keep]
        rects = [[float(b[0] - b[2] / 2), float(b[1] - b[3] / 2), float(b[2]), float(b[3])] for b in boxes]
        idx = cv2.dnn.NMSBoxes(rects, conf.tolist(), self.conf, 0.45) if rects else []
        objs = []
        now = time.monotonic()
        for i in np.array(idx).flatten():
            rx, ry, rw, rh = rects[i]
            name = self.names[cls[i]].strip() if cls[i] < len(self.names) else str(cls[i])
            label = ROBOT_VOCAB.get(name, name)
            az, el = bearing((rx + rw / 2) / 640 * w, (ry + rh / 2) / 640 * h, w, h)
            o = Obj(label, float(conf[i]), (rx / 640, ry / 640, rw / 640, rh / 640), az + neck_pan, el + neck_tilt)
            objs.append(o)
            self.memory[label] = Sighting(label, now, o.az, o.el, neck_pan, o.conf)
        return objs

    def last_seen(self, label: str) -> Sighting | None:
        label = ROBOT_VOCAB.get(label, label)
        return self.memory.get(label)
