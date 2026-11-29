"""Tests of the belt door rule (things_check.belt_ports). Plain asserts, no git, under a second.

    python3 -I docs/tools/architecture/belt_ports_test.py        (make belt-ports-test)

29 Nov (FTT-503, his answer to FTT-500 "one door per good"): a maker may have one entry side per input good its recipes take, never
its exit side, the exit straight across from one entry. One door for two goods had a full belt of one starve the other.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import things_check  # noqa: E402

FORGE = {"kind": "refiner", "out": "south", "tiles": 1, "depth": 2,
         "recipes": [{"in": {"iron_ore": 1, "coal": 1}, "out": {"iron": 1}}]}
ARROWS = {"kind": "refiner", "out": "south", "tiles": 1, "depth": 2,
          "recipes": [{"in": {"wood": 3, "stone": 1}}, {"in": {"wood": 3, "iron": 1}}, {"in": {"wood": 3, "coal": 1}}]}


def ports(row, **change):
    return things_check.belt_ports("buildings", "x", dict(row, **change), None, None)


def test_one_entry_still_passes():
    assert ports(FORGE, **{"in": "north"})[0] is True


def test_two_goods_take_two_doors():
    ok, why = ports(FORGE, **{"in": ["north", "east"]})
    assert ok is True, why


def test_more_doors_than_goods_is_refused():
    ok, why = ports(FORGE, **{"in": ["north", "east", "west"]})
    assert ok is False and "per input good" in why, why


def test_four_goods_take_three_doors():
    ok, why = ports(ARROWS, **{"in": ["north", "east", "west"]})
    assert ok is True, why


def test_a_maker_with_no_recipe_keeps_one_door():
    ok, why = ports({k: v for k, v in FORGE.items() if k != "recipes"}, **{"in": ["north", "east"]})
    assert ok is False, why


def test_the_exit_is_never_an_entry():
    ok, why = ports(ARROWS, **{"in": ["north", "south"]})
    assert ok is False, why


def test_the_exit_lies_straight_across_from_an_entry():
    ok, why = ports(FORGE, **{"in": ["north", "east"], "out": "north"})
    assert ok is False, why
    ok, why = ports(FORGE, **{"in": ["east", "north"], "out": "west"})
    assert ok is True, why


if __name__ == "__main__":
    tests = [(n, f) for n, f in sorted(globals().items()) if n.startswith("test_")]
    failed = 0
    for name, fn in tests:
        try:
            fn()
        except AssertionError as e:
            failed += 1
            print(f"FAIL {name}: {e}")
    print(f"belt ports: {len(tests) - failed} of {len(tests)} passed")
    sys.exit(1 if failed else 0)
