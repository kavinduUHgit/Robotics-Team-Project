# PerceptBot D3: one-command workflows. Brain targets run inside Brain/ with uv.
BRAIN := Brain
UV    := uv
PROFILE ?= laptop

.PHONY: help setup ollama models brain brain-dev test lint evals report train-intent train-llm train-vision synth-data demo

help:          ## list targets
	@grep -E '^[a-z-]+:.*##' $(MAKEFILE_LIST) | sed 's/:.*##/ :/'

setup:         ## create the brain venv (Python 3.11) and install dependencies
	cd $(BRAIN) && $(UV) python install 3.11 && $(UV) sync --all-extras

# Ollama keeps its models in the project (git-ignored), not in ~/.ollama. Install once: brew install ollama.
OLLAMA_MODELS ?= $(CURDIR)/$(BRAIN)/models/ollama
ollama:        ## start the local LLM server (models in Brain/models/ollama) and pull the light model
	@mkdir -p "$(OLLAMA_MODELS)"
	@curl -sf http://127.0.0.1:11434/api/version >/dev/null || \
	  (OLLAMA_MODELS="$(OLLAMA_MODELS)" OLLAMA_HOST=127.0.0.1:11434 nohup ollama serve > "$(OLLAMA_MODELS)/serve.log" 2>&1 & sleep 2)
	OLLAMA_HOST=127.0.0.1:11434 ollama pull qwen2.5:0.5b

models:        ## download/pull runtime models (Ollama LLM, vision, voices) into Brain/models
	cd $(BRAIN) && $(UV) run percy models --profile $(PROFILE)

brain:         ## run the brain (PBP server + dashboard)
	cd $(BRAIN) && $(UV) run percy run --profile $(PROFILE)

brain-dev:     ## run the brain with auto-reload and debug logs
	cd $(BRAIN) && $(UV) run percy run --profile $(PROFILE) --dev

# Core = protocol, bus, config, HAL, rule dialogue, memory store, skill registry (spec P14: ≥ 70 %).
CORE_COV := --include='src/percy/bus.py,src/percy/clock.py,src/percy/config.py,src/percy/modules.py,src/percy/protocol/*,src/percy/hal/sim_hal.py,src/percy/dialogue/intents.py,src/percy/dialogue/manager.py,src/percy/memory/store.py,src/percy/skills/registry.py,src/percy/evals/fake_unity.py,src/percy/evals/golden.py'

test:          ## brain unit + contract + integration tests with coverage
	cd $(BRAIN) && $(UV) run pytest -q --cov=percy --cov-report=term-missing
	cd $(BRAIN) && $(UV) run coverage report --fail-under=70 $(CORE_COV)

lint:          ## ruff + mypy
	cd $(BRAIN) && $(UV) run ruff check src tests && $(UV) run ruff format --check src tests && $(UV) run mypy

evals:         ## intent, tool-call, persona and latency evals
	cd $(BRAIN) && $(UV) run python -m percy.evals.run_all

report:        ## collect Unity + brain metrics into docs/RESULTS.md
	cd $(BRAIN) && $(UV) run python -m percy.metrics.report

train-intent:  ## train + evaluate the intent classifier
	cd $(BRAIN) && $(UV) run python -m training.intent.train

train-llm:     ## build data, LoRA-tune, export and evaluate the persona LLM (MLX)
	cd $(BRAIN) && $(UV) run python -m training.llm.pipeline

train-vision:  ## fine-tune and export the desk object detector
	cd $(BRAIN) && $(UV) run python -m training.vision.train

synth-data:    ## (Unity) capture synthetic detector data: menu DeskBuddy/D3/Synthetic Data Capture or F6
	@echo "Run in Unity: DeskBuddy > D3 > Synthetic Data Capture (or press F6 in Play mode)."

demo:          ## start the brain for the viva demo (then press F1 in Unity)
	cd $(BRAIN) && $(UV) run percy run --profile $(PROFILE) --demo
