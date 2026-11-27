"""Tests of the small files rule (big_files.py, FTT-415). Plain asserts, no git, under a second.

    python3 -I docs/tools/architecture/big_files_test.py        (make big-files-test)
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import big_files as B  # noqa: E402

AGREED = [{"path": "content/maps/**", "reason": "written by the map maker", "agreed": "2026-11-27 FTT-416"},
          {"path": "docs/art/**/build_*.py", "reason": "Blender model scripts", "agreed": "2026-11-27 FTT-416"}]


def test_a_new_code_file_over_the_max_counts_and_splitting_it_brings_it_back():
    big = [("sim/Core/World.Things.cs", 700, 30000)]
    assert B.measure(big, AGREED)[:2] == (1, 200), B.measure(big, AGREED)
    split = [("sim/Core/World.Things.cs", 350, 15000), ("sim/Core/World.Things.Fire.cs", 350, 15000)]
    assert B.measure(split, AGREED)[:2] == (0, 0), B.measure(split, AGREED)


def test_a_held_file_that_grows_goes_further_over():
    today = B.measure([("unity/Assets/Hollowtide/World/World.cs", 900, 39000)], AGREED)[1]
    grown = B.measure([("unity/Assets/Hollowtide/World/World.cs", 920, 39900)], AGREED)[1]
    assert grown == today + 20, (today, grown)


def test_each_kind_has_its_own_max():
    assert B.over("tools/headless/BotTests.Fight.cs", 500, 49000) == 0      # tests: 500 lines or 50 KB
    assert B.over("tools/headless/PlanBot.cs", 500, 41000) == 1             # code: 40 KB passed, counted though the lines are under
    assert B.over("docs/tools/architecture/health.py", 600, 90000) == 0     # Python: lines only
    assert B.over("docs/tools/architecture/health.py", 650, 20000) == 50
    assert B.over("content/buildings.json", 5000, 42500) == 3               # tables: KB over, rounded up
    assert B.over(B.LOOKS, 1, 39000) == 0
    assert B.kind_of("content/tests/test_upgrade_plans.json") is None      # only content's own top tables are hand written tables
    assert B.kind_of("docs/design/file-split/sizes.png") is None


def test_files_written_by_a_tool_and_blender_scripts_are_excepted():
    files = [("content/maps/abbey.json", 40000, 900000), ("docs/art/towers/build_towers.py", 2400, 90000)]
    assert B.measure(files, AGREED)[:2] == (0, 0), B.measure(files, AGREED)


def test_an_exception_needs_a_reason_and_a_day():
    lines = AGREED + [{"path": "sim/Sim.cs", "agreed": "2026-11-27"}, {"path": "sim/World.cs", "reason": "hot"}]
    assert B.bad_lines(lines) == ["sim/Sim.cs: no reason", "sim/World.cs: no day agreed"], B.bad_lines(lines)
    assert B.bad_lines(B.exceptions()) == [], B.bad_lines(B.exceptions())


if __name__ == "__main__":
    tests = [v for k, v in sorted(globals().items()) if k.startswith("test_")]
    for t in tests:
        t()
    print(f"big files: {len(tests)} tests passed")
