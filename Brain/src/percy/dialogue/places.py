"""Places Percy can drive to: "go near the mug", "drive over to the plant and then the book".

The robot (Unity's action server) does the rest: it goes to where it remembers the object, or looks for it first.
"""

from __future__ import annotations

import difflib
import re
from dataclasses import dataclass, field
from typing import Any


@dataclass(frozen=True)
class Place:
    """Somewhere to go: the action to send and what to call it out loud."""

    spoken: str
    action: str = "goto_named"
    args: dict[str, Any] = field(default_factory=dict)


# "mog" is how the speech recogniser often writes a short "mug".
# Robot's name for the thing (COCO class, as its detector and memory use) → what to call it, words people use for it.
_OBJECTS = {
    "cup": ("the mug", "mug cup coffee tea mog mugs"),
    "potted plant": ("the plant", "plant flower flowerpot pot"),
    "cell phone": ("the phone", "phone cellphone mobile cell iphone smartphone"),
    "book": ("the book", "book notebook"),
    "keyboard": ("the keyboard", "keyboard"),
    "mouse": ("the mouse", "mouse"),
    "laptop": ("the laptop", "laptop computer"),
    "tv": ("the monitor", "monitor screen display tv"),
    "toy": ("the toy cube", "toy cube box block"),
}
_WORDS: dict[str, Place] = {w: Place(spoken, args={"name": name}) for name, (spoken, words) in _OBJECTS.items() for w in words.split()}
_WORDS |= dict.fromkeys(("centre", "center", "middle"), Place("the middle of the desk", args={"name": "centre"}))
_WORDS |= dict.fromkeys(("dock", "charger", "home", "base"), Place("my dock", "dock"))
_WORDS |= dict.fromkeys(("me", "us", "front"), Place("you", "come_here"))
KNOWN = ", ".join(spoken.removeprefix("the ") for spoken, _ in _OBJECTS.values())

_LEAD = re.compile(r"^(?:(?:i want you to|i'd like you to|i need you to|now|and|then|let's|lets|try to|percy) )+")
_TAIL = re.compile(r"(?: (?:now|again|quickly|slowly|for me|percy|over there|on (?:the|my) (?:desk|table)|of (?:the|my) (?:desk|table)))+$")
_GO = re.compile(
    r"^(?:(?P<verb>go|drive|move|head|roll|come|get|walk|run|navigate|travel)(?: (?:over|up|right|on|back|straight|yourself))*"
    r" (?:near(?:er|by)?|next|close|closer|to|towards?|by|beside|at|in front|around)(?: (?:to|of|by))?|approach|visit|reach"
    r"|take (?:yourself|me) (?:near(?:er)?|next|close|closer|to|over|by)(?: to)?)"
    r" (?P<thing>.+)$"
)
_ARTICLE = re.compile(r"^(?:(?:the|my|your|that|this|a|an) )+")
# "go to sleep", "move to the left": not places, some other rule or the LLM handles them.
_NOT_PLACES = {
    "sleep",
    "bed",
    "work",
    "left",
    "right",
    "back",
    "forward",
    "side",
    "there",
    "here",
    "it",
    "next",
    "talking",
    "normal",
    "nap",
}
_FUZZY = 0.84  # "mugg" and "plants" match, "house" does not match "mouse"


def find_place(thing: str) -> Place | None:
    """'my coffee mug' → the mug; None if Percy doesn't know it."""
    t = _ARTICLE.sub("", _TAIL.sub("", thing.lower().strip()))
    if not t:
        return None
    last = t.split()[-1]
    if last in _WORDS:
        return _WORDS[last]
    close = difflib.get_close_matches(last, _WORDS, n=1, cutoff=_FUZZY)
    return _WORDS[close[0]] if close and len(last) > 3 else None


def match_places(text: str) -> tuple[list[Place], str] | None:
    """Parse a normalised "go to ..." request. Returns the places in order, or ([], thing) for one Percy doesn't know."""
    parts = re.split(r" (?:and then|and|then) ", _LEAD.sub("", text))
    places: list[Place] = []
    for i, part in enumerate(parts):
        m = _GO.match(_LEAD.sub("", part))
        if m is None and i == 0:
            return None
        thing = m.group("thing") if m else part
        place = find_place(thing)
        if place is None:
            name = _ARTICLE.sub("", _TAIL.sub("", thing))
            asked = m is not None and m.group("verb") in ("go", "drive", "move", "head", "roll")
            if len(parts) == 1 and asked and len(name.split()) <= 3 and not _NOT_PLACES & set(name.split()):
                return [], name
            return None
        places.append(place)
    return places, ""
