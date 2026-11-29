"""`make health`: the code health check any worker runs before a commit. Short on purpose: it prints only what is wrong.

    python3 -I docs/tools/architecture/health.py --quick  the commit gate (.githooks/pre-commit): two seconds, only the counts that must not rise
    python3 -I docs/tools/architecture/health.py          fast part: structure targets, special cases record, copied code, hard functions
    python3 -I docs/tools/architecture/health.py --full   the fast part, then the safety net tests with coverage (`make health-full`, heavy: dotnet)

Output: one line when all is well, else one line per problem, 12 lines at most. Exit 1 when something is wrong.
Details are never printed here; each line names the command that shows them.

What counts as wrong:
  ROSE     a structure count went up (a new kind name typed in code, a new copy of a block, a harder function). Counts only go down.
  THING    a monster, building, unit or item lacks something things.schema.json asks of it (an icon, a value, a look, its cast row).
  FACTS    the record of special cases, models, icons, poses and sounds changed without being written again on purpose.
  PARTS    a new rules file is not in docs/design/rules-parts.json (the line names the part it most likely belongs to).
  TESTS    a safety net test failed (--full).
  COVER    the share of rules code lines the tests run went down (--full).
  LOCK     the build lock let a run that asked again go before runs already waiting (--full).
"""
import json
import os
import re
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import target_suite  # noqa: E402
import things_check  # noqa: E402
import world_facts  # noqa: E402

ROOT = target_suite.ROOT
DOTNET = os.environ.get("DOTNET", os.path.expanduser("~/.dotnet/dotnet"))
# 23 Nov (design): the check never needs the network. At 01:37 a push's tests "did not run" on NU1900: the package audit could not reach
# nuget.org, and the rules build treats every warning as an error. The packages are already in the local cache, so every dotnet run
# here skips the audit and carries on past a package source it cannot reach (MSBuild reads these from the environment).
os.environ["NuGetAudit"] = "false"
os.environ["RestoreIgnoreFailedSources"] = "true"
COVER = os.path.join(ROOT, "docs", "architecture-coverage.json")
MAX_LINES = 12


def head_counts(tools, tree="HEAD", checks=None):
    """The counts of the last COMMIT (the push sends commits): the checks folder run on a copy of HEAD. Ceilings stay the tree's file.
    20 Nov: a ceiling recorded from the working tree had taken in another session's uncommitted merges, and the push then refused
    the commit that did not hold them."""
    import json as _json, shutil
    # tools/headless too (26 Nov, FTT-151): B1m and B4b count the play bots' code, and a copy without it read 0 for both.
    tmp = head_copy(["sim", "sim-tests", "content", "docs/tools", "docs/art/enemies/poses", "unity/Assets/Hollowtide", "tools/headless", "docs/architecture-target-counts.json"], tree)
    if not tmp:
        raise SystemExit("health: could not copy the last commit to measure it (git archive failed); nothing measured")
    if checks:
        # Another commit's code measured by these checks (new_against_pushed: the same rules on both sides of a comparison).
        shutil.rmtree(os.path.join(tmp, "docs", "tools"), ignore_errors=True)
        arch = subprocess.run(["git", "-C", ROOT, "archive", checks, "--", "docs/tools"], capture_output=True)
        subprocess.run(["tar", "-x", "-C", tmp], input=arch.stdout)
    try:
        run = subprocess.run([sys.executable, "-I", "-c",
                              "import sys, json; sys.path.insert(0, 'docs/tools/architecture'); import target_suite as T;"
                              "print(json.dumps([list(r) for r in T.measure(tools=%r)]))" % (tools if tools == "lizard" else bool(tools))],
                             cwd=tmp, capture_output=True, text=True)
        rows = _json.loads(run.stdout.strip().splitlines()[-1]) if run.returncode == 0 and run.stdout.strip() else None
    finally:
        shutil.rmtree(tmp, ignore_errors=True)
    if rows is None:
        # 20 Nov: this fell back to the shared working tree in silence (the copy lacked sim-tests and the measure crashed), so every
        # "last commit" count of the day was the tree's. A measure that fails now says so and stops.
        err = (run.stderr.strip().splitlines() or ["no output"])[-1][:200]
        raise SystemExit(f"health: measuring the last commit failed: {err}")
    tops = target_suite.json.load(open(target_suite.COUNTS)) if os.path.exists(target_suite.COUNTS) else {}
    return [(r[0], r[1], r[2], r[3], r[4], tops.get(r[0], r[5]), r[6]) for r in rows]


