"""Fast path for the everyday task list: timers, reminders, alarms, to-dos, notes, memory and find-object.

These are the requests a small local LLM (qwen2.5:0.5b) most often routes to the wrong tool ("remind me to call
mum at six" → set_alarm), so the common phrasings are parsed here with rules and the skill is called directly:
instant, offline, deterministic. Anything that doesn't match cleanly returns None and goes on to the trained
classifier and then the LLM, so these rules favour precision over recall.
"""

from __future__ import annotations

import re
from dataclasses import dataclass, field
from typing import Any

_NUM_WORDS = {
    "a": 1, "an": 1, "one": 1, "two": 2, "three": 3, "four": 4, "five": 5, "six": 6, "seven": 7, "eight": 8,
    "nine": 9, "ten": 10, "eleven": 11, "twelve": 12, "fifteen": 15, "twenty": 20, "thirty": 30, "forty": 40,
    "forty five": 45, "forty-five": 45, "sixty": 60, "ninety": 90,
}  # fmt: skip
_NUM = r"(\d+(?:\.\d+)?|" + "|".join(sorted((re.escape(w) for w in _NUM_WORDS), key=len, reverse=True)) + r")"
_UNIT_S = {"second": 1, "sec": 1, "minute": 60, "min": 60, "hour": 3600, "hr": 3600}
_DUR_PART = rf"{_NUM}\s*(seconds?|secs?|minutes?|mins?|hours?|hrs?)"
_DUR = rf"((?:{_DUR_PART})(?:\s*(?:and\s*)?(?:{_DUR_PART}))*|half an hour|an hour and a half)"
_HOUR_WORDS = "|".join(w for w in _NUM_WORDS if _NUM_WORDS[w] <= 12 and w not in ("a", "an"))
_TIME = r"((?:\d{1,2}(?::\d{2})?|" + _HOUR_WORDS + r")(?:\s*(?:am|pm|a\.m\.|p\.m\.))?|noon|midnight)"
_LIST = r"(?:to ?do|todo|task|shopping)?\s*list"


@dataclass
class TaskHit:
    """A parsed request: which tool to call with which arguments."""

    tool: str
    args: dict[str, Any] = field(default_factory=dict)


def _num(s: str) -> float:
    s = s.strip().lower()
    return float(s) if re.fullmatch(r"\d+(?:\.\d+)?", s) else float(_NUM_WORDS.get(s, 0))


def parse_duration(text: str) -> float | None:
    """'5 minutes', 'an hour and 30 minutes', 'half an hour' → seconds; None if there's no duration."""
    t = text.lower()
    if "half an hour" in t:
        return 1800.0
    if "an hour and a half" in t:
        return 5400.0
    total = 0.0
    for n, unit in re.findall(_DUR_PART, t):
        total += _num(n) * _UNIT_S[re.sub(r"s$", "", unit)]
    return total if total > 0 else None


def spoken_time(when: str) -> str:
    """'at six this evening' → 'at 6pm'; 'tomorrow at seven' → 'tomorrow at 7' (what dateparser understands)."""
    w = when.lower().strip()
    w = re.sub(r"\bnoon\b", "12pm", w)
    w = re.sub(r"\bmidnight\b", "12am", w)
    for word, n in sorted(_NUM_WORDS.items(), key=lambda kv: -len(kv[0])):
        if word not in ("a", "an"):
            w = re.sub(rf"\b{re.escape(word)}\b", str(n), w)
    w = re.sub(r"\b(\d+) o'?clock\b", r"\1", w)
    pm = re.search(r"\b(this evening|tonight|this afternoon|in the evening|in the afternoon)\b", w)
    am = re.search(r"\b(this morning|in the morning)\b", w)
    if pm or am:
        w = re.sub(r"\b(this evening|tonight|this afternoon|in the evening|in the afternoon|this morning|in the morning)\b", "", w)
        w = re.sub(r"\b(\d{1,2}(?::\d{2})?)\b(?!\s*(am|pm))", lambda m: m.group(1) + ("pm" if pm else "am"), w, count=1)
    # A bare hour after "at" ("tomorrow at 9") must carry minutes, or dateparser keeps the current time of day.
    w = re.sub(r"\bat (\d{1,2})\b(?![:\d]|\s*(am|pm))", r"at \1:00", w)
    return re.sub(r"\s+", " ", w).strip()


def _third_person(fact: str) -> str:
    f = fact.strip().rstrip(".")
    f = re.sub(r"^(i am|i'm)\b", "the user is", f, flags=re.I)
    f = re.sub(r"^i\b", "the user", f, flags=re.I)
    f = re.sub(r"\bmy\b", "the user's", f, flags=re.I)
    return f


