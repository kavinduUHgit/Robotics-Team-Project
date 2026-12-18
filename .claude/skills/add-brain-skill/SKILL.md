---
name: add-brain-skill
description: Add a skill (LLM tools) to the Python brain "percy": pydantic args, handler, examples for the intent classifier, registration, tests. Use when asked to give Percy a new ability that the LLM or a voice command can call.
---

# Add a brain skill

Skills are in `Brain/src/percy/skills/`. A skill is a `Skill` subclass with `tools()` returning `Tool`s
(`percy/skills/base.py`).

1. **Write the skill.** Create `Brain/src/percy/skills/<name>.py`. Use `focus.py` as the pattern:
   ```python
   class MyArgs(BaseModel):
       minutes: float = Field(5, ge=1, le=120)          # validate everything; the LLM's arguments are untrusted

   class MySkill(Skill):
       name = "my_skill"
       def tools(self) -> list[Tool]:
           return [Tool("do_thing", "One-line description the LLM sees", MyArgs, self.do_thing,
                        ["example phrase 1", "example phrase 2", "example phrase 3"])]
       async def do_thing(self, a: MyArgs) -> str:
           await self.p.hal.request_action("spin", {"deg": 360}, priority=60, source="skill")   # high-level only
           return "ok: did the thing"            # short; the LLM turns it into speech
   ```
   - Tools with **no arguments** (`NoArgs`) take part in the fast intent classifier through their `examples`.
   - Set `online_only=True` if the tool needs the internet. The `online.enabled` default is false.
2. **Register it.** Add it to the tuple in `Brain/src/percy/dialogue/llm_layer.py` (`self.skills.add(s)`). Companion
   skills go in `percy/companion/module.py`.
3. **Safety.**
   - Never send PWM, and never touch the veto, the servo limits or the watchdog: only actions through `hal`.
   - `config.set` must not gain safety keys.
   - Review check: `grep -rn "Veto\|SafetyConfig\|EStop" Brain Assets/DeskBuddy/Scripts/Bridge`.
4. **Brain-owned data** (timers, memory, to-do) goes in the memory store (`percy/memory/store.py`). Robot state
   (pose, battery, mood) belongs to Unity.
5. **Tests.**
   - A unit test in `Brain/tests/unit/` with `FakeHal` (`tests/unit/test_dialogue.py`).
   - For voice-reachable tools, add a golden conversation in `Brain/tests/evals/golden_conversations.yaml`. Keep
     the total at 25, or update the count test.
   - Add LLM tool-call cases in `Brain/training/llm/tool_cases.py` so the LoRA data covers the new tool.
6. Run `cd Brain && uv run pytest -q && uv run ruff check src tests`.
