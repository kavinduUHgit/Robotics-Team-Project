"""The thinking layer (spec 14), attached to the DialogueModule.

Flow per utterance: privacy/alarm commands → fast intents (DialogueModule) → intent classifier (no-arg tools,
conf ≥ 0.75) → LLM with the top-6 tools (+ express, remember), streaming sentence by sentence; each sentence's
emotion tags become face/gesture cues timed with that sentence. Conversation: last 6 turns + running summary; a
pending question keeps the context for 20 s. When the LLM is down the robot says so and fast intents keep working.
"""

from __future__ import annotations

import asyncio
import datetime as dt
import json
import re
import secrets
import time
from typing import TYPE_CHECKING, Any

import structlog

from percy.alerts import STOP_WORDS
from percy.dialogue import emotion_tags
from percy.dialogue.intent_clf import IntentClassifier
from percy.dialogue.llm import Llm
from percy.dialogue.persona import system_prompt
from percy.dialogue.quick_answers import quick_answer
from percy.dialogue.task_rules import match_task, phrase
from percy.memory import summariser
from percy.memory.people import People
from percy.memory.store import Store
from percy.memory.vectors import Embedder
from percy.skills.alarms import AlarmsSkill
from percy.skills.faces_skill import FacesSkill
from percy.skills.find_object import FindObjectSkill
from percy.skills.memory_skill import MemorySkill
from percy.skills.photo import PhotoSkill
from percy.skills.registry import Registry
from percy.skills.reminders import ReminderSkill
from percy.skills.robot_control import RobotControlSkill
from percy.skills.status import StatusSkill
from percy.skills.timers import TimersSkill
from percy.skills.todo import TodoSkill
from percy.skills.what_is_this import WhatIsThisSkill

if TYPE_CHECKING:
    from percy.app import Percy
    from percy.dialogue.manager import DialogueModule

_log = structlog.get_logger("llm_layer")
SENT_END = re.compile(r"(.+?[.!?])(\s+|$)", re.S)
MAX_SPOKEN_SENTENCES = 2  # persona: reply in 1-2 short sentences
MAX_TOOL_ROUNDS = 3
PENDING_S = 20.0
QUIET_S = 60.0


