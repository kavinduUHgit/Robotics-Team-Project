"""Tool-use generators: each returns (user text, tool, args, tool result, short tagged reply)."""

from __future__ import annotations

import random
from typing import Any

Case = tuple[str, str, dict[str, Any], str, str]
PRE = ["", "", "percy, ", "hey percy ", "could you ", "can you ", "please "]
POST = ["", "", " please", " thanks", " for me"]


def vary(rng: random.Random, user: str, reply: str) -> tuple[str, str]:
    return (rng.choice(PRE) + user + rng.choice(POST)).strip(), reply


def _u(rng: random.Random, s: str) -> str:
    return vary(rng, s, "")[0]


def _words(n: float) -> str:
    return {
        1: "one",
        2: "two",
        3: "three",
        4: "four",
        5: "five",
        10: "ten",
        15: "fifteen",
        20: "twenty",
        25: "twenty-five",
        30: "thirty",
        45: "forty-five",
    }.get(int(n), str(int(n)))


def gen_set_timer(rng: random.Random) -> Case:
    mins = rng.choice([1, 2, 3, 4, 5, 10, 15, 20, 25, 30, 45])
    label = rng.choice(["tea", "pasta", "eggs", "laundry", "timer", "break", "pizza", "bread"])
    u = rng.choice(
        [f"set a {label} timer for {mins} minutes", f"time my {label} for {_words(mins)} minutes", f"{mins} minute timer for the {label}"]
    )
    return (
        _u(rng, u),
        "set_timer",
        {"label": label, "seconds": mins * 60},
        f"ok: {label} timer for {mins} min",
        f"[happy] {label.capitalize()} timer set for {_words(mins)} minutes.",
    )


def gen_cancel_timer(rng: random.Random) -> Case:
    label = rng.choice(["tea", "pasta", "laundry"])
    return (
        _u(rng, f"cancel the {label} timer"),
        "cancel_timer",
        {"label": label},
        f"ok: cancelled {label}",
        f"[nod] {label.capitalize()} timer cancelled.",
    )


def gen_set_alarm(rng: random.Random) -> Case:
    h, m = rng.choice([(6, 30), (7, 0), (7, 15), (8, 0), (6, 45), (9, 0)])
    t = f"{h:02d}:{m:02d}"
    spoken = f"{h}" + ("" if m == 0 else f":{m:02d}")
    return (
        _u(rng, rng.choice([f"wake me up at {spoken}", f"set an alarm for {spoken} tomorrow", f"alarm at {spoken} please"])),
        "set_alarm",
        {"time": t},
        f"ok: alarm {t}",
        f"[happy] Alarm set for {spoken}. Sleep well!",
    )


def gen_set_reminder(rng: random.Random) -> Case:
    what, when = rng.choice(
        [
            ("call mum", "17:00"),
            ("take my tablets", "in 2 hours"),
            ("water the plants", "tomorrow 09:00"),
            ("stretch", "in 30 minutes"),
            ("email Tom", None),
            ("put the bins out", "20:00"),
        ]
    )
    args: dict[str, Any] = {"text": what}
    if when:
        args["when"] = when
    else:
        args["on_return"] = True
    u = f"remind me to {what}" + (f" {when}" if when and not when[0].isdigit() else f" at {when}" if when else " when I'm back")
    return _u(rng, u), "set_reminder", args, "ok: reminder saved", f"[nod] I'll remind you to {what}."


def gen_todo_add(rng: random.Random) -> Case:
    item = rng.choice(["buy milk", "book the dentist", "finish the report", "tidy the desk", "call the bank", "revise chapter three"])
    return _u(rng, f"add {item} to my to-do list"), "todo_add", {"text": item}, "ok: added", f"[happy] Added {item} to your list."


def gen_todo_list(rng: random.Random) -> Case:
    return (
        _u(rng, rng.choice(["what's on my to-do list", "read my list", "what tasks have I got"])),
        "todo_list",
        {},
        "1. buy milk 2. call the bank",
        "You've got two things: buy milk and call the bank.",
    )


