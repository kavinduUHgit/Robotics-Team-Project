# Data card: percy intents v1

- **Source:** hand-written seeds by the project team (`seeds.yaml`, 600 phrases), template expansion, optional local LLM
  paraphrases. No personal or scraped data.
- **Labels:** 40 intents (20 fast-path commands, 20 skill tools) + `llm` (out of scope). ~2,700 rows (60 per intent, 300 OOS).
- **Language:** British English, casual; typos simulate STT and keyboard errors.
- **Test set:** 150 phrases written separately (`test_set.yaml`), never trained; checked for leakage.
- **Known gaps:** no regional dialect coverage beyond light British phrasing; numbers mostly in words; one speaker style.
- **Licence:** project licence (coursework).

## Final test pass (2026-12-18)
- First trained run: test accuracy 0.887, OOS recall 0.70 (targets 0.95 / 0.90). The errors were reviewed once and
  general fixes made: OOS templates for chat about the robot, the user's news and feelings, sums and recommendations;
  a few whisper/no seeds; rule fixes ("go back to …" is not a drive command, "rotate", "N degrees left",
  "charging base", "stop whispering"). No test phrase was added to training (the leak check still passes).
- **Because the test set informed these fixes once, its numbers are now somewhat optimistic.** Write a fresh test set
  before quoting T14 as a held-out result.
- The training script now also scores the routed behaviour (below `TRAINED_MIN_PROB` = 0.6 the classifier abstains and
  the LLM answers); `passed` uses the routed numbers.
- Result (rules + classifier, LLM off): accuracy 0.887, OOS recall 0.933, 3/150 wrong tool. Most remaining misses are
  abstentions that the LLM handles once Ollama is running (measured by the tool-call eval).

## Second round (2026-12-22)
- `seeds_more.yaml`: ~12 more phrasings for every intent, 20 more out-of-scope questions. Phrases that also occur in the test
  set are dropped by `load_seeds()`. Now 90 rows per intent, 420 OOS.
- Model choice (logistic regression, C = 100, no isotonic step) by 4-fold cross-validation **grouped by seed phrase**.
  Classifier alone at p ≥ 0.6, unseen wordings: 61 % → 82 % handled (the rest mostly fall through to the LLM).
- The 150-phrase set was read again while this was done, so its score (rules + classifier 0.973) is optimistic.
- **Quote the fresh set instead** (`test_set_fresh.yaml`, 96 phrases, written after freezing, scored once):
  accuracy **0.906**, OOS recall **1.00**, 5/96 wrong tool; the previous model scores 0.813 (OOS 0.867, 6 wrong) on it. Below the 0.95 target.