def structure(tools=True, of_head=False, of_index=False):
    problems, red, total, unmeasured, reds, staged = [], 0, 0, [], [], []
    if os.environ.get("HEALTH_TREE"):
        rows = target_suite.measure(tools=tools)
    elif of_index:
        # The commit gate: what is staged, not other sessions' unfinished files in the shared tree (20 Nov). It refuses only a count
        # this commit makes WORSE than the last commit (and above its ceiling); a commit that touches no code is not measured at all.
        # The ceilings themselves are enforced at the push, on the last commit.
        staged = subprocess.run(["git", "-C", ROOT, "diff", "--cached", "--name-only"], capture_output=True, text=True).stdout.split()
        # Any Python file too (FTT-415): its size is measured (B18), wherever it lives.
        code = [f for f in staged if f.startswith(("sim/", "content/", "docs/tools/", "docs/art/enemies/poses/")) or f.endswith(".py") or
                (f.startswith("tools/headless/") and f.endswith(".cs")) or
                (f.startswith("unity/Assets/Hollowtide/") and f.endswith((".cs", ".json", ".asmdef")))]
        if not code:
            return [], "no code staged"
        before = {r[0]: r[2] for r in head_counts(tools)}
        rows = [r if r[2] > before.get(r[0], r[2]) else (r[0], r[1], r[2], r[3], r[4], None, r[6]) for r in head_counts(tools, "index")]
    else:
        rows = head_counts(tools) if of_head else target_suite.measure(tools=tools)
    rose = [r[0] for r in rows if r[5] is not None and r[2] >= 0 and r[2] > r[5]]
    before = new_against_pushed(tools, rose) if rose and (of_head or of_index) else {}
    for tid, name, count, goal, when, top, examples in rows:
        total += 1
        if count < 0:
            unmeasured.append(tid)
            continue
        if goal is not None and count > goal:
            red += 1
            reds.append(f"{tid} {count} for {goal}" + (f" in {examples[0]}" if examples else ""))
        # The examples in a file this commit stages come first (FTT-415: a new big file was named after the biggest old one).
        mine = [e for e in examples if e.split(":")[0] in staged]
        if top is not None and count > top and target_suite.warns_only(when):
            # FTT-416: a file held at its size grew. A warning until the jam is sent, so no urgent fix is refused; refused from 2 Dec.
            print(f"WARN   {tid} {name}: {top} -> {count}  ({'; '.join(mine[:3]) or (examples[0] if examples else '')}): move a topic out of it before adding", file=sys.stderr)
        elif top is not None and count > top:
            # The ones not there at the last pushed commit (21 Nov: T4 rose on HeroLook's constructor, and the line named
            # StepMerges, the hardest function, which nobody had touched); the first example when that cannot be told.
            new = [e for e in examples if key_of(e) not in before.get(tid, set())] if tid in before else []
            where = "in this commit: " + "; ".join(mine[:3]) if mine else "new: " + "; ".join(new[:3]) if new else (examples[0] if examples else "")
            problems.append(f"ROSE   {tid} {name}: {top} -> {count}  ({where})")
    if unmeasured:
        problems.append(f"TOOLS  not measured: {', '.join(unmeasured)} (needs npx and lizard)")
    # 24 Nov (design: the push said "35/36 green" and named nothing): the targets over their goal are named, as a note only (a goal is
    # where a count is heading; only a count above its ceiling refuses).
    return problems, f"targets {total - red}/{total} green" + (f" (not yet: {'; '.join(reds[:4])})" if reds else "")


def key_of(example):
    """An example without its score, so a function that only got harder is not taken for a new one."""
    return example.rsplit(": score", 1)[0]


def new_against_pushed(tools, tids):
    """{target id: the keys of its examples at origin/main}, measured only when a count rose; empty when there is no origin."""
    if subprocess.run(["git", "-C", ROOT, "rev-parse", "--verify", "-q", "origin/main"], capture_output=True).returncode != 0:
        return {}
    try:
        return {r[0]: {key_of(e) for e in r[6]} for r in head_counts(tools, "origin/main", checks="HEAD") if r[0] in tids}
    except SystemExit:
        return {}