class Brain:
    def refresh_classifier(self) -> None:
        """Rebuild the fast tool-intent classifier after skills are added at runtime (companion module)."""
        if self.clf is not None:
            self.clf = IntentClassifier(self.store.emb, list(self.skills.tools.values()), models_dir=self.p.cfg.models_dir)

    def __init__(self, dialogue: DialogueModule, percy: Percy) -> None:
        self.d, self.p = dialogue, percy
        cfg = percy.cfg
        self.store = Store(
            cfg.data_dir / "memory.db", Embedder(cfg.memory.embed_model, cfg.models_dir / "embed", cfg.memory.allow_download)
        )
        percy.store = self.store
        percy.people = People(self.store)
        self.skills = Registry(percy)
        percy.skills = self.skills
        for s in (
            TimersSkill(),
            AlarmsSkill(),
            ReminderSkill(),
            TodoSkill(),
            RobotControlSkill(),
            StatusSkill(),
            MemorySkill(),
            PhotoSkill(),
            FindObjectSkill(),
            WhatIsThisSkill(),
            FacesSkill(),
        ):
            self.skills.add(s)
        self.llm: Llm | None = None
        self.clf: IntentClassifier | None = None
        self.turns: list[dict[str, str]] = []
        self.summary = ""
        self.last_turn = 0.0
        self.session = "c-" + secrets.token_hex(3)
        self._lock = asyncio.Lock()

    async def start(self) -> None:
        p, cfg = self.p, self.p.cfg
        await self.skills.start()
        self.clf = IntentClassifier(self.store.emb, list(self.skills.tools.values()), models_dir=self.p.cfg.models_dir)
        p.modules.set("memory", "available" if self.store.emb.name != "hash" else "degraded", self.store.emb.name)
        if cfg.llm.provider == "ollama":
            lc = cfg.llm
            self.llm = Llm(
                lc.url,
                lc.model,
                [lc.fallback_model, *lc.fallbacks],
                lc.temperature,
                lc.top_p,
                lc.max_tokens,
                lc.keep_alive,
                lc.timeout_s,
                lc.pi_realistic_tok_s or (10.0 if getattr(cfg.audio, "pi_realistic", False) else 0.0),
            )
            asyncio.create_task(self._connect_llm())
        else:
            p.modules.set("llm", "off", "disabled in config")
        asyncio.create_task(self._housekeeping())

    async def _connect_llm(self) -> None:
        assert self.llm is not None
        while True:
            model = await self.llm.connect()
            if model:
                self.p.modules.set("llm", "available" if model.startswith(self.p.cfg.llm.model) else "degraded", model)
                return
            self.p.modules.set("llm", "off", "Ollama not reachable or model not pulled (fast intents still work)")
            await asyncio.sleep(15)

    # ------------------------------------------------------------------ main path
    async def handle(self, text: str, msg: dict[str, Any]) -> None:
        trace = msg.get("trace")
        whisper = bool(msg.get("whisper"))
        async with self._lock:
            self.store.log_turn(self.session, "user", text)
            if await self._commands(text, trace):
                return
            # Body facts and advice Percy must not give: fixed answers, not left to a small model.
            if (qa := quick_answer(text)) is not None:
                self.skills.note(intent="quick answer · rules")
                self.store.log_turn(self.session, "assistant", emotion_tags.strip(qa[0]))
                await self._sentence(qa[0], trace)
                return
            # The everyday task list by rules: a small LLM picks the wrong tool for these too often.
            if (task := match_task(text)) is not None and task.tool in self.skills.tools:
                res = await self.skills.call(task.tool, task.args, route="rules")
                await self._say(phrase(task.tool, res), "neutral" if not res.startswith("error") else "confused", trace)
                return
            if self.clf is not None and (hit := self.clf.classify(text)) is not None:
                res = await self.skills.call(hit.tool, {}, route=f"classifier {hit.confidence:.2f}")
                await self._say(res if not res.startswith("error") else "Hmm, I couldn't do that.", "neutral", trace)
                return
            if self.llm is None or not self.p.modules.ok("llm") and self.p.modules.state("llm") != "degraded":
                await self._say("My thinking module is offline right now, but I can still do simple commands.", "sad", trace)
                return
            await self._converse(text, trace, whisper)

    async def _commands(self, text: str, trace: Any) -> bool:
        t = text.lower()
        if re.search(r"\bsnooze\b", t):
            delay = await self.p.alerts.snooze()
            await self._say(f"Snoozing for {round(delay / 60)} minutes." if delay else "Nothing's ringing.", "sleepy", trace)
            return True
        if STOP_WORDS.search(t) and time.monotonic() - self.p.alerts.last_dismissed < 5:
            await self._say("Okay.", "happy", trace)  # the alert centre dismissed it when it heard this
            return True
        if re.search(r"\bwhat do you (know|remember) about me\b", t):
            facts = self.store.what_do_you_know("user")
            await self._say(
                ("I remember that " + "; ".join(facts[:4]) + ".") if facts else "I don't remember anything about you yet.",
                "thinking",
                trace,
            )
            return True
        if re.search(r"\bforget everything about me\b", t):
            self.store.forget_person("user")
            n = self.store.forget("about:user")
            await self._say("Done. I've forgotten everything about you.", "neutral", trace)
            _log.info("privacy.forget_everything", facts=n)
            return True
        if re.search(r"\bforget my face\b", t):
            for name in self.p.people.names():  # type: ignore[union-attr]
                self.store.forget_person(name, face_only=True)
            await self.p.bus.publish("vision.forget_faces", None)
            await self._say("Okay, I've forgotten your face.", "neutral", trace)
            return True
        return False

    async def _converse(self, text: str, trace: Any, whisper: bool) -> None:
        assert self.llm is not None
        now = time.monotonic()
        if self.turns and now - self.last_turn > PENDING_S * 6:
            self.turns = self.turns[-2:]
        memories = self.store.recall(text, k=5) if self.p.cfg.privacy.memory else []
        sys = system_prompt(self.p, memories, whisper)
        if self.summary:
            sys += "\nEarlier in this conversation: " + self.summary
        messages: list[dict[str, Any]] = [{"role": "system", "content": sys}, *self.turns[-12:], {"role": "user", "content": text}]
        tools = [t.schema() for t in self.skills.select(text)]
        await self.p.hal.face("clip", name="think_loop")
        spoken: list[str] = []
        first = True
        for _ in range(MAX_TOOL_ROUNDS + 1):
            buf, calls = "", []
            try:
                async for ch in self.llm.chat(messages, tools):
                    if ch.text:
                        if first and trace is not None:
                            trace.mark("llm_first_token")
                            first = False
                        buf += ch.text
                        while (m := SENT_END.match(buf)) is not None:
                            sentence, buf = m.group(1).strip(), buf[m.end() :]
                            # The persona allows 1-2 sentences (they're spoken); small models run on, so cap it here.
                            if sum(1 for x in spoken if x) < MAX_SPOKEN_SENTENCES:
                                spoken.append(await self._sentence(sentence, trace))
                    calls.extend(ch.tool_calls)
            except Exception as e:
                _log.warning("llm.failed", error=str(e)[:160])
                await self._say("Sorry, my thoughts got tangled. Try again?", "confused", trace)
                return
            if buf.strip() and sum(1 for x in spoken if x) < MAX_SPOKEN_SENTENCES:
                spoken.append(await self._sentence(buf.strip(), trace))
            if not calls:
                break
            messages.append({"role": "assistant", "content": "", "tool_calls": calls})
            for c in calls:
                fn = c.get("function", {})
                args = fn.get("arguments") or {}
                if isinstance(args, str):
                    try:
                        args = json.loads(args)
                    except json.JSONDecodeError:
                        args = {}
                result = await self.skills.call(fn.get("name", ""), args)
                if trace is not None:
                    trace.mark("action_started")
                messages.append({"role": "tool", "content": result, "tool_name": fn.get("name", "")})
            tools = [t.schema() for t in self.skills.select(text)]
        reply = " ".join(s for s in spoken if s)
        self.turns += [{"role": "user", "content": text}, {"role": "assistant", "content": reply or "(did it)"}]
        self.turns = self.turns[-12:]
        self.last_turn = time.monotonic()
        self.store.log_turn(self.session, "assistant", reply)
        if not spoken and trace is not None:
            await self.p.bus.publish("dialogue.done", {"trace": trace})

    async def _sentence(self, sentence: str, trace: Any) -> str:
        cue = emotion_tags.parse(sentence)
        if not cue.text:
            if cue.emotion:
                await self.p.hal.face("emotion", name=cue.emotion, intensity=0.8, duration_s=2.5)
            return ""
        gesture = cue.gesture or emotion_tags.yes_no(cue.text)
        await self.p.bus.publish(
            "dialogue.reply", {"text": cue.text, "emotion": cue.emotion or "neutral", "gesture": gesture, "trace": trace}
        )
        return cue.text

    async def _say(self, text: str, emotion: str, trace: Any) -> None:
        self.store.log_turn(self.session, "assistant", text)
        await self.p.bus.publish("dialogue.reply", {"text": text, "emotion": emotion, "trace": trace})

    # ------------------------------------------------------------------ housekeeping
    async def _housekeeping(self) -> None:
        last_night = None
        while True:
            await asyncio.sleep(10)
            if self.turns and time.monotonic() - self.last_turn > QUIET_S and self.llm is not None and self.p.modules.ok("llm"):
                turns, self.turns = self.turns, []
                if self.p.cfg.privacy.memory:
                    try:
                        await summariser.extract_facts(self.llm, self.store, turns)
                    except Exception as e:
                        _log.warning("facts.failed", error=str(e)[:100])
                self.session = "c-" + secrets.token_hex(3)
            now = dt.datetime.now()
            if now.hour == 3 and last_night != now.date():
                last_night = now.date()
                try:
                    await summariser.nightly(self.llm if self.p.modules.ok("llm") else None, self.store)
                except Exception as e:
                    _log.warning("nightly.failed", error=str(e)[:100])


async def attach(dialogue: DialogueModule, percy: Percy) -> None:
    brain = Brain(dialogue, percy)
    await brain.start()
    dialogue.slow_path = brain.handle
    percy.brain = brain
