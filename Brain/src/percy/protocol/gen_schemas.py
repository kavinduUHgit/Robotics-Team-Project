"""Write Protocol/schemas/*.schema.json from the pydantic models (run after a protocol change)."""

from __future__ import annotations

import json
from pathlib import Path

from percy.protocol.models import PAYLOADS, Envelope

ROOT = Path(__file__).resolve().parents[4]
SCHEMAS = ROOT / "Protocol" / "schemas"


def render() -> dict[str, str]:
    out = {"envelope.schema.json": json.dumps(Envelope.model_json_schema(), indent=1, sort_keys=True) + "\n"}
    for t, model in PAYLOADS.items():
        schema = model.model_json_schema()
        schema["$id"] = f"pbp/v1/{t}"
        schema["title"] = t
        out[f"{t}.schema.json"] = json.dumps(schema, indent=1, sort_keys=True) + "\n"
    return out


def main() -> None:
    SCHEMAS.mkdir(parents=True, exist_ok=True)
    for name, text in render().items():
        (SCHEMAS / name).write_text(text)
    print(f"wrote {len(PAYLOADS) + 1} schemas to {SCHEMAS}")


if __name__ == "__main__":
    main()