def data_model(of_index=False, of_head=False):
    """docs/data-model.md drawn from the data's current shape (guard 1): stale means the schema, a table's fields or the look table's
    sections changed and the drawing was not made again. of_index (the commit gate): on what is staged, not the shared tree (20 Nov:
    another session's uncommitted schema edit refused a commit that did not touch the data)."""
    # 23 Nov (map): the push read the tree, so one session's uncommitted content made every push "data model stale". of_head: the last commit.
    if (of_index or of_head) and not os.environ.get("HEALTH_TREE"):
        import shutil
        tmp = head_copy(["content", "docs/data-model.md", "docs/tools/architecture", "unity/Assets/Hollowtide/World/Resources/World/Looks.json"], "index" if of_index else "HEAD")
        if not tmp:
            raise SystemExit("health: could not copy the staged files to check the data model")
        try:
            run = subprocess.run([sys.executable, "-I", "docs/tools/architecture/data_model.py", "--check"], cwd=tmp, capture_output=True, text=True)
        finally:
            shutil.rmtree(tmp, ignore_errors=True)
        why = None if run.returncode == 0 else (run.stdout.strip() or "stale")
        return ([f"MODEL  {why}"] if why else []), ("data model current" if not why else "data model stale")
    import data_model as dm
    why = dm.stale()
    return ([f"MODEL  {why}: make data-model"] if why else []), ("data model current" if not why else "data model stale")


def things(of_index=False, of_head=False):
    """Every monster, building, unit and item has what things.schema.json asks (icon, values, look, cast row...). of_index (the commit
    gate): on what is staged, not the shared tree (20 Nov: an unfinished check in the tree refused every session's commits)."""
    lines = None
    if (of_index or of_head) and not os.environ.get("HEALTH_TREE"):
        import json as _json, shutil
        tmp = head_copy(["sim", "sim-tests", "content", "docs/tools", "docs/art/enemies/poses", "unity/Assets/Hollowtide"], "index" if of_index else "HEAD")
        if not tmp:
            raise SystemExit("health: could not copy the staged files to check the things")
        try:
            run = subprocess.run([sys.executable, "-I", "-c",
                                  "import sys, json; sys.path.insert(0, 'docs/tools/architecture'); import things_check as C; print(json.dumps(C.problems()))"],
                                 cwd=tmp, capture_output=True, text=True)
            if run.returncode != 0 or not run.stdout.strip():
                raise SystemExit("health: checking the staged things failed: " + ((run.stderr.strip().splitlines() or ["no output"])[-1][:200]))
            lines = _json.loads(run.stdout.strip().splitlines()[-1])
        finally:
            shutil.rmtree(tmp, ignore_errors=True)
    if lines is None:
        lines = things_check.problems()
    return ["THING  " + l for l in lines], ("things complete" if not lines else f"{len(lines)} things incomplete (make things)")


def head_copy(paths, tree="HEAD"):
    """A copy of the last COMMIT's files under these paths (tree="index": what is staged for the commit being made), in a temp
    folder (None if git fails). The caller removes it."""
    import tempfile
    tmp = tempfile.mkdtemp(prefix="ht-health-")
    if tree == "index":   # the staged state as a tree object, archived like a commit
        # 23 Nov (map, and shift-audit the same hour): write-tree fails while another session's commit holds .git/index.lock; it is
        # gone in a few seconds, so wait for it rather than fail.
        import time
        for _ in range(30):
            wt = subprocess.run(["git", "-C", ROOT, "write-tree"], capture_output=True, text=True)
            if wt.returncode == 0 or "index.lock" not in wt.stderr:
                break
            time.sleep(1)
        if wt.returncode != 0:
            print("could not read the staged files: " + wt.stderr.strip().splitlines()[0] if wt.stderr.strip() else "git write-tree failed", file=sys.stderr)
            return None
        tree = wt.stdout.strip()
    arch = subprocess.run(["git", "-C", ROOT, "archive", tree, "--"] + paths, capture_output=True)
    if arch.returncode == 0 and subprocess.run(["tar", "-x", "-C", tmp], input=arch.stdout).returncode == 0:
        # FTT-415: the size counts (big_files.py) read every folder of this tree from git, not only the folders copied here.
        open(os.path.join(tmp, ".health-tree"), "w").write(f"{ROOT}\n{tree}\n")
        return tmp
    return None


