"""FTT-449: the tests of the test history (make test-history-test). Plain python, a database of its own in a temp folder.

A scratch rules run with one red test goes through the recorder exactly as make sim-test sends it, and make test-history
--failed must name that test with its commit and the first line of its failure; the bot and proof scene readers keep their
ok and FAIL lines apart; --never-failed lists the passed tests, the costliest first; recording the same file twice adds nothing.
"""
import contextlib
import io
import os
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
TMP = tempfile.mkdtemp(prefix="test-history-")
os.environ["TEST_HISTORY_DB"] = os.path.join(TMP, "h.sqlite")
os.environ["TEST_WHO"] = "scratch-session"
os.environ["TEST_HISTORY_LAST"] = os.path.join(TMP, "last")
sys.path.insert(0, HERE)
import readers  # noqa: E402
import record  # noqa: E402
import report  # noqa: E402
import store  # noqa: E402

TRX = """<?xml version="1.0" encoding="utf-8"?>
<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">
  <Times creation="2026-11-28T12:00:00.0-03:00" start="2026-11-28T12:00:00.0-03:00" finish="2026-11-28T12:00:09.0-03:00" />
  <Results>
    <UnitTestResult testId="a" testName="Hollowtide.Sim.Tests.Scratch.ScratchTests.A_red_scratch_test" duration="00:00:01.5"
      endTime="2026-11-28T12:00:05.0-03:00" outcome="Failed">
      <Output><ErrorInfo><Message>Assert.Equal() Failure: the scratch wanted 2
more lines that are not the first</Message></ErrorInfo></Output>
    </UnitTestResult>
    <UnitTestResult testId="b" testName="Hollowtide.Sim.Tests.Scratch.ScratchTests.A_slow_green_test" duration="00:00:07.0"
      endTime="2026-11-28T12:00:08.0-03:00" outcome="Passed" />
    <UnitTestResult testId="c" testName="Hollowtide.Sim.Tests.Scratch.ScratchTests.A_quick_green_test" duration="00:00:00.2"
      endTime="2026-11-28T12:00:02.0-03:00" outcome="Passed" />
    <UnitTestResult testId="d" testName="Hollowtide.Sim.Tests.Scratch.ScratchTests.A_skipped_test" outcome="NotExecuted" />
  </Results>
  <TestDefinitions>
    <UnitTest id="a"><TestMethod className="Hollowtide.Sim.Tests.Scratch.ScratchTests" name="A_red_scratch_test" /></UnitTest>
    <UnitTest id="b"><TestMethod className="Hollowtide.Sim.Tests.Scratch.ScratchTests" name="A_slow_green_test" /></UnitTest>
    <UnitTest id="c"><TestMethod className="Hollowtide.Sim.Tests.Scratch.ScratchTests" name="A_quick_green_test" /></UnitTest>
    <UnitTest id="d"><TestMethod className="Hollowtide.Sim.Tests.Scratch.ScratchTests" name="A_skipped_test" /></UnitTest>
  </TestDefinitions>
</TestRun>
"""


def write(name, text):
    path = os.path.join(TMP, name)
    with open(path, "w") as f:
        f.write(text)
    return path


def ask(*argv):
    out = io.StringIO()
    with contextlib.redirect_stdout(out):
        report.main(list(argv) + ["--no-sweep"])
    return out.getvalue()


def red_scratch_test_shows_in_failed():
    folder = os.path.join(TMP, "run")
    os.makedirs(folder)
    write("run/scratch.trx", TRX)
    with contextlib.redirect_stdout(io.StringIO()):
        record.main(["trx", folder, "--family", "rules tests (make sim-test)"])
    out = ask("--failed", "--since", "2026-11-28")
    commit = store.git("rev-parse", "--short", "HEAD")
    assert "ScratchTests.A_red_scratch_test" in out, out
    assert "the scratch wanted 2" in out and "more lines" not in out, out
    assert f"on {commit}" in out and "scratch-session" in out, out
    assert "A_slow_green_test" not in out and "A_skipped_test" not in out, out
    assert os.path.exists(os.path.join(TMP, "last", "sim-test.trx")), "the newest results file is kept for make test-times"


def never_failed_is_sorted_by_cost():
    out = ask("--never-failed", "--since", "2026-11-20")
    assert "A_red_scratch_test" not in out, out
    assert out.index("A_slow_green_test") < out.index("A_quick_green_test"), out


def the_same_file_twice_adds_nothing():
    db = store.connect()
    before = store.count(db)
    with contextlib.redirect_stdout(io.StringIO()):
        record.main(["trx", os.path.join(TMP, "run", "scratch.trx"), "--family", "rules tests (make sim-test)"])
    assert store.count(db) == before, (store.count(db), before)


def bot_and_scene_lines():
    _, _, rows = readers.bots(write("bots.txt", "building\nok   need:planks abbey-day-2-gives-planks\n"
                                    "FAIL need:planks sawmill-on-the-storage-belt: no planks reached the pile\nbot tests: 1 failed\n"))
    assert rows == [("bot need:planks abbey-day-2-gives-planks", True, None, ""),
                    ("bot need:planks sawmill-on-the-storage-belt", False, None, "no planks reached the pile")], rows
    start, secs, rows = readers.parade(write("scene.log", "2026-11-28 12:05:25.407 Hollowtide[1:2] start\n"
                                             "parade beltwatch no drawn thing jumps in stretch 1: FAIL 931 jumps\n"
                                             "parade beltwatch the belt runs: ok 12 pieces\n"))
    assert start.hour == 12 and secs is not None, start
    assert rows == [("scene beltwatch: no drawn thing jumps in stretch 1", False, None, "931 jumps"),
                    ("scene beltwatch: the belt runs", True, None, "")], rows


if __name__ == "__main__":
    for test in (red_scratch_test_shows_in_failed, never_failed_is_sorted_by_cost, the_same_file_twice_adds_nothing,
                 bot_and_scene_lines):
        test()
        print(f"ok   {test.__name__}")
    print("test history tests: all pass")
