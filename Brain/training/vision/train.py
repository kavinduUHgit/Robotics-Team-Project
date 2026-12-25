"""Desk object detector (spec 18.3): ultralytics yolo11n on the Unity synthetic set desk_synth_v1.

640 px, 50 epochs, Apple `mps` (falls back to cpu), early stop (patience 10). Exports ONNX to
Brain/models/desk_yolo/<ts>/ (registered → the brain's ObjectEngine prefers it) and copies it to
Assets/DeskBuddy/Models/ML/YOLO/desk_yolo11n.onnx + desk_classes.txt for the Unity detector.
Make the data first: Unity menu DeskBuddy/D3/Synthetic Data Capture (or F6 in Play mode).

After the scene's look changes, adapt the last model instead of starting over (minutes, not hours):
`--dataset desk_synth_v2 --weights models/desk_yolo/<ts>/train/weights/best.pt --freeze 10 --epochs 10 --lr 0.0005`.
"""

from __future__ import annotations

import argparse
import shutil
from pathlib import Path

import yaml

from training.common import BRAIN, out_dir, register, write_metrics

DATASETS = Path(__file__).parent / "datasets"
UNITY = BRAIN.parent / "Assets" / "DeskBuddy" / "Models" / "ML" / "YOLO"


def squash(root: Path, size: int) -> int:
    """Stretch the 4:3 pictures to size × size, as YoloDetector does with the camera image (labels are normalised, so they
    stay right). Trained on letterboxed pictures, the model would meet objects a third taller than it learnt."""
    import cv2

    done = 0
    for f in root.glob("images/*/*.jpg"):
        im = cv2.imread(str(f))
        if im is None or im.shape[:2] == (size, size):
            continue
        cv2.imwrite(str(f), cv2.resize(im, (size, size), interpolation=cv2.INTER_AREA))
        done += 1
    return done


def main(
    epochs: int = 50,
    imgsz: int = 640,
    device: str = "mps",
    batch: int = 16,
    dataset: str = "desk_synth_v1",
    weights: str = "yolo11n.pt",
    freeze: int = 0,
    lr: float | None = None,
) -> dict[str, object]:
    root = DATASETS / dataset
    data = root / "data.yaml"
    if not data.exists():
        raise SystemExit(f"{data} missing: run the Unity synthetic capture first (DeskBuddy/D3/Synthetic Data Capture)")
    try:
        from ultralytics import YOLO
    except ImportError as e:
        raise SystemExit("ultralytics not installed: `uv sync --extra yolo`") from e
    import torch

    if device == "mps" and not torch.backends.mps.is_available():
        device = "cpu"
    print(f"{squash(root, imgsz)} pictures stretched to {imgsz} × {imgsz}")
    d = out_dir("desk_yolo")
    model = YOLO(weights)
    tune = {"optimizer": "AdamW", "lr0": lr, "close_mosaic": min(3, epochs)} if lr else {}
    model.train(
        data=str(data),
        epochs=epochs,
        imgsz=imgsz,
        device=device,
        batch=batch,
        patience=10,
        workers=2,
        seed=0,
        deterministic=True,
        project=str(d),
        name="train",
        exist_ok=True,
        plots=True,
        verbose=False,
        freeze=freeze or None,
        **tune,
    )
    best = d / "train" / "weights" / "best.pt"
    tuned = YOLO(str(best))
    val = tuned.val(data=str(data), imgsz=imgsz, device=device, verbose=False)
    onnx = Path(tuned.export(format="onnx", imgsz=imgsz, opset=12, simplify=True))
    shutil.copy(onnx, d / "desk_yolo11n.onnx")
    names = yaml.safe_load(data.read_text())["names"]
    (d / "names.txt").write_text("\n".join(names[i] for i in sorted(names)))
    UNITY.mkdir(parents=True, exist_ok=True)
    shutil.copy(d / "desk_yolo11n.onnx", UNITY / "desk_yolo11n.onnx")
    shutil.copy(d / "names.txt", UNITY / "desk_classes.txt")
    m = {
        "map50": round(float(val.box.map50), 4),
        "map50_95": round(float(val.box.map), 4),
        "epochs": epochs,
        "imgsz": imgsz,
        "device": device,
        "dataset": str(root.relative_to(BRAIN)),
        "weights": weights,
        "classes": len(names),
    }
    write_metrics(d, m)
    register("desk_yolo", d, m, {"onnx": "desk_yolo11n.onnx", "names": "names.txt", "weights": "train/weights/best.pt"})
    print(m)
    return m


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--epochs", type=int, default=50)
    ap.add_argument("--imgsz", type=int, default=640)
    ap.add_argument("--device", default="mps")
    ap.add_argument("--batch", type=int, default=16)
    ap.add_argument("--dataset", default="desk_synth_v1", help="folder in training/vision/datasets")
    ap.add_argument("--weights", default="yolo11n.pt", help="start from these weights")
    ap.add_argument("--freeze", type=int, default=0, help="keep the first n layers as they are (10 = the backbone)")
    ap.add_argument("--lr", type=float, default=None, help="fixed start learning rate (AdamW), for adapting a model")
    a = ap.parse_args()
    main(a.epochs, a.imgsz, a.device, a.batch, a.dataset, a.weights, a.freeze, a.lr)
