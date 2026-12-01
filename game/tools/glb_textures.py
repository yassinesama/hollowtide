#!/usr/bin/env python3
"""The pictures inside every .glb model, and what they cost in the web build (1 Dec, his ask: "reduce the size as much as possible").

Unity's glTF importer (glTFast) keeps a model's pictures uncompressed: 4 bytes a pixel plus a third for the smaller copies it makes
for distance (mipmaps). So a 15 KB palette PNG of 1024 by 1024 costs about 5.6 MB in the game, in every model that carries it.

  python3 -I game/tools/glb_textures.py [folder]             one line per model with pictures, biggest cost first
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


def shrink(path, gltf, binary, most):
    """Every picture over `most` pixels wide or tall is written again smaller; the binary part is rebuilt with the new bytes."""
    new_bytes = {}
    for i, img, pic in pictures(gltf, binary):
        w, h = pic.size
        if max(w, h) <= most:
            continue
        k = most / max(w, h)
        small = pic.resize((max(1, round(w * k)), max(1, round(h * k))), Image.LANCZOS)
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
    most = None
    if "--shrink" in args:
        k = args.index("--shrink")
        most = int(args[k + 1])
        del args[k:k + 2]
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
            if most and shrink(path, gltf, binary, most):
                say(f"shrunk to {most}: {os.path.relpath(path, folder)}")
            rows.append((sum(cost(w, h) for (w, h), _m in pics), os.path.relpath(path, folder), pics))
    rows.sort(reverse=True)
    for c, rel, pics in rows:
        say(f"{c / 1048576:6.1f} MB  {rel}  " + ", ".join(f"{w}x{h}" for (w, h), _m in pics))
    say(f"{len(rows)} models, {sum(r[0] for r in rows) / 1048576:.0f} MB of pictures in the game")


if __name__ == "__main__":
    main()
