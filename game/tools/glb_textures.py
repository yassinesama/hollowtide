#!/usr/bin/env python3
"""The pictures inside every .glb model, and what they cost in the web build (1 Dec, his ask: "reduce the size as much as possible").

Unity's glTF importer (glTFast) keeps a model's pictures uncompressed: 4 bytes a pixel plus a third for the smaller copies it makes
for distance (mipmaps). So a 15 KB palette PNG of 1024 by 1024 costs about 5.6 MB in the game, in every model that carries it.

  python3 -I game/tools/glb_textures.py [folder]             one line per model with pictures, biggest cost first
  python3 -I game/tools/glb_textures.py [folder] --exact     rewrite each flat colour palette at the smallest size that changes no pixel
  python3 -I game/tools/glb_textures.py [folder] --shrink N  rewrite each picture wider or taller than N down to N (smooth resize; the
                                                             kaykit palettes are gradients, so a smooth resize keeps them), in place
"""
import io
import json
import os
import struct
import sys

from PIL import Image

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "unity", "Assets", "Hollowtide")


def say(line):
    print("glb textures: " + line, flush=True)


def read_glb(path):
    b = open(path, "rb").read()
    magic, _version, _length = struct.unpack("<III", b[:12])
    if magic != 0x46546C67:
        return None
    jlen = struct.unpack("<I", b[12:16])[0]
    gltf = json.loads(b[20:20 + jlen])
    rest = b[20 + jlen:]
    binary = b""
    if len(rest) >= 8:
        blen = struct.unpack("<I", rest[:4])[0]
        binary = rest[8:8 + blen]
    return gltf, binary


def write_glb(path, gltf, binary):
    j = json.dumps(gltf, separators=(",", ":")).encode()
    j += b" " * ((4 - len(j) % 4) % 4)
    binary += b"\0" * ((4 - len(binary) % 4) % 4)
    total = 12 + 8 + len(j) + 8 + len(binary)
    with open(path, "wb") as f:
        f.write(struct.pack("<III", 0x46546C67, 2, total))
        f.write(struct.pack("<II", len(j), 0x4E4F534A) + j)
        f.write(struct.pack("<II", len(binary), 0x004E4942) + binary)


def pictures(gltf, binary):
    for i, img in enumerate(gltf.get("images", [])):
        if "bufferView" not in img:
            continue
        bv = gltf["bufferViews"][img["bufferView"]]
        start = bv.get("byteOffset", 0)
        data = binary[start:start + bv["byteLength"]]
        yield i, img, Image.open(io.BytesIO(data))


def cost(w, h):
    return w * h * 4 * 4 // 3


def at_most(most):
    """Every picture over `most` pixels wide or tall, smoothly resized down to it."""
    def target(pic):
        w, h = pic.size
        if max(w, h) <= most:
            return None
        k = most / max(w, h)
        return (max(1, round(w * k)), max(1, round(h * k))), Image.LANCZOS
    return target


def exact(pic):
    """A picture of flat colour squares (a palette, 1 Dec: the oak palette is 47 squares of 16 pixels on 128 by 128): the smallest size
    whose nearest pixel copy, blown up again, gives back every pixel. Its distance copies (mipmaps) then match the big picture's own
    smaller ones, so nothing on screen changes."""
    w, h = pic.size
    best = None
    k = 2
    while w % k == 0 and h % k == 0:
        small = pic.resize((w // k, h // k), Image.NEAREST)
        if small.resize((w, h), Image.NEAREST).tobytes() != pic.tobytes():
            break
        best = (w // k, h // k)
        k *= 2
    return (best, Image.NEAREST) if best else None


def shrink(path, gltf, binary, target):
    """Each picture `target` gives a new size for is written again at it; the binary part is rebuilt with the new bytes."""
    new_bytes = {}
    for i, img, pic in pictures(gltf, binary):
        got = target(pic)
        if not got:
            continue
        size, how = got
        small = pic.resize(size, how)
        out = io.BytesIO()
        small.save(out, "PNG", optimize=True)
        new_bytes[img["bufferView"]] = out.getvalue()
        img["mimeType"] = "image/png"
    if not new_bytes:
        return False
    # Rebuild the one binary part: each buffer view keeps its order, with new bytes where a picture changed.
    views = gltf["bufferViews"]
    order = sorted(range(len(views)), key=lambda v: views[v].get("byteOffset", 0))
    out = bytearray()
    for v in order:
        bv = views[v]
        data = new_bytes.get(v) or binary[bv.get("byteOffset", 0):bv.get("byteOffset", 0) + bv["byteLength"]]
        out += b"\0" * ((4 - len(out) % 4) % 4)
        bv["byteOffset"] = len(out)
        bv["byteLength"] = len(data)
        out += data
    gltf["buffers"][0]["byteLength"] = len(out)
    write_glb(path, gltf, bytes(out))
    return True


def main():
    args = sys.argv[1:]
    target, label = None, ""
    if "--shrink" in args:
        k = args.index("--shrink")
        target, label = at_most(int(args[k + 1])), "to " + args[k + 1]
        del args[k:k + 2]
    if "--exact" in args:
        args.remove("--exact")
        target, label = exact, "with no pixel changed"
    folder = os.path.abspath(args[0]) if args else os.path.abspath(ROOT)
    rows = []
    for root, _dirs, files in os.walk(folder):
        for f in files:
            if not f.endswith(".glb"):
                continue
            path = os.path.join(root, f)
            got = read_glb(path)
            if not got:
                continue
            gltf, binary = got
            pics = [(pic.size, pic.mode) for _i, _img, pic in pictures(gltf, binary)]
            if not pics:
                continue
            if target and shrink(path, gltf, binary, target):
                say(f"shrunk {label}: {os.path.relpath(path, folder)}")
                gltf, binary = read_glb(path)
                pics = [(pic.size, pic.mode) for _i, _img, pic in pictures(gltf, binary)]
            rows.append((sum(cost(w, h) for (w, h), _m in pics), os.path.relpath(path, folder), pics))
    rows.sort(reverse=True)
    for c, rel, pics in rows:
        say(f"{c / 1048576:6.1f} MB  {rel}  " + ", ".join(f"{w}x{h}" for (w, h), _m in pics))
    say(f"{len(rows)} models, {sum(r[0] for r in rows) / 1048576:.0f} MB of pictures in the game")


if __name__ == "__main__":
    main()
