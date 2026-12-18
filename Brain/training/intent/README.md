# Intent classifier (spec 18.1)

`make train-intent` (or `uv run python -m training.intent.train [--paraphrase]`):
1. `build_data.py`: 40 intents × 15 hand seeds (`seeds.yaml`, British phrasings and STT-style typos) → 60 per intent with
   prefix/filler/suffix/typo templates; 300 out-of-scope phrases (`oos_seeds.yaml` + templates) labelled `llm`.
   `--paraphrase` adds local qwen2.5:3b paraphrases through Ollama (synthetic, local).
2. `train.py`: bge-small-en-v1.5 embeddings (the brain's own `Embedder`) → logistic regression (C = 8) → isotonic
   calibration (3-fold). 20 % stratified hold-out + the 150-phrase `test_set.yaml` (never trained; a leak check
   fails the run).
3. Targets: test accuracy ≥ 95 %, out-of-scope recall ≥ 90 % (`passed` in metrics.json). Outputs `confusion.png`,
   `errors.csv`.

At runtime the classifier only short-cuts tools that need no arguments (e.g. `room_status`, `take_photo`) when its
calibrated probability ≥ 0.6; everything else (and `llm`) goes to the LLM with tools.
