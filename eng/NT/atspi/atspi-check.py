# Copyright (c) Ice Tea Group LLC.
# Licensed under the MIT license.
#
# Reads and drives samples/HelloMauiNt through libatspi (pyatspi), as Orca does: the tree, roles, names, states and
# extents, actions, text and its editing, values, focus, and the events each of them produces.
# Run by eng/NT/atspi/atspi-e2e.sh. Usage: atspi-check.py <application name>
import sys
import time

import pyatspi
from gi.repository import GLib

app_name = sys.argv[1]
failures = []
events = []


def check(condition, message):
    print(("ok   " if condition else "FAIL ") + message, flush=True)
    if not condition:
        failures.append(message)


def on_event(event):
    events.append((str(event.type), event.detail1, event.any_data, event.source.name if event.source else ""))


def pump(until, seconds=5.0):
    """Handles events until the condition holds (true) or the time is over (false)."""
    end = time.time() + seconds
    context = GLib.MainContext.default()
    while time.time() < end:
        while context.pending():
            context.iteration(False)
        if until():
            return True
        time.sleep(0.02)
    return False


def saw(kind, detail=None, source=None):
    return lambda: any(e[0].startswith(kind) and detail in (None, e[1]) and source in (None, e[3]) for e in events)


def has(node, state):
    return node.getState().contains(state)


def value_of(node):
    node.clear_cache()
    return node.queryValue().currentValue


for kind in ("object:state-changed", "object:text-changed", "object:text-caret-moved", "object:property-change",
             "object:children-changed", "window"):
    pyatspi.Registry.registerEventListener(on_event, kind)


def find_app():
    return next((a for a in pyatspi.Registry.getDesktop(0) if a is not None and a.name == app_name and a.childCount > 0), None)


check(pump(lambda: find_app() is not None, 30), f"application '{app_name}' on the desktop")
app = find_app()
if app is None:
    sys.exit(1)

nodes = []


def walk(node, depth):
    states = " ".join(sorted(pyatspi.stateToString(s) for s in node.getState().getStates()
                             if s not in (pyatspi.STATE_ENABLED, pyatspi.STATE_SENSITIVE, pyatspi.STATE_VISIBLE, pyatspi.STATE_SHOWING)))
    print(f"{'  ' * depth}{node.getRoleName()} {node.name!r} [{states}]")
    nodes.append(node)
    for child in node:
        check(child.parent == node, "parent of " + child.name) if child.parent != node else None
        walk(child, depth + 1)


walk(app, 0)


def find(role, name=None):
    node = next((n for n in nodes if n.getRoleName() == role and name in (None, n.name)), None)
    check(node is not None, f"{role} {name or ''}")
    if node is None:
        print("RESULT: FAIL")
        sys.exit(1)
    return node


frame = find("frame", "Hello, MAUI NT")
check(app.getRoleName() == "application" and app.toolkitName == "MAUI NT", "application of MAUI NT")
check(has(frame, pyatspi.STATE_ACTIVE), "the window is active")

button = find("push button", "Greet")
inner, outer = (n.queryComponent().getExtents(pyatspi.DESKTOP_COORDS) for n in (button, frame))
check(inner.width > 10 and inner.height > 10 and outer.x <= inner.x and inner.x + inner.width <= outer.x + outer.width
      and outer.y <= inner.y and inner.y + inner.height <= outer.y + outer.height, f"button {inner} inside window {outer}")
hit = frame.queryComponent().getAccessibleAtPoint(inner.x + 5, inner.y + 5, pyatspi.DESKTOP_COORDS)
check(hit == button, f"the button is found at its position ({hit.name if hit else None})")

# Text: read, focus, replace, insert (offsets count characters, not UTF-16 units), select, delete.
entry = find("entry")
text = entry.queryText()
check(text.getText(0, -1) == "Luca", "entry text")
check(entry.queryComponent().grabFocus() and pump(saw("object:state-changed:focused", 1, entry.name)), "focus and its event")
check(has(entry, pyatspi.STATE_FOCUSED) and has(entry, pyatspi.STATE_EDITABLE), "entry focused and editable")
entry.queryEditableText().setTextContents("Zoë 😀 Smith")
check(pump(saw("object:text-changed:insert")), "text-changed event")
check(text.getText(0, -1) == "Zoë 😀 Smith" and text.characterCount == 11, f"entry text replaced ({text.characterCount} characters)")
entry.queryEditableText().insertText(6, "J. ", 3)
check(pump(lambda: text.getText(0, -1) == "Zoë 😀 J. Smith"), f"text inserted after an emoji ({text.getText(0, -1)})")
check(pump(lambda: text.caretOffset == 9), f"caret after the inserted text ({text.caretOffset})")
word = text.getStringAtOffset(10, pyatspi.TEXT_GRANULARITY_WORD) if hasattr(text, "getStringAtOffset") else text.getTextAtOffset(10, pyatspi.TEXT_BOUNDARY_WORD_START)
check("Smith" in str(word) and "J." not in str(word), f"word at an offset {word}")
first, last = text.getCharacterExtents(0, pyatspi.DESKTOP_COORDS), text.getCharacterExtents(13, pyatspi.DESKTOP_COORDS)
check(0 < first[2] < 40 and first[0] < last[0], f"character extents {tuple(first)} {tuple(last)}")
check(text.setSelection(0, 0, 4) and pump(lambda: text.getNSelections() == 1), "selection set")
check(tuple(text.getSelection(0)) == (0, 4), f"selection {tuple(text.getSelection(0))}")
entry.queryEditableText().deleteText(3, 8)
check(pump(lambda: text.getText(0, -1) == "Zoë Smith"), f"text deleted ({text.getText(0, -1)})")

# Actions: the application answers them as it does a click.
check(button.queryAction().getName(0) == "click" and button.queryAction().doAction(0), "click")
check(pump(lambda: any(n.name.startswith("Hello, Zoë Smith! Volume 65") for n in nodes)), "the click changed the page")
check(pump(saw("object:property-change:accessible-name", source="Hello, Zoë Smith! Volume 65.")), "accessible-name event")

switch = find("toggle button")
check(has(switch, pyatspi.STATE_CHECKED), "the switch is on")
switch.queryAction().doAction(0)
check(pump(saw("object:state-changed:checked", 0)) and pump(lambda: not has(switch, pyatspi.STATE_CHECKED)), "the switch turned off, with its event")

team, pro = find("radio button", "Team"), find("radio button", "Pro")
check(has(pro, pyatspi.STATE_CHECKED) and not has(team, pyatspi.STATE_CHECKED), "radio button Pro is checked")
team.queryAction().doAction(0)
check(pump(lambda: has(team, pyatspi.STATE_CHECKED) and not has(pro, pyatspi.STATE_CHECKED)), "radio button Team takes over")
attributes = dict(a.split(":", 1) for a in team.getAttributes())
check((attributes.get("posinset"), attributes.get("setsize")) == ("3", "3"), "Team is 3 of 3")

slider, progress = find("slider"), find("progress bar")
check(value_of(slider) == 65 and slider.queryValue().maximumValue == 100, "slider value")
slider.queryValue().currentValue = 20
check(pump(lambda: value_of(slider) == 20), f"slider set ({value_of(slider)})")
check(pump(lambda: abs(value_of(progress) - 0.2) < 0.001), f"the bound progress bar follows ({value_of(progress)})")

print("RESULT:", "PASS" if not failures else f"FAIL ({len(failures)}): " + "; ".join(failures))
sys.exit(1 if failures else 0)
