"""The sim's own map loader for the content checks, always built from the sim as it is now (19 Nov: a map check passed on a headless
binary built hours before, while world's game refused the map). tool() builds tools/headless into a temp folder (a few seconds when
nothing changed) and returns its path; it raises if the build fails, so a check that needs it fails closed."""
import os
import subprocess
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.dirname(HERE)
OUT = os.path.join(tempfile.gettempdir(), "hollowtide-headless")


def tool():
    dotnet = os.path.expanduser("~/.dotnet/dotnet")
    out = subprocess.run([dotnet, "build", os.path.join(REPO, "tools", "headless"), "-c", "Release", "-o", OUT, "-v", "q", "-nologo",
                          "-clp:ErrorsOnly"], capture_output=True, text=True, env=dict(os.environ, DOTNET_ROOT=os.path.expanduser("~/.dotnet")))
    path = os.path.join(OUT, "Hollowtide.Headless")
    if out.returncode or not os.path.exists(path):
        raise RuntimeError("tools/headless does not build from the current sim:\n" + (out.stdout + out.stderr)[-2000:])
    return path


def load_errors(content):
    """Every map of a content folder loaded by the sim (headless check-maps): the ERROR lines with their reasons."""
    out = subprocess.run([tool(), "check-maps", "--content", content], capture_output=True, text=True,
                         env=dict(os.environ, DOTNET_ROOT=os.path.expanduser("~/.dotnet")))
    lines = out.stdout.splitlines()
    errs = [line[7:].strip() + " " + " ".join(l.strip() for l in lines[i + 1:i + 3] if l.startswith("  "))
            for i, line in enumerate(lines) if line.startswith("ERROR")]
    if out.returncode and not errs:
        errs.append("check-maps failed: " + (out.stdout + out.stderr)[-500:])
    return errs
