"""Fast-path intents (spec 13/14): instant, rule-based understanding of common commands (no LLM needed).

Each match gives robot actions and a short reply. Anything not matched goes to the LLM (P9) or a fallback.
Patterns are deliberately forgiving of STT noise ("percy" prefix, fillers, punctuation).
"""

from __future__ import annotations

import re
from dataclasses import dataclass, field
from typing import Any

from percy.dialogue.places import KNOWN, match_places

_WORDS = {
    "one": 1,
    "two": 2,
    "three": 3,
    "four": 4,
    "five": 5,
    "ten": 10,
    "twenty": 20,
    "thirty": 30,
    "forty": 40,
    "forty five": 45,
    "fifty": 50,
    "sixty": 60,
    "ninety": 90,
    "a hundred": 100,
    "hundred": 100,
    "a": 1,
    "an": 1,
}


@dataclass
class Action:
    type: str
    args: dict[str, Any] = field(default_factory=dict)
    priority: int = 70


@dataclass
class Intent:
    name: str
    confidence: float = 1.0
    slots: dict[str, Any] = field(default_factory=dict)
    actions: list[Action] = field(default_factory=list)
    reply: str = ""
    emotion: str = "neutral"
    face: dict[str, Any] | None = None  # face op for the robot (clip, mode...)
    trip: list[str] = field(default_factory=list)  # go_to: spoken names, one per action; run one after the other
    control: str | None = None  # voice control (mute, whisper_on, whisper_off, cancel)


def normalise(text: str) -> str:
    t = text.lower().strip()
    t = re.sub(r"[^\w\s'°]", " ", t)
    t = re.sub(r"^(hey |ok |okay )?(percy|percie|percey|pursey)\b,?", "", t).strip()
    t = re.sub(r"\b(please|can you|could you|would you|will you|um+|uh+|just)\b", " ", t)
    return re.sub(r"\s+", " ", t).strip()


def number(s: str | None, default: float) -> float:
    if not s:
        return default
    s = s.strip()
    try:
        return float(s)
    except ValueError:
        return float(_WORDS.get(s, default))


NUM = r"(\d+(?:\.\d+)?|one|two|three|four|five|ten|twenty|thirty|forty five|forty|fifty|sixty|ninety|a hundred|hundred|a|an)"