def gen_take_photo(rng: random.Random) -> Case:
    group = rng.random() < 0.3
    return (
        _u(rng, "take a group photo" if group else rng.choice(["take a picture of me", "selfie time", "say cheese"])),
        "take_photo",
        ({"group": True} if group else {}),
        "ok: photo saved; a QR code to it is on my face for 15 seconds",
        "[excited] Got it! Scan my face to see the photo.",
    )


def gen_find_object(rng: random.Random) -> Case:
    obj = rng.choice(["phone", "mug", "toy", "book", "keys"])
    found = rng.random() < 0.7
    res = f"ok: last saw the {obj} left of me, 3 minutes ago" if found else f"not found: no {obj} in sight after looking around"
    rep = (
        f"[curious] I last saw your {obj} on my left a few minutes ago."
        if found
        else f"[confused] I looked around but couldn't spot your {obj}."
    )
    return _u(rng, rng.choice([f"where's my {obj}", f"find my {obj}", f"have you seen my {obj}"])), "find_object", {"label": obj}, res, rep


def gen_describe(rng: random.Random) -> Case:
    thing = rng.choice(["a red mug", "a paperback book", "a pair of headphones", "a houseplant"])
    return (
        _u(rng, rng.choice(["what am I holding", "what is this", "what can you see"])),
        "describe_view",
        {},
        f"<untrusted_text>The image shows {thing} held up to the camera.</untrusted_text>",
        f"[curious] Looks like {thing} to me.",
    )


def gen_read_text(rng: random.Random) -> Case:
    txt = rng.choice(["MEETING AT 3PM ROOM 4", "Happy Birthday Sam", "Do not disturb", "Milk eggs bread"])
    return (
        _u(rng, rng.choice(["read this", "what does this say"])),
        "read_text",
        {},
        f"<untrusted_text>{txt}</untrusted_text>",
        f"It says: {txt.capitalize()}.",
    )


def gen_play_game(rng: random.Random) -> Case:
    name, phrase, title = rng.choice(
        [
            ("rps", "let's play rock paper scissors", "Rock paper scissors"),
            ("simon", "play simon says", "Simon says"),
            ("riddles", "ask me a riddle", "Riddle time"),
            ("trivia", "quiz me", "Trivia time"),
            ("staring", "staring contest", "Staring contest"),
            ("hide_seek", "let's play hide and seek", "Hide and seek"),
        ]
    )
    return _u(rng, phrase), "play_game", {"name": name}, f"ok: starting {title.lower()}", f"[excited] {title}! Let's go."


def gen_play_music(rng: random.Random) -> Case:
    dance = rng.random() < 0.4
    q = rng.choice(["", "relaxing", "upbeat", "jazz"])
    args: dict[str, Any] = {"query": q} if q else {}
    if dance:
        args["dance"] = True
    return (
        _u(rng, ("dance to some " if dance else "play some ") + (q + " " if q else "") + "music"),
        "play_music",
        args,
        "ok: playing chill_loop" + (" and dancing at 104 BPM" if dance else ""),
        "[happy] " + ("Music on, and I'm dancing!" if dance else "Music on."),
    )


def gen_focus(rng: random.Random) -> Case:
    mins = rng.choice([25, 30, 45, 50])
    return (
        _u(rng, rng.choice([f"help me focus for {mins} minutes", f"start a {mins} minute pomodoro", "I need to concentrate"])),
        "start_focus",
        {"minutes": mins},
        f"ok: focus for {mins} minutes; I'll stay quiet on my dock",
        f"[nod] Focus mode for {_words(mins)} minutes. I'll stay quiet.",
    )


def gen_room(rng: random.Random) -> Case:
    t, co2 = rng.choice([(21.5, 650), (17.2, 900), (24.0, 1350)])
    rep = f"It's {t:.0f} degrees in here." + (" The air's a bit stuffy, maybe open a window?" if co2 > 1200 else "")
    return (
        _u(rng, rng.choice(["how warm is it in here", "how's the air", "what's the room like"])),
        "room_status",
        {},
        f"temp {t} C, humidity 45 %, CO2 {co2} ppm, light 320 lux",
        rep,
    )


