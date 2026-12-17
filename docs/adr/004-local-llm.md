# ADR 004: Local LLM: Qwen2.5-1.5B-Instruct via Ollama, with Pi-realistic throttling

**Status:** accepted (P0)

## Context
Percy must chat and call tools offline, first on a laptop (this one: Apple M1, 8 GB, shared with
Unity) and later on a Raspberry Pi 5, where 1–1.5 B models at Q4 run at about 10 tokens/s.

## Decision
Ollama serves `qwen2.5:1.5b` (native tool calling) on localhost. Alternatives in config:
`llama3.2:1b`, `qwen2.5:3b` (laptop profile) and the LoRA-tuned `percy-qwen2.5-1.5b`. Most commands never
reach the LLM: a fast intent path (rules + a small classifier) handles them first. The
`pi_realistic` profile caps the token stream at 10 tok/s and adds Pi-5 STT latency so demos show honest
robot timing. Tools exposed per call are routed by embedding similarity (top 6 + `express` + `remember`).

## Consequences
- No cloud, no keys, privacy by default; quality is limited by a 1.5 B model, so prompts are short,
  tools few, and replies capped at 160 tokens.
- On 8 GB the LLM (≈1.1 GB) shares memory with Unity; `laptop_low` keeps everything small.
