"""Emotion tags (F3/F4): strip `[happy] [nod] ...` from LLM text and turn them into face/gesture cues per sentence.

At most two tags per sentence are honoured; unknown tags are removed. Nothing in brackets is ever spoken.
"""

from __future__ import annotations

import re
from dataclasses import dataclass, field

FACE_TAGS = {
    "happy",
    "sad",
    "surprised",
    "curious",
    "thinking",
    "excited",
    "confused",
    "proud",
    "love",
    "shy",
    "scared",
    "annoyed",
    "sleepy",
    "bored",
    "neutral",
    "determined",
    "focused",
}
GESTURE_TAGS = {"nod": "nod_yes", "shake": "shake_no", "think": "thinking", "bow": "bow"}
TAG = re.compile(r"\[([a-zA-Z_ ]{2,20})\]|\*([a-zA-Z_ ]{2,20})\*")


@dataclass
class Cue:
    text: str
    emotion: str | None = None
    gesture: str | None = None
    tags: list[str] = field(default_factory=list)


def parse(sentence: str) -> Cue:
    tags = [(a or b).strip().lower() for a, b in TAG.findall(sentence)]
    text = re.sub(r"\s{2,}", " ", TAG.sub("", sentence)).strip()
    text = re.sub(r"^[,;:\-\s]+", "", text)
    cue = Cue(text=text, tags=tags[:2])
    for t in cue.tags:
        if t in GESTURE_TAGS and cue.gesture is None:
            g = GESTURE_TAGS[t]
            if g == "thinking":
                cue.emotion = cue.emotion or "thinking"
            else:
                cue.gesture = g
        elif t in FACE_TAGS and cue.emotion is None:
            cue.emotion = t
    return cue


def strip(text: str) -> str:
    return re.sub(r"\s{2,}", " ", TAG.sub("", text)).strip()


def yes_no(text: str) -> str | None:
    """Is this answer a yes or a no (for automatic nod/shake when the model forgot the tag)?"""
    t = strip(text).lower()
    if re.match(r"^(yes|yep|yeah|sure|of course|absolutely|definitely|i do|i can|i am)\b", t):
        return "nod_yes"
    if re.match(r"^(no|nope|nah|not really|i don't|i can't|i'm not)\b", t):
        return "shake_no"
    return None
