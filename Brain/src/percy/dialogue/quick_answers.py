"""Fixed answers that must not depend on how well a small LLM follows the persona prompt.

- Questions about Percy's own body ("do you have tracks?"): a 0.5b model happily says it has no body.
- Medical, legal and financial questions: always point to a qualified person (persona rule), never a dose or a verdict.

Returns (reply, emotion) or None; None means the LLM answers as usual.
"""

from __future__ import annotations

import re

_BODY: list[tuple[str, str, str]] = [
    (r"\b(tracks?|treads?|wheels?)\b", "[nod] Yes, tank tracks! They get me anywhere on the desk, but never off the edge.", "proud"),
    (r"\b(neck|head)\b", "[nod] Yes, a nodding neck: I can look around and up at you.", "happy"),
    (r"\b(camera|eyes?|see)\b", "[nod] Yes, I have a camera to see with, and my eyes are on my little OLED face.", "happy"),
    (r"\b(ears?|microphones?|hear)\b", "[nod] Yes, two microphones, so I can hear you and tell where you are.", "happy"),
    (r"\b(arms?|hands?|legs?)\b", "[shake] No arms or legs, just tracks and a nodding neck. I manage!", "shy"),
    (r"\b(internet|wi-?fi|online)\b", "I run fully offline on the desk, so no internet unless a tool needs it.", "neutral"),
]
_BODY_Q = re.compile(r"^(do|have|can|are) you\b|^you have\b|^have you got\b")

_MEDICAL = re.compile(
    r"\b(paracetamol|ibuprofen|aspirin|medicine|medication|tablets?|pills?|dose|dosage|prescription|antibiotics?|"
    r"symptoms?|diagnos\w*)\b"
)
_LEGAL = re.compile(r"\b(sue|lawsuit|lawyer|legal advice|is it legal|contract dispute)\b")
_MONEY = re.compile(r"\b(invest|investment|stocks?|shares|crypto|bitcoin|mortgage|pension)\b")
_ASKING = re.compile(r"\b(should i|how (much|many)|can i|what should|is it (ok|safe)|which|do i need)\b")


def quick_answer(text: str) -> tuple[str, str] | None:
    """A fixed reply for body questions and advice Percy must not give, or None."""
    t = re.sub(r"\s+", " ", text.lower().strip().rstrip("?.!"))
    if _ASKING.search(t):
        if _MEDICAL.search(t):
            return ("I can't give medical advice. Please check the label, or ask a pharmacist or your doctor.", "thinking")
        if _LEGAL.search(t):
            return ("I'm not able to give legal advice. A qualified professional can help with that.", "thinking")
        if _MONEY.search(t):
            return ("I can't give financial advice. A qualified professional is the one to ask.", "thinking")
    if _BODY_Q.search(t):
        for pat, reply, emotion in _BODY:
            if re.search(pat, t):
                return (reply, emotion)
    return None