def match(text: str) -> Intent | None:
    t = normalise(text)
    if not t:
        return None

    def has(*pats: str) -> bool:
        return any(re.search(p, t) for p in pats)

    if has(r"^(stop|halt|freeze|wait|stay)( (it|that|now|moving|there))?$", r"\bstop (moving|driving|everything)\b"):
        return Intent("stop", actions=[Action("stop", priority=90)], reply="Stopping.", control="cancel")
    if has(r"\bstop listening\b", r"\b(mute|go deaf)\b"):
        return Intent("mute", reply="Okay, I'll stop listening.", control="mute")
    # whisper_off first: "stop whispering" / "no need to whisper" mention whispering too.
    if has(
        r"\bspeak (normally|up|louder)\b",
        r"\bnormal (speaking )?voice\b",
        r"\b(stop|quit|no more|no need to|don't have to) whisper(ing)?\b",
        r"\b(speak|speaking|talk|talking) normally\b",
    ):
        return Intent("whisper_off", reply="Back to my normal voice.", control="whisper_off")
    if has(r"\bspeak (quietly|softly)\b", r"\bwhisper\b", r"\bquiet mode\b"):
        return Intent("whisper_on", reply="I'll keep my voice down.", control="whisper_on")
    # Before "dock": "get off the dock" contains the word dock.
    if has(
        r"\b(get|come|drive|roll) (off|out of) (the|your) (dock|charger|base|charging (base|station|dock))\b",
        r"\bundock\b",
        r"\bleave (the|your) (dock|charger)\b",
    ):
        return Intent("undock", actions=[Action("undock")], reply="Off we go.")
    # Before "dock" and "come_here": "come over to the mug" and "go to the dock and then the plant" name a place.
    if (go := match_places(t)) is not None:
        places, unknown = go
        if unknown:
            return Intent(
                "go_to_unknown", slots={"place": unknown}, reply=f"I don't know the {unknown}. I can go to: {KNOWN}.", emotion="confused"
            )
        if any(p.action == "goto_named" for p in places):
            names = [p.spoken for p in places]
            return Intent(
                "go_to",
                slots={"places": names},
                actions=[Action(p.action, dict(p.args)) for p in places],
                trip=names,
                reply=f"Going to {', then '.join(names)}.",
                emotion="happy",
            )
        if len(places) == 1 and places[0].action == "come_here":
            return Intent("come_here", actions=[Action("come_here")], reply="Coming!", emotion="happy")
    if has(r"\b(go|get) (home|back to (your|the) (dock|charger|base))\b", r"\b(dock|charge yourself|go charge|recharge)\b"):
        return Intent("dock", actions=[Action("dock")], reply="Heading home to charge.", face={"op": "clip", "name": "going_home"})
    if has(r"\bcome (here|over|to me)\b"):
        return Intent("come_here", actions=[Action("come_here")], reply="Coming!", emotion="happy")
    if m := re.search(rf"\b(?:turn|rotate) (left|right|around)(?: {NUM} degrees?)?", t):
        deg = 180.0 if m.group(1) == "around" else number(m.group(2), 90.0)
        sign = 1.0 if m.group(1) == "right" else -1.0 if m.group(1) == "left" else 1.0
        return Intent("turn", slots={"degrees": sign * deg}, actions=[Action("turn_angle", {"degrees": sign * deg})], reply="")
    if m := re.search(rf"\b(?:turn|rotate) {NUM} degrees? (?:to the )?(left|right)\b", t):
        deg = number(m.group(1), 90.0) * (1.0 if m.group(2) == "right" else -1.0)
        return Intent("turn", slots={"degrees": deg}, actions=[Action("turn_angle", {"degrees": deg})], reply="")
    if has(r"\b(spin|do a spin|twirl)\b"):
        return Intent("spin", actions=[Action("spin", {"degrees": 360})], reply="Wheee!", emotion="excited")
    # "back" but not "go back to ..." (to sleep, to talking normally): that's not a drive command.
    move_re = rf"\b(go|move|drive) (forward|ahead|back(?!\s+to\b)|backwards?)(?: {NUM} (cm|centimet(?:er|re)s?|mm|m|met(?:er|re)s?))?"
    if m := re.search(move_re, t):
        dist = number(m.group(3), 10.0)
        unit = m.group(4) or "cm"
        metres = dist / 100.0 if unit.startswith("c") else dist / 1000.0 if unit == "mm" else dist
        metres = min(metres, 0.5) * (-1.0 if m.group(2).startswith("back") else 1.0)
        return Intent("move", slots={"metres": metres}, actions=[Action("move_distance", {"metres": metres})])
    if has(r"\blook at me\b", r"\bover here\b", r"\bfollow (me|my face)\b"):
        return Intent("look_at_me", actions=[Action("track_face", {"seconds": 10}, priority=60)], reply="", emotion="happy")
    if has(r"\bdance\b", r"\bboogie\b"):
        return Intent("dance", actions=[Action("play_clip", {"name": "dance_short"}, priority=60)], reply="Let's dance!", emotion="excited")
    if has(r"\bexplore\b", r"\blook around\b", r"\bwander\b"):
        return Intent("explore", actions=[Action("explore", priority=60)], reply="Exploring!", emotion="curious")
    if has(r"\bwhat time\b", r"\bthe time\b", r"\bshow (me )?the clock\b"):
        return Intent("time", reply="__time__", face={"op": "mode", "mode": "clock"})
    if has(r"^(hi|hello|hey|hiya|good (morning|afternoon|evening))\b"):
        return Intent("greet", reply="Hello!", emotion="happy", face={"op": "clip", "name": "greet_hello"})
    if has(r"\b(thank you|thanks|good (robot|boy|girl|job))\b"):
        return Intent("thanks", reply="You're welcome!", emotion="happy", face={"op": "clip", "name": "love"})
    if has(r"\b(go to sleep|take a nap|sleep)\b"):
        return Intent("sleep", reply="Goodnight.", face={"op": "clip", "name": "falling_asleep"})
    if has(r"\b(wake up|good morning)\b"):
        return Intent("wake", reply="I'm up!", face={"op": "clip", "name": "waking_up"})
    if has(r"^(yes|yeah|yep|sure)$"):
        return Intent("yes", face={"op": "clip", "name": "answer_yes"})
    if has(r"^(no|nope|nah)$"):
        return Intent("no", face={"op": "clip", "name": "answer_no"})
    return None
