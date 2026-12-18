---
name: add-intent
description: Add or fix a fast-path voice intent (rule-based, no LLM) in percy, plus its classifier seeds and held-out test phrases. Use when a spoken command should work instantly and offline, or when a phrase is routed to the wrong intent.
---

# Add a fast intent

Routing order (`percy/dialogue/manager.py`):
1. Rules in `percy/dialogue/intents.py` (`match()`).
2. The trained classifier (`intent_clf.py`, p ≥ 0.6, no-argument tools only).
3. The LLM.

## Steps
1. `Brain/src/percy/dialogue/intents.py`: add a `has(...)` block that returns `Intent(name, actions=[Action(type, args)],
   reply=..., face=..., control=...)`.
   - **Order matters.** A broad pattern can swallow a narrow one: "get off the dock" contains "dock", so `undock`
     must come before `dock`.
   - Action types must be ones Unity's ActionServer knows (see `Protocol/PBP_v1.md`, action.request).
2. If Unity's Offline interpreter should understand it too, add the phrase to
   `Assets/DeskBuddy/Scripts/Commands/TextCommandInterpreter.cs`.
3. Classifier data:
   - Add 10–15 seed phrasings to `Brain/training/intent/seeds.yaml`.
   - Add 3–5 **new** phrasings (never in the seeds) to `Brain/training/intent/test_set.yaml`. Quote yes/no:
     YAML 1.1 turns them into booleans.
   - `build_data.py` asserts there is no leak between the two.
4. Tests:
   - A case in `Brain/tests/unit/test_dialogue.py`.
   - A deterministic (`llm: false`) golden conversation if it reaches the body; it runs against FakeUnity.
5. Run `make train-intent`, then `make evals`. T14 targets accuracy ≥ 0.95 and out-of-scope recall ≥ 0.90.
