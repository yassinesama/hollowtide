"""Tests of the commit gate's part map check (health.unlisted). Plain asserts, no git, under a second.

    python3 -I docs/tools/architecture/rules_parts_test.py

28 Nov (FTT-458): the rules are cut into parts (docs/design/rules-parts.json) so workers on different parts never wait on each other.
A new rules file missing from the map would quietly belong to nobody; the gate refuses it and names the part it most likely belongs to.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import health  # noqa: E402

MAP = {
    "parts": [
        {"id": "towers", "files": ["sim/Core/World.Towers.cs", "sim-tests/Game/TowerAimTests.cs"]},
        {"id": "belts", "files": ["sim/Core/World.Belts.cs", "sim-tests/Game/BeltJoinTests.cs"]},
    ],
    "shared": {"files": ["sim-tests/Fixtures.cs"], "test_data": ["sim-tests/fixtures/maps/", "sim-tests/fixtures/class-times.txt"]},
}


def test_a_listed_file_passes():
    assert health.unlisted(["sim/Core/World.Towers.cs", "sim-tests/Fixtures.cs"], MAP) == []


def test_test_data_inside_a_listed_folder_passes():
    assert health.unlisted(["sim-tests/fixtures/maps/abbey.json", "sim-tests/fixtures/class-times.txt"], MAP) == []


def test_an_unlisted_file_is_refused_and_named():
    found = health.unlisted(["sim/Core/World.TowerHeat.cs"], MAP)
    assert len(found) == 1 and "sim/Core/World.TowerHeat.cs" in found[0], found


def test_the_line_names_the_part_of_its_word():
    assert 'part "belts"' in health.unlisted(["sim/Game/Sim.Belts.cs"], MAP)[0]
    assert 'part "towers"' in health.unlisted(["sim-tests/Game/TowerRangeTests.cs"], MAP)[0]


def test_no_part_fits_asks_the_lead():
    assert "ask the lead" in health.unlisted(["sim/Core/World.Weather.cs"], MAP)[0]


def test_new_test_data_outside_a_listed_folder_is_refused():
    assert len(health.unlisted(["sim-tests/fixtures/new-map.json"], MAP)) == 1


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
