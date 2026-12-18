---
name: add-expression
description: Add a face emotion or an expression clip (OLED eyes + neck + LEDs + sound + caption) to PerceptBot D3, and make it reachable from the brain's emotion tags. Use when asked for a new face, reaction, animation or emotion.
---

# Add an expression

Expressions live in Unity. The brain only names them.

## A new emotion (a static eye shape)
1. `Assets/DeskBuddy/Scripts/Face/EmotionLibrary.cs`:
   - Add the name to `Names`. Keep the 14 core emotions first.
   - Add an `EmotionDef` in `Defaults()`: eye shape, lids, pupil, blink rate, LED colour.
2. To use it as a brain tag (`[shy]`), add it to `FACE_TAGS` in `Brain/src/percy/dialogue/emotion_tags.py`.
3. If the persona prompt lists the tags (`Brain/src/percy/dialogue/persona.py`), add it there too.

## A new clip (a timed choreography)
1. `Assets/DeskBuddy/Scripts/Choreography/ClipLibrary.cs`: add one line to `Build()` in the right group, e.g.
   `Add(C("react_x", 2f, 3).Emotion(0f, "happy").Neck(0f, 0f, 8f).Neck(1.8f, 0f, 0f).Led(0f, Warm, LedPattern.Pulse).Sound(0f, Chirp.Happy).Mark(1.9f, "done"));`
   - The second number is the priority (3 = reactions, 5 = interrupts).
   - Neck angles: pan + = right, tilt + = up.
   - The servo limits clamp anything out of range; never work around them.
2. Overlay icons are 12×12 pixel art in `Face/FaceIcons.cs` (`#` = lit).
3. Preview it in **Window → DeskBuddy → Expression Studio**, or with the console: `face clip react_x`.
4. To trigger it from the brain, add a gesture tag in `GESTURE_TAGS` (emotion_tags.py), or call
   `hal.face("clip", name="react_x")` from a skill.

## Check
- `Assets/DeskBuddy/Tests/EditMode/D3FaceTests.cs`: every clip builds, the names are unique, the timings are in range.
  Add a case if the clip is special.
- T12 (expression latency) must stay under 50 ms.
- Compile: no errors in the Unity console.