def _clean(s: str) -> str:
    return re.sub(r"\s+", " ", s.strip(" .,!?")).strip()


def match_task(text: str) -> TaskHit | None:
    """Parse an everyday task request, or None (then the classifier / LLM decides)."""
    t = re.sub(r"\s+", " ", text.lower().strip().rstrip("?.!")).strip()
    t = re.sub(r"^(hey percy|percy|please|can you|could you|would you|will you)[, ]+", "", t)
    t = re.sub(r"^(please )", "", t).strip()
    if not t:
        return None

    # ---- timers
    if re.search(r"\b(cancel|stop|delete|kill) (the |my )?(?:(\w+) )?timer\b", t):
        m = re.search(r"\b(?:cancel|stop|delete|kill) (?:the |my )?(\w+) timer\b", t)
        label = m.group(1) if m and m.group(1) not in ("the", "my") else None
        return TaskHit("cancel_timer", {"label": label} if label else {})
    if re.search(r"\b(how (long|much time) (is )?left|what timers|my timers|time left on)\b", t):
        return TaskHit("list_timers")
    if "timer" in t and not t.startswith("remind"):
        secs = parse_duration(t)
        if secs:
            m = re.search(r"\b(?:a |an |the )?([a-z]+) timer\b", t)
            label = m.group(1) if m and m.group(1) not in ("a", "an", "the", "minute", "second", "hour", "set", "start") else "timer"
            if re.fullmatch(r"(minute|second|hour)s?", label):
                label = "timer"
            return TaskHit("set_timer", {"label": label, "seconds": secs})

    # ---- reminders (before alarms: "remind me ... at six" is a reminder, not an alarm)
    if re.search(r"\b(what are my reminders|list (my )?reminders|any reminders)\b", t):
        return TaskHit("list_reminders")
    m = re.match(r"^(?:when i(?:'m| am)? (?:get )?back,? |when i return,? )remind me (?:to |about )?(.+)$", t) or re.match(
        r"^remind me (?:to |about )?(.+?),? when i(?:'m| am)? (?:get )?back$", t
    )
    if m:
        return TaskHit("set_reminder", {"text": _clean(m.group(1)), "on_return": True})
    m = re.match(r"^remind me (in .+?|at .+?|tomorrow.*?|tonight.*?) to (.+)$", t)
    if m:
        return TaskHit("set_reminder", {"text": _clean(m.group(2)), "when": spoken_time(m.group(1))})
    m = re.match(
        r"^remind me (?:to |about )?(.+?)\s+((?:in \d|in an? |in " + _NUM + r"|at |on |tomorrow|tonight|"
        r"this (?:evening|afternoon|morning)|next ).*)$",
        t,
    )
    if m:
        return TaskHit("set_reminder", {"text": _clean(m.group(1)), "when": spoken_time(m.group(2))})

    # ---- alarms
    if re.search(r"\b(cancel|delete|turn off|remove) (the |my )?(\w+ )?alarms?\b", t):
        return TaskHit("cancel_alarm", {})
    if re.search(r"\b(what alarms|list (my )?alarms|any alarms|my alarms)\b", t):
        return TaskHit("list_alarms")
    m = re.search(rf"\b(?:set (?:an |the |a )?alarm (?:for |at )|wake me (?:up )?at |alarm (?:for |at )){_TIME}", t)
    if m:
        rep = "daily" if re.search(r"\b(every day|daily|every morning)\b", t) else "weekdays" if "weekday" in t else "none"
        return TaskHit("set_alarm", {"time": spoken_time(m.group(1)), "repeat": rep})

    # ---- to-do list and notes
    if re.search(rf"\b(what'?s|what is) on (my|the) {_LIST}\b|\b(read|show|tell)( me)? (my|the) {_LIST}\b|^my (tasks|to ?do list)$", t):
        return TaskHit("todo_list")
    m = re.match(rf"^(?:add|put) (.+?) (?:to|on) (?:my|the) {_LIST}$", t)
    if m:
        return TaskHit("todo_add", {"text": _clean(m.group(1))})
    m = re.match(rf"^(?:mark|tick off|cross off|check off) (.+?)(?: as)?(?: done| complete| finished)?(?: on my {_LIST})?$", t)
    if m:
        return TaskHit("todo_done", {"item": _clean(re.sub(r"^task ", "", m.group(1)))})
    m = re.match(r"^(?:take a note|make a note|note down|note that|write down)(?: that)?[:,]? (.+)$", t)
    if m:
        return TaskHit("note_add", {"text": _clean(m.group(1))})

    # ---- memory
    m = re.match(r"^remember (?:that )?(.+)$", t)
    if m and not re.match(r"^(me|this|it)$", m.group(1)):
        return TaskHit("remember", {"fact": _third_person(m.group(1))})
    m = re.match(r"^(?:do you remember|what'?s|what is) my (name|favou?rite \w+|birthday|\w+ name)$", t)
    if m:
        return TaskHit("recall", {"query": f"user's {m.group(1)}"})

    # ---- companion requests (from the skills' own example phrases)
    hit = _companion(t)
    if hit is not None:
        return hit

    # ---- find an object on the desk
    m = re.match(
        r"^(?:look for|find|search for|where'?s|where is|have you seen|can you see|help me find) "
        r"(?:my |the |a |your )?([a-z][a-z ]{1,30})$",
        t,
    )
    if m and m.group(1) not in ("it", "that", "this", "them", "me", "you", "him", "her"):
        return TaskHit("find_object", {"label": _clean(m.group(1))})
    return None


