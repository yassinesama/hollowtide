"""19 Nov afternoon (Yassine: "Red is In, blue is Out and yellow is priority"; the start set's overflow junction): one taught rule
for every arrow, in the same words everywhere. Writes the overflow junction's card, the two day 1 advice lines on the abbey
(the arrows rule, the start set's overflow), the Book's "Arrows" entry, and the sawmill steps of the guided game.
What ui draws (shift-ui, 19 Nov): the overflow shows one yellow arrow out of its front while placed, hovered or selected; R turns
it while placing, Edit then R after. Run once: python3 -I content/arrow_words.py"""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))


def edit(name, pairs):
    p = os.path.join(HERE, name)
    s = open(p).read()
    for a, b in pairs:
        assert s.count(a) == 1, (name, a[:60])
        s = s.replace(a, b)
    json.loads(s)
    open(p, "w").write(s)


edit("buildings.json", [
    ('"what": "Belts in on any side. Everything goes out the front; the rest only when the front is full."',
     '"what": "The yellow arrow shows the lane it feeds first. When that lane is full, the rest goes out the other sides (blue). Turn it with R when placing, or Edit then R."'),
])
edit("tutorial.json", [
    ('"text": "Belt wood into the sawmill, on any side but its out side (the blue arrow)."',
     '"text": "Arrows: red goes in, blue comes out. Belt wood into the sawmill at a red arrow."'),
    ('"text": "A junction on the wood belt, then draw to a side of the sawmill without the blue arrow."',
     '"text": "A junction on the wood belt, then draw to a red arrow of the sawmill."'),
    ('"text": "Now belt the planks from the sawmill\'s out side (the blue arrow) to the fire."',
     '"text": "Now belt the planks from the sawmill\'s blue arrow to the fire."'),
])
p = os.path.join(HERE, "advice.json")
s = open(p).read()
rows = [
    {"id": "arrows_rule", "when": "night_coming", "night": 1, "map": "abbey",
     "line": "Arrows: red goes in, blue comes out, yellow is the lane served first.", "icon": "Buildings/belt_overflow"},
    {"id": "start_overflow", "when": "night_coming", "night": 1, "map": "abbey",
     "line": "This overflow junction feeds the tower first: the yellow arrow shows that lane. When the tower is full, the rest goes to your fire. Use one to give any lane priority.",
     "icon": "Buildings/belt_overflow"},
]
end = s.rindex("\n  ]")
s = s[:end] + ",\n" + ",\n".join("    " + json.dumps(r) for r in rows) + s[end:]
json.loads(s)
open(p, "w").write(s)
edit("words.json", [
    ('  "moons": {',
     '  "arrows": {"displayName": "Arrows", "what": "On every building and belt piece: red goes in, blue comes out, yellow is the lane served first."},\n  "moons": {'),
])
print("arrow words written")