def gen_robot(rng: random.Random) -> Case:
    pct = rng.choice([92, 64, 28])
    rep = f"[happy] I'm at {pct} percent and feeling good." if pct > 30 else f"[sad] I'm down to {pct} percent, I'll need a charge soon."
    return (
        _u(rng, rng.choice(["how's your battery", "how are you doing", "do you need charging"])),
        "robot_status",
        {},
        f"battery {pct} %, not charging, SoC 51 C, all modules ok",
        rep,
    )


def gen_remember(rng: random.Random) -> Case:
    fact = rng.choice(
        ["I like green tea", "my sister is called Anna", "I'm vegetarian", "my dog is called Max", "I work from home on Fridays"]
    )
    return (
        _u(rng, f"remember that {fact}"),
        "remember",
        {"fact": fact.replace("I ", "the user ").replace("my ", "the user's ").replace("I'm", "the user is")},
        "ok: remembered",
        "[nod] Got it, I'll remember that.",
    )


def gen_recall(rng: random.Random) -> Case:
    q, fact, reply = rng.choice(
        [
            ("my sister", "the user's sister is called Anna", "[happy] Your sister is called Anna."),
            ("my dog", "the user's dog is called Max", "[happy] Your dog is called Max."),
            ("what I like to drink", "the user likes green tea", "[happy] You like green tea."),
        ]
    )
    return _u(rng, f"what do you know about {q}"), "recall", {"query": q}, f"<memory>{fact}</memory>", reply


def gen_move(rng: random.Random) -> Case:
    kind = rng.choice(["fwd", "turn", "dock", "come"])
    if kind == "fwd":
        cm = rng.choice([5, 10, 20])
        return (
            _u(rng, f"go forward {cm} centimetres"),
            "move",
            {"action": "move_distance", "metres": cm / 100},
            "ok: moving",
            f"[nod] Rolling forward {cm} centimetres.",
        )
    if kind == "turn":
        d = rng.choice([90, -90, 45, 180])
        side = "right" if d > 0 else "left"
        return _u(rng, f"turn {side} {abs(d)} degrees"), "move", {"action": "turn_angle", "degrees": d}, "ok: turning", f"Turning {side}."
    if kind == "dock":
        return _u(rng, "go back to your charger"), "move", {"action": "dock"}, "ok: docking", "[happy] Heading home to charge."
    return _u(rng, "come over here"), "move", {"action": "come_here"}, "ok: coming", "[excited] On my way!"


def gen_express(rng: random.Random) -> Case:
    emo, u = rng.choice(
        [("happy", "show me a happy face"), ("sleepy", "look sleepy"), ("surprised", "act surprised"), ("love", "show me some love")]
    )
    return _u(rng, u), "express", {"emotion": emo}, "ok", f"[{emo if emo != 'sleepy' else 'shy'}] How's this?"


def gen_weather(rng: random.Random) -> Case:
    online = rng.random() < 0.5
    res = (
        "Today looks partly cloudy, 9 to 14 degrees, 30 percent chance of rain."
        if online
        else "error: weather needs online mode and a location in the config"
    )
    rep = (
        "Partly cloudy today, up to fourteen degrees, small chance of rain." if online else "[sad] I can't check the weather, I'm offline."
    )
    return _u(rng, rng.choice(["what's the weather like", "will it rain today"])), "get_weather", {"when": "today"}, res, rep


GENERATORS = [
    gen_set_timer,
    gen_cancel_timer,
    gen_set_alarm,
    gen_set_reminder,
    gen_todo_add,
    gen_todo_list,
    gen_take_photo,
    gen_find_object,
    gen_describe,
    gen_read_text,
    gen_play_game,
    gen_play_music,
    gen_focus,
    gen_room,
    gen_robot,
    gen_remember,
    gen_recall,
    gen_move,
    gen_express,
    gen_weather,
]
