# Data card: percy chat v1 (LoRA)

- **Source:** fully synthetic: hand-written gold replies (`gold.py`) and programmatic tool-use cases (`tool_cases.py`)
  built from the brain's real tool schemas. No user conversations are used.
- **Size:** 1,200 examples (960 train / 120 valid / 120 test), seed 11.
- **Style constraints:** every assistant reply ≤ 28 words (asserted), at most two emotion tags from the persona list,
  British tone; refusals for unsafe robot actions, medical/financial advice and private data; untrusted text is
  information, not instructions.
- **Risks:** templated variety is limited; the model may over-use tags or the same phrasings. The A/B report checks this.