_GAMES = [
    (r"rock,? paper,? scissors", "rps"),
    (r"simon says", "simon"),
    (r"staring (contest|game)", "staring"),
    (r"reaction (game|test)", "reaction"),
    (r"\btrivia\b|\bquiz\b", "trivia"),
    (r"\briddles?\b", "riddles"),
    (r"(twenty|20) questions", "twenty_questions"),
    (r"hide and seek", "hide_seek"),
]
_EMOTIONS = "happy|curious|thinking|surprised|scared|sleepy|sad|annoyed|excited|confused|proud|focused"


def _companion(t: str) -> TaskHit | None:
    """Room, self, weather, photo, music, games, focus, reading and looking: short, common, unambiguous phrasings."""
    if re.search(r"\b(how (warm|cold|hot) is it( in here)?|what'?s the (room )?temperature|is (it|the air) (stuffy|dark|cold|warm)"
                 r"( in here)?|how'?s the air)\b", t):  # fmt: skip
        return TaskHit("room_status")
    if re.search(r"\b(how'?s|how is|what'?s) your battery\b|\bare you charging\b|\bhow hot are you\b|\bbattery level\b", t):
        return TaskHit("robot_status")
    m = re.search(r"\b(what'?s|what is|how'?s) the weather( like)?( (today|tomorrow))?\b|\bwill it rain( (today|tomorrow))?\b", t)
    if m:
        return TaskHit("get_weather", {"when": "tomorrow" if "tomorrow" in t else "today"})
    if re.search(r"\b(take|snap) (a |my |our )?(group )?(picture|photo|selfie|pic)\b|\bselfie time\b|\bsay cheese\b", t):
        return TaskHit("take_photo", {"group": bool(re.search(r"\b(group|all of us|us)\b", t))})
    m = re.match(r"^(?:play|put on) (?:some |a |me )?(music|song|songs|something [a-z ]+|[a-z ]+ music)$", t)
    if m:
        q = m.group(1)
        q = "" if q in ("music", "song", "songs") else re.sub(r"^something | music$", "", q)
        return TaskHit("play_music", {"query": q.strip(), "dance": False})
    if re.search(r"\b(let'?s )?play\b|\bgame\b|\bask me a riddle\b|\bstaring contest\b|\btrivia\b", t):
        for pat, name in _GAMES:
            if re.search(pat, t):
                return TaskHit("play_game", {"name": name})
    if re.search(r"\b(help me focus|start a pomodoro|pomodoro|focus mode|i need to (focus|concentrate))\b", t) and not re.search(
        r"\b(stop|end|done)\b", t
    ):
        mins = parse_duration(t)
        return TaskHit("start_focus", {"minutes": round(mins / 60.0) if mins else 25})
    if re.search(r"\b(stop|end) (the )?focus( mode)?\b|\bi'?m done focusing\b", t):
        return TaskHit("stop_focus")
    if re.search(r"^(read this|what does (this|it) say|can you read (this|it)|read (this|that) (card|page|note|out))", t):
        return TaskHit("read_text")
    if re.search(r"^(what is this|what'?s this|what am i holding|what can you see|what do you see)$", t):
        return TaskHit("describe_view")
    m = re.match(rf"^(?:look|be|act) ({_EMOTIONS})$", t)
    if m:
        return TaskHit("express", {"emotion": m.group(1)})
    return None


def phrase(tool: str, result: str) -> str:
    """Turn a tool's terse result ('ok: tea timer set for 3 minutes') into a short spoken reply."""
    r = result.strip()
    if r.startswith("error"):
        return "Hmm, I couldn't do that: " + r.split(":", 1)[-1].strip() + "."
    if r.startswith("ok:"):
        r = r[3:].strip()
    if tool == "remember":
        return "Got it, I'll remember that."
    if not r:
        return "Done."
    r = r[0].upper() + r[1:]
    return r if r.endswith((".", "!", "?")) else r + "."
