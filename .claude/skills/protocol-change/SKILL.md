---
name: protocol-change
description: Change the PBP v1 protocol between the Python brain and Unity (new message type, new field, new enum value) as one atomic commit - pydantic model, generated JSON schema, golden example, C# DTO, both contract tests, PBP_v1.md. Use for any change to what crosses the WebSocket.
---

# Change PBP v1

**Rule: one commit = schema + golden example + C# DTO + Python model + both contract tests (+ PBP_v1.md).**

The Python pydantic models are the source of truth. If an existing message can carry the data (e.g. `ui.input`
has a free `panel`/`value`), prefer that: then it isn't a protocol change.

1. **Python model.** In `Brain/src/percy/protocol/models.py`, add or extend the `Msg` subclass and register a new type
   in the type map at the bottom (`"t": Model`). Optional fields need defaults, for backward compatibility.
2. **Schemas.** `cd Brain && uv run python -m percy.protocol.gen_schemas` regenerates `Protocol/schemas/*.json`.
   Never hand-edit them.
3. **Golden example.** `Protocol/examples/<type>.json` is one per type; the file stem is the type. Variants go in
   `Protocol/examples/variants/<type>.<variant>.json`.
4. **C# DTO.**
   - Brain → Unity: `Assets/DeskBuddy/Scripts/Bridge/Protocol/PbpBrainToUnity.cs`.
   - Unity → brain: `PbpUnityToBrain.cs`.
   - Newtonsoft attributes: snake_case `[JsonProperty("field")]`.
   - Handle the message in `Scripts/Bridge/PbpBridge.Inbound.cs` or send it from `PbpBridge.Outbound.cs`.
5. **Contract tests** (both must parse every example):
   - Python: `Brain/tests/contract/test_pbp_examples.py`, plus a variant test if you added one.
   - C#: `Assets/DeskBuddy/Tests/EditMode/PbpContractTests.cs`, plus a variant test.
6. **Docs.** Add the message to its section in `Protocol/PBP_v1.md`. Bump the minor version only for breaking changes.
7. **Safety.**
   - No message may disable the SafetyVeto, the cliff veto, the servo limits or the watchdog.
   - `config.set` keeps its whitelist.
   - Run `grep -rn "Veto\|SafetyConfig\|EStop" Brain Assets/DeskBuddy/Scripts/Bridge` and justify every new hit.
8. **Verify:**
   - `cd Brain && uv run pytest tests/contract tests/integration -q`
   - Unity compiles, then EditMode `PbpContractTests`.
   - Firmware UART frames are separate (`Protocol/uart_vectors.json`, `percy/hal/uart_codec.py`); change them only on
     purpose.
9. Commit: `feat(d3-pNN): protocol <what>`.