FACT_INPUTS = ["content", "docs/art/enemies/poses", "docs/tools/architecture/golden", "unity/Assets/Hollowtide"]


def facts(of_head=False, of_index=False):
    """of_head (the push): the facts of the last commit, not of the working tree, which holds other sessions' half done edits.
    of_index (the commit gate, 23 Nov: twice in one day the push found the golden file stale, a commit before it had moved the facts):
    the facts of what is staged, checked only when the commit stages one of their inputs. The commit that moves a fact carries the
    golden file written again (python3 -I docs/tools/architecture/world_facts.py --write, its diff read), whatever its area."""
    tmp = None
    if of_index and not os.environ.get("HEALTH_TREE"):
        staged = subprocess.run(["git", "-C", ROOT, "diff", "--cached", "--name-only", "--"] + FACT_INPUTS, capture_output=True, text=True).stdout.split()
        if not staged:
            return [], "facts not touched"
        tmp = head_copy(FACT_INPUTS, "index")
        if not tmp:
            return ["FACTS  could not copy the staged files to read the world facts"], "facts unknown"
    elif of_head and not os.environ.get("HEALTH_TREE"):
        # The whole game folder (about 250 MB, a few seconds): the facts also list the model and picture files.
        tmp = head_copy(FACT_INPUTS)
    keep = (world_facts.ROOT, world_facts.CONTENT, world_facts.UNITY, world_facts.GOLDEN)
    if tmp:
        world_facts.ROOT = tmp
        world_facts.CONTENT = os.path.join(tmp, "content")
        world_facts.UNITY = os.path.join(tmp, "unity", "Assets", "Hollowtide")
        world_facts.GOLDEN = os.path.join(tmp, "docs", "tools", "architecture", "golden", "world-facts.txt")
    try:
        now = world_facts.facts()
        if not os.path.exists(world_facts.GOLDEN):
            return ["FACTS  no golden file: python3 -I docs/tools/architecture/world_facts.py --write"], "facts none"
        was = open(world_facts.GOLDEN).read()
    finally:
        world_facts.ROOT, world_facts.CONTENT, world_facts.UNITY, world_facts.GOLDEN = keep
        if tmp:
            import shutil
            shutil.rmtree(tmp, ignore_errors=True)
    if was == now:
        return [], "facts same"
    a, b = set(was.splitlines()), set(now.splitlines())
    fix = (": python3 -I docs/tools/architecture/world_facts.py shows them; read the diff, then --write and stage"
           " docs/tools/architecture/golden/world-facts.txt in this commit (it travels with any area)") if of_index else ": python3 -I docs/tools/architecture/world_facts.py"
    return [f"FACTS  {len(a - b)} lines gone, {len(b - a)} new" + fix], "facts changed"


