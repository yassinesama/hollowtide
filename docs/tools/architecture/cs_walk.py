"""The one walk over a folder's C# files, used by target_suite.cs_files and test_settings.files; each caller keeps its own exclusions."""
import os


def cs_paths(base, skip_dirs):
    """Every .cs file under base, sorted per folder, folders holding one of skip_dirs ("/bin/") left out."""
    for d, _, fs in os.walk(base):
        if any(s in d + "/" for s in skip_dirs):
            continue
        for f in sorted(fs):
            if f.endswith(".cs"):
                yield os.path.join(d, f)
