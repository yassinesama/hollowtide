"""Whether a proof scene takes pictures: python3 -I takes_pictures.py <Parade.cs> <scene function>. Exit 0 when the function, or any
coroutine it starts or waits on (followed to any depth), calls Photo, PhotoAround or CaptureScreenshot; exit 1 otherwise.

parade.sh gives such a scene a real window; with no graphics every picture fails. 21 Nov: the sinking scene took its pictures in
its watcher coroutine (SinkWatch), the old check read only the scene's own function, so it ran with no graphics and all 8 failed."""
import re
import sys

text = open(sys.argv[1], errors="ignore").read()
starts = {m.group(1): m.start() for m in re.finditer(r"^        IEnumerator (\w+)\(", text, re.M)}
order = sorted(starts.values()) + [len(text)]


def body(name):
    a = starts[name]
    return text[a:order[order.index(a) + 1]]


seen, todo = set(), [sys.argv[2]]
while todo:
    name = todo.pop()
    if name in seen or name not in starts:
        continue
    seen.add(name)
    b = body(name)
    if re.search(r"\b(Photo|PhotoAround|CaptureScreenshot)\(", b):
        sys.exit(0)
    todo.extend(n for n in re.findall(r"\b(\w+)\(", b) if n in starts)
sys.exit(1)
