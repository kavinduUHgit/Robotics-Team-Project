# PerceptBot D3: one-command workflows. Brain targets run inside Brain/ with uv.
BRAIN := Brain
UV    := uv
PROFILE ?= laptop

.PHONY: help setup models brain brain-dev test lint evals report train-intent train-llm train-vision synth-data demo

help:          ## list targets
	@grep -E '^[a-z-]+:.*##' $(MAKEFILE_LIST) | sed 's/:.*##/ :/'

setup:         ## create the brain venv (Python 3.11) and install dependencies
	cd $(BRAIN) && $(UV) python install 3.11 && $(UV) sync --all-extras

models:        ## download/pull runtime models (Ollama LLM, vision, voices) into Brain/models
	cd $(BRAIN) && $(UV) run percy models --profile $(PROFILE)

brain:         ## run the brain (PBP server + dashboard)
	cd $(BRAIN) && $(UV) run percy run --profile $(PROFILE)

brain-dev:     ## run the brain with auto-reload and debug logs
	cd $(BRAIN) && $(UV) run percy run --profile $(PROFILE) --dev

test:          ## brain unit + contract + integration tests with coverage
	cd $(BRAIN) && $(UV) run pytest -q --cov=percy --cov-report=term-missing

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
