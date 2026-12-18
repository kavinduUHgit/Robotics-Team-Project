# Persona LLM LoRA (spec 18.2)

`make train-llm` runs `pipeline.py` once on an Apple-silicon Mac:
1. `build_data.py`: 1,200 synthetic chats (300 persona/brevity/tags/refusals from `gold.py`, 600 tool calls from the
   real skill schemas, each validated with its pydantic model, 300 multi-turn), 80/10/10 → `data/{train,valid,test}.jsonl`
   in mlx-lm chat format (with `tools`).
2. mlx-lm LoRA on `Qwen/Qwen2.5-1.5B-Instruct`: rank 8, alpha 16 (scale 2), lr 1e-4, batch 4, 800 iterations, prompt
   masking; `loss.png` from the log. `--low-memory` adds gradient checkpointing.
3. Fuse → GGUF f16 (`$LLAMA_CPP_DIR/convert_hf_to_gguf.py`) → Q4_K_M (`llama-quantize`) → `ollama create
   percy-qwen2.5-1.5b` with `Modelfile.template` (Qwen2.5 tool template).
4. `eval_ab.py`: base `qwen2.5:1.5b` vs tuned: tool accuracy on 60 held-out cases (target ≥ 90 % and above base),
   reply length (≤ 28 words), valid tags, qwen2.5:3b persona judge, latency → `REPORT.md`.

If a step's tool is missing the pipeline stops there and says so; the brain keeps the base model (set
`llm.model: percy-qwen2.5-1.5b` in `config/default.yaml` only after the A/B passes).