def tests():
    """The safety net tests with coverage of the rules code. Heavy: never while a Unity build runs."""
    results = os.path.join(ROOT, "sim-tests", "TestResults", "health")
    # The tests run on a copy of the last COMMIT, not on the working tree: one checkout holds several sessions' half done edits, and a
    # push sends commits. (19 Nov: a push of drawing code was refused by another session's unfinished rules edit.) HEALTH_TREE=1: the tree.
    import shutil, tempfile
    tmp = None
    where = ROOT
    if not os.environ.get("HEALTH_TREE"):
        tmp = tempfile.mkdtemp(prefix="ht-health-")
        arch = subprocess.run(["git", "-C", ROOT, "archive", "HEAD", "sim", "sim-tests", "content"], capture_output=True)
        if arch.returncode == 0 and subprocess.run(["tar", "-x", "-C", tmp], input=arch.stdout).returncode == 0:
            where = tmp
    cmd = [DOTNET, "test", os.path.join(where, "sim-tests"), "-c", "Release", "--nologo", "-v", "q", "--filter", "Suite=Regression",
           "--collect", "XPlat Code Coverage", "--results-directory", results]
    run = subprocess.run(cmd, capture_output=True, text=True)
    out = run.stdout + run.stderr
    if tmp:
        shutil.rmtree(tmp, ignore_errors=True)
    subprocess.run([DOTNET, "build-server", "shutdown"], capture_output=True)
    m = re.search(r"Failed:\s*(\d+), Passed:\s*(\d+)", out)
    problems = []
    if not m:
        return ["TESTS  did not run: " + (out.strip().splitlines() or ["no output"])[-1][:140]], "tests ?"
    failed, passed = int(m.group(1)), int(m.group(2))
    if failed:
        names = re.findall(r"^\s*Failed\s+(\S+)", out, re.M)[:3]
        problems.append(f"TESTS  {failed} failed: {', '.join(n.split('.')[-1] for n in names)}  (make health-why)")
    note = f"tests {passed}/{passed + failed}"
    newest, when = None, 0
    for d, _, fs in os.walk(results):
        for f in fs:
            if f == "coverage.cobertura.xml" and os.path.getmtime(os.path.join(d, f)) > when:
                newest, when = os.path.join(d, f), os.path.getmtime(os.path.join(d, f))
    if newest:
        head = open(newest, errors="ignore").read(2000)
        rate = re.search(r'line-rate="([0-9.]+)"', head)
        if rate:
            pct = round(float(rate.group(1)) * 100, 1)
            floor = json.load(open(COVER)).get("regression_suite_line_pct") if os.path.exists(COVER) else None
            note += f", coverage {pct}%"
            if floor is not None and pct < floor - 0.1:   # guard 5: no drop (0.1 for rounding only; the measure is the same run each time)
                problems.append(f"COVER  rules lines run by the safety net: {floor}% -> {pct}%")
            if "--record" in sys.argv or floor is None:
                json.dump({"regression_suite_line_pct": pct}, open(COVER, "w"), indent=1)
    else:
        note += ", coverage not measured"
    return problems, note


def lock_order():
    """The build lock serves in arrival order (23 Nov, design: bots held it back to back for over an hour while the learner waited).
    The committed lock script and its check, run on a lock of their own; about 12 seconds.
    24 Nov: also the bots' test stamp and its check (bots_stamp_check.sh: the gate's run keeps its place in the queue), laid out
    as in the repository (unity/tools beside docs/tools/architecture), which that check copies from."""
    import shutil, tempfile
    tmp = tempfile.mkdtemp(prefix="ht-lock-")
    try:
        # 23 Nov: with the machine recorder too; the check counts the recorders each run starts and stops, and the lock script
        # starts the one beside it (without it here: "0 started", a refused push).
        files = ["unity/tools/" + n for n in ("with-lock.sh", "lock_order_check.sh", "machine-recorder.sh", "build-step.sh")]
        files += ["docs/tools/architecture/" + n for n in ("bots_stamp.sh", "tests_stamp.sh", "bots_stamp_check.sh")]   # tests_stamp.sh: bots_stamp.sh wraps it (FTT-448)
        for path in files:
            got = subprocess.run(["git", "-C", ROOT, "show", "HEAD:" + path], capture_output=True)
            if got.returncode != 0:
                return [f"LOCK   {path} is not in the last commit"], "lock ?"
            os.makedirs(os.path.join(tmp, os.path.dirname(path)), exist_ok=True)
            open(os.path.join(tmp, path), "wb").write(got.stdout)
        tools = os.path.join(tmp, "unity", "tools")
        runs = [subprocess.run(["bash", os.path.join(tools, "lock_order_check.sh")], capture_output=True, text=True,
                               env=dict(os.environ, WITH_LOCK=os.path.join(tools, "with-lock.sh")))]
        runs.append(subprocess.run(["bash", os.path.join(tmp, "docs/tools/architecture/bots_stamp_check.sh")], capture_output=True, text=True))
    finally:
        shutil.rmtree(tmp, ignore_errors=True)
    bad = [r for r in runs if r.returncode != 0]
    if not bad:
        return [], "lock in order"
    return ["LOCK   " + (r.stdout.strip() or r.stderr.strip() or "lock check failed")[:180] + "  (make lock-check)" for r in bad], "lock out of order"


