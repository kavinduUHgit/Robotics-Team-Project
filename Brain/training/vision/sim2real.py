"""Sim-to-real check (spec 18.3): mAP50 of the synthetic-trained detector on ~40 of the user's own desk photos.

Label the photos in Label Studio (export "YOLO"), unzip to training/vision/datasets/real_check/{images,labels}/ with the
same class order as desk_synth_v1 (classes.txt in the export must match). Personal photos stay git-ignored.
"""

from __future__ import annotations

from pathlib import Path

import yaml

from training.common import lookup, write_metrics

HERE = Path(__file__).parent
REAL = HERE / "datasets" / "real_check"


def main() -> dict[str, float]:
    from ultralytics import YOLO

    run = lookup("desk_yolo")
    if run is None:
        raise SystemExit("train the detector first (make train-vision)")
    if not (REAL / "images").exists():
        raise SystemExit(f"put labelled photos in {REAL}/images and {REAL}/labels (Label Studio YOLO export)")
    synth = yaml.safe_load((HERE / "datasets" / "desk_synth_v1" / "data.yaml").read_text())
    cfg = REAL / "data.yaml"
    cfg.write_text(yaml.safe_dump({"path": str(REAL), "train": "images", "val": "images", "names": synth["names"]}))
    val = YOLO(str(run / "train" / "weights" / "best.pt")).val(data=str(cfg), imgsz=640, verbose=False)
    m = {"real_map50": round(float(val.box.map50), 4), "real_images": len(list((REAL / "images").glob("*")))}
    write_metrics(run, {**yaml.safe_load((run / "metrics.json").read_text()), **m})
    print(m)
    return m


if __name__ == "__main__":
    main()
