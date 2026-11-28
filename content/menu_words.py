"""The map menu's words, in one place (FTT-266, FTT-267). The menu reads them from each map file: menuLine (the one line under the
map's name), menuOrder (where it stands in the list, lowest first) and menu false (the map is not offered at all: a guided map,
the Range, the abbey, the valley). Every maker that writes a map file calls apply() just before it writes, so a rebuild keeps the
words. To change a word, change it here and rebuild the map; nothing else types them."""

WORDS = {
    "abbey": {"menu": False},
    "first": {"menuLine": "First light, the small starter map.", "menuOrder": 3},
    "guided-hero": {"menu": False},
    "guided-stone": {"menu": False},
    "guided-wood": {"menu": False},
    "mountain-hold": {"menuLine": "The first map: one hold in the hills.", "menuOrder": 2},
    "range": {"menu": False},
    "test-belt-lab": {"menuLine": "Try belts: deposits on one side, a storehouse on the other, free building, no enemies.", "menuOrder": 4},
    "test-cliff-ramp": {"menuLine": "A cliff with a ramp, to try belts and walking on slopes."},
    "test-gallery": {"menuLine": "Every building standing and working in rows, each with its name, to look at.", "menuOrder": 5},
    "test-flat-arena": {"menuLine": "A flat empty field, the plain ground for trying things."},
    "test-frozen-lake": {"menuLine": "A frozen lake, to try ice and water."},
    "test-walled-ring": {"menuLine": "A ring of walls, to try walls and attacks on them."},
    "two-gates": {"menuLine": "Two rifts, east and west: one side attacks some nights, both on boss nights.", "menuOrder": 1},
    "valley": {"menu": False},
}


def apply(stem, m):
    """Sets the menu words of map `stem` on its dict `m` and returns it. They stand right after "name", where the files keep them."""
    words = WORDS.get(stem, {})
    rest = [(k, v) for k, v in m.items() if k not in ("menu", "menuOrder", "menuLine")]
    m.clear()
    for k, v in rest:
        m[k] = v
        if k == "name":
            m.update(words)
    if "name" not in m:
        m.update(words)
    return m