def renamed():
    """23 Nov (audit of the Red archer rename): a commit that changes a thing's shown name or plural must not leave the old word in any
    content text (advice, tutorial, Book lines): "Bone archers" stayed in two texts until map caught it by hand. Compares the staged
    tables with the last commit's, then reads every staged content/*.json for the old words (whole words, any case)."""
    import json as _json
    def staged(rev, path):
        r = subprocess.run(["git", "-C", ROOT, "show", f"{rev}:{path}"], capture_output=True, text=True)
        return r.stdout if r.returncode == 0 else None
    changed = subprocess.run(["git", "-C", ROOT, "diff", "--cached", "--name-only", "--", "content"], capture_output=True, text=True).stdout.split()
    old_words = {}
    for table in ("enemies.json", "buildings.json", "units.json", "items.json"):
        if "content/" + table not in changed:
            continue
        before, after = staged("HEAD", "content/" + table), staged("", "content/" + table)
        if not before or not after:
            continue
        b, a = _json.loads(before), _json.loads(after)
        for tid, row in a.items():
            if isinstance(row, dict) and isinstance(b.get(tid), dict):
                for field in ("displayName", "name", "plural"):
                    was, now = str(b[tid].get(field, "")).strip(), str(row.get(field, "")).strip()
                    if was and now and was.lower() != now.lower():
                        old_words[was] = (tid, now)
    if not old_words:
        return [], "no rename"
    current = set()   # an old word that is still some thing's shown name elsewhere is not stale
    for table in ("enemies.json", "buildings.json", "units.json", "items.json"):
        rows = _json.loads(staged("", "content/" + table) or "{}")
        current |= {str(r.get(f, "")).strip().lower() for r in rows.values() if isinstance(r, dict) for f in ("displayName", "name", "plural")}
    listing = subprocess.run(["git", "-C", ROOT, "ls-files", "--cached", "content/*.json"], capture_output=True, text=True).stdout.split()
    found = stale_names(old_words, current, {path: staged("", path) or "" for path in listing})
    return found, ("renames carried into the texts" if not found else f"{len(found)} texts keep an old name")


def stale_names(old_words, current, texts):
    """The lines of renamed(): every content text that still says a thing's old shown name. old_words {old word: (id, new word)},
    current: the shown names of today (lower case), texts {path: text}. Tested by rename_test.py.
    27 Nov (FTT-335): the mage could not be shown as "Mage" because its id, pyromancer, holds the old name. A quoted string that is
    exactly a renamed thing's id (its row key, "unit": "pyromancer") is a reference, not a text the player reads: it is left out.
    The same for a kind and id reference, "unit:pyromancer" (the node ids of counters.json).
    27 Nov (FTT-300, the third case of the kind, so one rule): the combiner's icon path "Buildings/combiner" and the tutorial token
    "{combiner}" were refused too. An id written exactly as the id (same case) and fenced by reference marks (a quote, a colon, a slash,
    a brace before it; a quote, a brace, a slash, a dot or a colon after it) is a reference; "Build a Combiner" is still a text."""
    ids = sorted({tid for tid, _ in old_words.values()}, key=len, reverse=True)
    reference = re.compile(r'(?<=["/:{])(?:' + "|".join(re.escape(i) for i in ids) + r')(?=["}/.:])') if ids else None
    found = []
    for path, text in texts.items():
        text = reference.sub("", text) if reference else text
        for was, (tid, now) in old_words.items():
            if was.lower() in current:
                continue
            if re.search(r"\b" + re.escape(was) + r"\b", text, re.I):
                found.append(f"RENAME {tid} is now \"{now}\", but {path} still says \"{was}\"")
    return found


PARTS_MAP = "docs/design/rules-parts.json"


def rules_parts():
    """28 Nov (FTT-458): the rules are cut into parts (FTT-432) so workers on different parts never wait on each other; the map only
    helps while it is true. A commit that adds a rules file (a .cs under sim/ or sim-tests/, or test data under sim-tests/fixtures)
    must list it in the staged docs/design/rules-parts.json, in a part or in shared. Build files (.csproj, .props) are left out."""
    added = subprocess.run(["git", "-C", ROOT, "diff", "--cached", "--name-only", "--diff-filter=AR", "--", "sim", "sim-tests"],
                           capture_output=True, text=True).stdout.split()
    added = [f for f in added if f.endswith(".cs") or f.startswith("sim-tests/fixtures/")]
    if not added:
        return [], "no new rules file"
    r = subprocess.run(["git", "-C", ROOT, "show", ":" + PARTS_MAP], capture_output=True, text=True)
    if r.returncode != 0:
        return [f"PARTS  {PARTS_MAP} is missing, so the new rules files cannot be placed"], "part map missing"
    found = unlisted(added, json.loads(r.stdout))
    return found, ("new rules files in the part map" if not found else f"{len(found)} rules files not in the part map")


