"""The one runner of the small check tests in this folder (rename_test.py, rules_parts_test.py): every test_ function of the
calling file, one line each, exit 1 when one fails. A test file ends with: if __name__ == "__main__": run_tests.run(globals())"""
import sys


def run(names):
    bad = 0
    for name, fn in sorted(names.items()):
        if name.startswith("test_") and callable(fn):
            try:
                fn()
                print(f"ok    {name}")
            except AssertionError as e:
                bad += 1
                print(f"FAIL  {name}: {e}")
    sys.exit(1 if bad else 0)
