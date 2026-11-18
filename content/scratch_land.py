"""Copy the named files from the scratch repo copy into the live repo, each written beside and swapped in.
Usage: python3 -I land.py <scratch root> <repo root> <relative path>..."""
import os
import shutil
import sys

src, dst = sys.argv[1], sys.argv[2]
for rel in sys.argv[3:]:
    tmp = os.path.join(dst, rel) + ".landing"
    shutil.copyfile(os.path.join(src, rel), tmp)
    os.replace(tmp, os.path.join(dst, rel))
    print("landed", rel)