def unlisted(added, parts_map):
    """The lines of rules_parts(): every added file the map does not list, with the part it most likely belongs to. A file's word is
    the first word after its class (World.Towers.cs: Towers) or, with no dot, its first word (TowerAimTests.cs: Tower); the part that
    already holds the most files with that word is named. Tested by rules_parts_test.py."""
    def word(path):
        name = os.path.basename(path).rsplit(".", 1)[0]
        bits = name.split(".")
        return (re.findall(r"[A-Z][a-z0-9]*|[a-z0-9]+", bits[1] if len(bits) > 1 else name) or [name])[0].lower()
    shared = parts_map.get("shared", {})
    listed = {f for p in parts_map.get("parts", []) for f in p.get("files", [])} | set(shared.get("files", []))
    folders = [d for d in shared.get("test_data", []) if d.endswith("/")]
    found = []
    for f in added:
        if f in listed or f in shared.get("test_data", []) or any(f.startswith(d) for d in folders):
            continue
        votes = {p["id"]: sum(word(g) == word(f) for g in p.get("files", [])) for p in parts_map.get("parts", [])}
        best = max(votes, key=votes.get) if votes and max(votes.values()) > 0 else None
        where = f"add it to the part \"{best}\"" if best else "no part fits: ask the lead which part"
        found.append(f"PARTS  {f} is not in {PARTS_MAP}: {where} (or to shared, through the lead)")
    return found


def ceilings_only_fall():
    """23 Nov (core 940950c7): a session committed docs/architecture-target-counts.json whole from its stale working copy, and B1n's
    ceiling went from 0 back to 17 with nobody asking. A commit may lower a ceiling or add a new count, never raise one."""
    import json as _json
    path = "docs/architecture-target-counts.json"
    if path not in subprocess.run(["git", "-C", ROOT, "diff", "--cached", "--name-only", "--", path], capture_output=True, text=True).stdout.split():
        return [], "ceilings not touched"
    def at(rev):
        r = subprocess.run(["git", "-C", ROOT, "show", f"{rev}:{path}"], capture_output=True, text=True)
        return _json.loads(r.stdout) if r.returncode == 0 and r.stdout.strip() else {}
    before, after = at("HEAD"), at("")
    raised = [f"CEILING {k} {before[k]} -> {v}: a ceiling only goes down; your copy of the file is older than the last commit: take HEAD's file, then target_suite.py --record <your ids>"
              for k, v in after.items() if isinstance(v, (int, float)) and isinstance(before.get(k), (int, float)) and v > before[k]]
    return raised, ("ceilings only fell" if not raised else f"{len(raised)} ceilings raised")


def main():
    problems, notes = [], []
    if "--quick" in sys.argv:   # the commit gate: two seconds, only the counts that must not rise
        steps = [lambda: structure(tools="lizard", of_index=True), lambda: things(of_index=True), lambda: data_model(of_index=True), renamed, lambda: facts(of_index=True), ceilings_only_fall, rules_parts]
    else:
        full = "--full" in sys.argv
        steps = [(lambda: structure(of_head=True)) if full else structure, (lambda: things(of_head=True)) if full else things,
                 (lambda: data_model(of_head=True)) if full else data_model, (lambda: facts(of_head=True)) if full else facts] + ([lock_order, tests] if full else [])
    for step in steps:
        p, n = step()
        problems += p
        notes.append(n)
    if not problems:
        print("health ok: " + ", ".join(notes))
        return 0
    print(f"health: {len(problems)} wrong ({', '.join(notes)})")
    for line in problems[:MAX_LINES - 1]:
        print(line[:200])
    if len(problems) > MAX_LINES - 1:
        print(f"... and {len(problems) - MAX_LINES + 1} more: python3 -I docs/tools/architecture/target_suite.py --tools")
    return 1


if __name__ == "__main__":
    sys.exit(main())
