"""The gallery map (card FTT-419): one map with every building of the rules standing and labelled, no enemies, no fog.

Run: python3 -I content/tests/test_gallery_map.py

The map is made from content/buildings.json by content/test_maps.py, so a new building row appears on it by itself. This test fails when
a row of the rules has no place on the map file, or when the file on disk is not what the maker writes from the rules now.
"""
import importlib.util
import json
import os
import unittest

CONTENT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MAP = os.path.join(CONTENT, "maps", "test-gallery.json")
# Things that are not a building a player places: the wall row (walls are drawn as segments) and the core, which every map has.
NOT_PLACED = {"walls", "hearthfire"}


def load(path, name):
    spec = importlib.util.spec_from_file_location(name, path)
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


def rules():
    return json.load(open(os.path.join(CONTENT, "buildings.json")))


def gallery():
    return json.load(open(MAP))


def standing(m):
    kinds = {b["kind"] for b in m.get("prebuilt", {}).get("buildings", [])}
    kinds |= {w["kind"] for w in m.get("prebuilt", {}).get("walls", [])}
    kinds |= {"belt"} if m.get("prebuilt", {}).get("belts") else set()
    # The four that are not a building on flat ground stand on their own ground: a trap row, a pond, a cliff step, a crossing belt.
    pre = m.get("prebuilt", {})
    feature = {"trap row": bool(pre.get("traps")), "pond": bool(m.get("water")), "cliff step": bool(m.get("plateaus")), "crossing belt": len(pre.get("belts", [])) > 1}
    return kinds | {g["kind"] for g in m.get("gallery", []) if feature.get(g.get("ground"))}


class Gallery(unittest.TestCase):
    def test_every_building_of_the_rules_stands_on_the_map(self):
        # A building whose group is "hidden" is off the build menu (FTT-431, fishing off for now) and the maker leaves it out too.
        missing = sorted(k for k, v in rules().items() if isinstance(v, dict) and k not in NOT_PLACED and v.get("group") != "hidden" and k not in standing(gallery()))
        self.assertEqual(missing, [], f"on the rules, not on the gallery map: {missing}")

    def test_every_standing_thing_has_its_name_label(self):
        m = gallery()
        labels = {g["kind"]: g.get("label") for g in m["gallery"]}
        words = {k: v.get("displayName") for k, v in rules().items() if isinstance(v, dict)}
        for kind, label in labels.items():
            self.assertEqual(label, words.get(kind) or kind, kind)

    def test_no_enemies_no_fog_no_night(self):
        m = gallery()
        self.assertEqual(m["rifts"], [])
        self.assertTrue(m["dayOnly"])
        self.assertGreaterEqual(m["startRevealRadius"], max(m["width"], m["height"]))

    def test_the_file_is_what_the_maker_writes_from_the_rules(self):
        made = load(os.path.join(CONTENT, "test_maps.py"), "test_maps").MAPS["test-gallery"]()
        want = load(os.path.join(CONTENT, "menu_words.py"), "menu_words").apply("test-gallery", made)
        self.assertEqual(gallery(), json.loads(json.dumps(want)))

    def test_each_belt_fed_building_has_a_belt_into_it(self):
        m = gallery()
        belts = m["prebuilt"]["belts"]
        self.assertTrue(belts, "no belts on the gallery map")
        for g in m["gallery"]:
            if rules()[g["kind"]].get("kind") == "refiner":
                self.assertTrue(any(any(abs(p[0] - g["pos"][0]) < 3 and abs(p[1] - g["pos"][1]) < 3 for p in line) for line in belts), g["kind"])


if __name__ == "__main__":
    unittest.main()
