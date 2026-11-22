# Joins pictures side by side into one strip: strip.py <out.png> <in1.png> <in2.png> ...
# With -v first (strip.py -v <out.png> <in1.png> ...) it stacks them top to bottom instead.
import sys
from PIL import Image

args = sys.argv[1:]
down = args[0] == "-v"
if down:
    args = args[1:]
ims = [Image.open(p) for p in args[1:]]
if down:
    out = Image.new("RGB", (max(i.width for i in ims), sum(i.height for i in ims)), "white")
else:
    out = Image.new("RGB", (sum(i.width for i in ims), max(i.height for i in ims)), "white")
at = 0
for i in ims:
    out.paste(i, (0, at) if down else (at, 0))
    at += i.height if down else i.width
out.save(args[0])
print(args[0], out.size)
