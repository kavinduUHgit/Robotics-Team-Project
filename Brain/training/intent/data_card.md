# Data card: percy intents v1

- **Source:** hand-written seeds by the project team (`seeds.yaml`, 600 phrases), template expansion, optional local LLM
  paraphrases. No personal or scraped data.
- **Labels:** 40 intents (20 fast-path commands, 20 skill tools) + `llm` (out of scope). ~2,700 rows (60 per intent, 300 OOS).
- **Language:** British English, casual; typos simulate STT and keyboard errors.
- **Test set:** 150 phrases written separately (`test_set.yaml`), never trained; checked for leakage.
- **Known gaps:** no regional dialect coverage beyond light British phrasing; numbers mostly in words; one speaker style.
- **Licence:** project licence (coursework).
