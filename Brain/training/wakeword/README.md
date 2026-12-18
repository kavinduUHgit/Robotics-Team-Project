# "Hey Percy" wake word (optional, spec 18.4)

Not trained by default: the brain uses openWakeWord's pre-trained `hey_jarvis` and says so in its module status
(`audio.wakeword: hey_percy` falls back to `hey_jarvis` when `models/hey_percy.onnx` is missing).

To train one (about an hour on a free Colab GPU):
1. Open openWakeWord's "automatic model training" notebook (github.com/dscripka/openWakeWord, `notebooks/automatic_model_training.ipynb`).
2. Target phrase `hey percy`; positives are generated with Piper TTS voices (the notebook does this), negatives come
   from the notebook's background speech/noise sets (ACAV100M features, MUSAN/FMA).
3. ~20k positives, 50k steps; download `hey_percy.onnx` to `Brain/models/`.
4. Evaluate: false accepts per hour on 1 h of background audio (TV/music/speech) — target ≤ 0.5/h; false rejects on
   50 recordings of the user saying "hey Percy" at 0.5–2 m — target ≤ 10 %. Record both in `metrics.json` next to the model.
Recordings for the FR test are the user's own; keep them in `Brain/data/` (git-ignored) and delete after.
