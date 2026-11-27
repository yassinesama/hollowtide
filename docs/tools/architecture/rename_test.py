"""Tests of the commit gate's rename check (health.stale_names). Plain asserts, no git, under a second.

    python3 -I docs/tools/architecture/rename_test.py        (make rename-test)

27 Nov (FTT-335): showing the barracks mage as "Mage" was refused because its id, pyromancer, still holds the old shown name
"Pyromancer": the check read the id in "unit": "pyromancer" and in the row's own key as a stale text. An id is not a text the player
reads; renaming the shown name must not mean renaming the id. A sentence that still says the old name is still refused.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import health  # noqa: E402

MAGE = {"Pyromancer": ("pyromancer", "Mage")}
UNITS = '{"pyromancer": {"displayName": "Mage", "plural": "mages"}}'
BARRACKS = '{"barracks": {"garrison": [{"unit": "pyromancer", "max": 5}]}}'


def test_an_id_that_keeps_the_old_name_is_not_a_stale_text():
    found = health.stale_names(MAGE, {"mage", "mages"}, {"content/units.json": UNITS, "content/buildings.json": BARRACKS})
    assert found == [], found


def test_a_kind_and_id_reference_is_not_a_stale_text():
    counters = '{"nodes": [{"id": "unit:pyromancer"}], "edges": [["unit:pyromancer", "enemy:husk"]]}'
    found = health.stale_names(MAGE, {"mage", "mages"}, {"content/counters.json": counters})
    assert found == [], found


COMBINER = {"Combiner": ("combiner", "Merger")}


def test_an_icon_path_and_a_token_naming_the_id_are_not_stale_texts():
    tutorial = '{"steps": [{"icon": "Buildings/combiner", "text": "Build a {combiner} here."}], "art": "Icons/Buildings/combiner.png"}'
    found = health.stale_names(COMBINER, {"merger"}, {"content/tutorial.json": tutorial})
    assert found == [], found


def test_the_old_name_written_as_a_word_beside_a_reference_is_still_refused():
    tutorial = '{"steps": [{"icon": "Buildings/combiner", "text": "Build a Combiner here."}]}'
    found = health.stale_names(COMBINER, {"merger"}, {"content/tutorial.json": tutorial})
    assert found == ['RENAME combiner is now "Merger", but content/tutorial.json still says "Combiner"'], found


def test_a_sentence_that_keeps_the_old_name_is_still_refused():
    advice = '{"barracks": {"line": "Coal makes a Pyromancer."}}'
    found = health.stale_names(MAGE, {"mage", "mages"}, {"content/advice.json": advice})
    assert found == ['RENAME pyromancer is now "Mage", but content/advice.json still says "Pyromancer"'], found


def test_an_old_word_still_shown_by_another_thing_is_not_stale():
    found = health.stale_names(MAGE, {"mage", "pyromancer"}, {"content/advice.json": '{"a": "A Pyromancer burns."}'})
    assert found == [], found


if __name__ == "__main__":
    bad = 0
    for name, fn in sorted(globals().items()):
        if name.startswith("test_") and callable(fn):
            try:
                fn()
                print(f"ok    {name}")
            except AssertionError as e:
                bad += 1
                print(f"FAIL  {name}: {e}")
    sys.exit(1 if bad else 0)
