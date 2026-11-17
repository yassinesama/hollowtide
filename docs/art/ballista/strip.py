# Joins pictures side by side into one strip: strip.py <out.png> <in1.png> <in2.png> ...
import sys
from PIL import Image

ims = [Image.open(p) for p in sys.argv[2:]]
out = Image.new("RGB", (sum(i.width for i in ims), max(i.height for i in ims)), "white")
x = 0
for i in ims:
    out.paste(i, (x, 0))
    x += i.width
out.save(sys.argv[1])
print(sys.argv[1], out.size)
