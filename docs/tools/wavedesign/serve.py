#!/usr/bin/env python3
"""Serve the abbey wave designer on http://127.0.0.1:8795/ and save what Yassine places.

Usage: serve.py [port]   (make waves)
Map designer at /maps (mapdesign.py): designs saved in content/maps/designs, Build runs shift-content's maker.
Second page: the cast at /cast (cast.py), rebuilt on every open so new pictures from shift-world show at once; its
pictures are served from unity/Logs/cast at /cast-img/<file>. A character picture is a whole game screen with the
character in the middle, so it is served cut to the 600 by 600 square in the middle (no menus, the character fills
the card); all-together.png, together-N.png and any picture asked at s=900 are served whole.
Every page is rebuilt from content on every open, so a change in content shows on a reload. GET /api/load returns content/maps/abbey-waves-design.json
(404 until the first save, and the page then shows the proposal); POST /api/save checks the shape and writes that file,
keeping the previous one as live/abbey-waves-design.prev.json (outside content/, which the build copies into the game), then runs shift-content's abbey map maker (MAKER) so
content/maps/abbey.json is rebuilt at once; the reply says whether the rebuild worked, with the maker's last error line
when it did not. Listens on 127.0.0.1 only.

The live link with the game (agreed with shift-world, 16 Nov), files only, in live/ at the repo root (git ignored):
the game writes live/status.json about once a second and live/results.json (one row per night attempt); the page
writes live/command.json (retry_night), which the game acts on once and deletes. GET /api/live returns the status,
how old it is and the results; POST /api/command writes the command. Every file is written to a temp name and renamed.
"""
import datetime
import http.server
import json
import os
import pathlib
import subprocess
import sys
import time
import uuid

HERE = pathlib.Path(__file__).resolve().parent
ROOT = HERE.parents[2]
PAGE = ROOT / "docs/wave-designer.html"
SAVE = ROOT / "content/maps/abbey-waves-design.json"
MAKER = ["python3", "-I", "-B", "content/hand_maps.py", "abbey"]
LIVE = pathlib.Path(os.environ.get("WAVES_LIVE", ROOT / "live"))  # a test points this at a scratch folder
COMMANDS = {"retry_night", "goto_night", "play_map"}
sys.path.insert(0, str(HERE))
import build  # noqa: E402
import cast  # noqa: E402
import ideas  # noqa: E402
import mapdesign  # noqa: E402


def log(msg):
    print(datetime.datetime.now().strftime("%H:%M:%S"), msg, flush=True)


def check(body):
    assert isinstance(body.get("waves"), list) and body["waves"], "no waves"
    for w in body["waves"]:
        assert isinstance(w.get("night"), int), "a night without a number"
        for r in ("rift_a", "rift_b"):
            for e in w.get(r, []):
                assert isinstance(e.get("enemy"), str) and isinstance(e.get("count"), int) and e["count"] >= 0, "bad row %r" % e


def rebuild_map():
    """Run the abbey map maker. Returns (ok, one plain line)."""
    try:
        r = subprocess.run(MAKER, cwd=ROOT, capture_output=True, text=True, timeout=60)
    except subprocess.TimeoutExpired:
        return False, "the map maker took more than 60 seconds and was stopped"
    if r.returncode == 0:
        return True, "map rebuilt"
    lines = [x.strip() for x in (r.stderr or r.stdout).splitlines() if x.strip()]
    return False, lines[-1] if lines else "the map maker stopped with code %d" % r.returncode


CROP = {}


def cropped(f, side=600, centre=None):
    """The middle square of a 1600 by 900 game screen (character at the centre), kept in memory per file and time.
    side is the square's size in pixels: the page asks 600 for bosses and 380 for everyone else. centre (x, y) is where
    world measured the body in that picture; the square is cut around it and kept inside the picture."""
    key = (str(f), f.stat().st_mtime, side, centre)
    if key not in CROP:
        from io import BytesIO
        from PIL import Image
        im = Image.open(f)
        w, h = im.size
        side = min(side, w, h)
        cx, cy = centre if centre else (w // 2, int(h * 0.48))
        left = min(max(0, cx - side // 2), w - side)
        top = min(max(0, cy - side // 2), h - side)
        box = (left, top, left + side, top + side)
        buf = BytesIO()
        im.crop(box).save(buf, "PNG")
        CROP[key] = buf.getvalue()
    return CROP[key]


def read_json(path):
    try:
        return json.loads(path.read_text())
    except (OSError, ValueError):
        return None


def write_json(path, data):
    path.parent.mkdir(exist_ok=True)
    tmp = path.with_name("." + path.name + ".tmp")
    tmp.write_text(json.dumps(data, indent=1) + "\n")
    tmp.replace(path)


def live():
    status = read_json(LIVE / "status.json")
    age = None
    if status:
        try:
            age = round(time.time() - (LIVE / "status.json").stat().st_mtime, 1)
        except OSError:
            pass
    results = read_json(LIVE / "results.json") or {}
    return {"status": status, "age": age, "results": results.get("attempts", []) if isinstance(results, dict) else results,
            "pending": read_json(LIVE / "command.json")}


class Handler(http.server.BaseHTTPRequestHandler):
    def send(self, code, data, kind="application/json"):
        b = data if isinstance(data, bytes) else data.encode()
        self.send_response(code)
        self.send_header("Content-Type", kind + "; charset=utf-8")
        self.send_header("Content-Length", str(len(b)))
        self.send_header("Cache-Control", "no-store")
        self.end_headers()
        self.wfile.write(b)

    def do_GET(self):
        path, _, query = self.path.partition("?")
        if path in ("/", "/index.html", "/wave-designer.html"):
            # Built fresh from content on every open (19 Nov rule: content JSON is the only source of values).
            try:
                page = build.build()
                PAGE.write_text(page)
            except Exception as e:
                log("wave page failed: %r" % e)
                self.send(500, "<p style='font:16px sans-serif'>The wave designer could not be built: %s</p>" % e, "text/html")
                return
            self.send(200, page, "text/html")
        elif path in ("/cast", "/cast.html"):
            try:
                page = cast.build_page()
                (ROOT / "docs/cast.html").write_text(page)
            except Exception as e:  # show the reason on the page instead of a dead link
                log("cast page failed: %r" % e)
                self.send(500, "<p style='font:16px sans-serif'>The cast page could not be built: %s</p>" % e, "text/html")
                return
            self.send(200, page, "text/html")
        elif path in ("/ideas", "/ideas.html"):
            try:
                page = ideas.build_page()
                (ROOT / "docs/ideas.html").write_text(page)
            except Exception as e:
                log("ideas page failed: %r" % e)
                self.send(500, "<p style='font:16px sans-serif'>The ideas page could not be built: %s</p>" % e, "text/html")
                return
            self.send(200, page, "text/html")
        elif path in ("/maps", "/maps.html"):
            try:
                page = mapdesign.build_page()
                (ROOT / "docs/map-designer.html").write_text(page)
            except Exception as e:
                log("map page failed: %r" % e)
                self.send(500, "<p style='font:16px sans-serif'>The map designer could not be built: %s</p>" % e, "text/html")
                return
            self.send(200, page, "text/html")
        elif path == "/api/map-designs":
            self.send(200, json.dumps({"names": mapdesign.names()}))
        elif path in ("/api/map-design", "/api/map-from"):
            q = dict(x.split("=", 1) for x in query.split("&") if "=" in x)
            try:
                d = mapdesign.load(q.get("name", "")) if path == "/api/map-design" else (
                    mapdesign.from_map(q["map"]) if mapdesign.NAME.match(q.get("map", "")) else None)
            except (OSError, ValueError, KeyError) as e:
                log("map read failed: %r" % e)
                d = None
            self.send(200, json.dumps(d)) if d else self.send(404, '{"error":"no such map"}')
        elif path == "/api/ideas-picks":
            f = LIVE / "ideas-picks.json"
            self.send(200, f.read_bytes() if f.exists() else json.dumps({"version": 1, "picks": {}}))
        elif path.startswith("/cast-img/"):
            name = path[len("/cast-img/"):]
            f = cast.SHOTS / name
            if "/" in name or ".." in name or not name.endswith(".png") or not f.is_file():
                self.send(404, '{"error":"no such picture"}')
            else:
                q = dict(x.split("=", 1) for x in query.split("&") if "=" in x)
                side = max(200, min(900, int(q["s"]))) if q.get("s", "").isdigit() else 600
                try:
                    centre = tuple(int(v) for v in q["c"].split(",")[:2]) if "c" in q else None
                except ValueError:
                    centre = None
                whole = name == "all-together.png" or name.startswith("together-") or side >= 900
                body = f.read_bytes() if whole else cropped(f, side, centre)
                self.send_response(200)
                self.send_header("Content-Type", "image/png")
                self.send_header("Content-Length", str(len(body)))
                self.send_header("Cache-Control", "no-store")
                self.end_headers()
                self.wfile.write(body)
        elif path == "/api/live":
            self.send(200, json.dumps(live()))
        elif path == "/api/load":
            if SAVE.exists():
                self.send(200, SAVE.read_bytes())
            else:
                self.send(404, '{"error":"not saved yet"}')
        else:
            self.send(404, '{"error":"no such page"}')

    def do_POST(self):
        if self.path == "/api/ideas-picks":
            # Yassine's yes / maybe / no on the ideas page, one entry per idea, for shift-game-design to read.
            try:
                body = json.loads(self.rfile.read(int(self.headers.get("Content-Length", 0))))
                assert isinstance(body.get("id"), str) and body["id"], "no idea id"
                assert body.get("pick") in ("yes", "maybe", "no", None), "pick must be yes, maybe, no or empty"
            except (ValueError, AssertionError) as e:
                self.send(400, json.dumps({"error": str(e)}))
                return
            f = LIVE / "ideas-picks.json"
            try:
                cur = json.loads(f.read_text()) if f.exists() else {}
            except ValueError:
                cur = {}
            picks = cur.get("picks", {}) if isinstance(cur, dict) else {}
            now = datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")
            if body["pick"]:
                picks[body["id"]] = {"pick": body["pick"], "name": body.get("name") or body["id"], "at": now}
            else:
                picks.pop(body["id"], None)
            LIVE.mkdir(parents=True, exist_ok=True)
            write_json(f, {"version": 1, "written": now, "picks": picks})
            log("idea %s: %s" % (body["id"], body["pick"] or "cleared"))
            self.send(200, json.dumps({"ok": True, "count": len(picks)}))
            return
        if self.path in ("/api/map-design", "/api/map-build"):
            try:
                body = json.loads(self.rfile.read(int(self.headers.get("Content-Length", 0))))
            except ValueError:
                self.send(400, '{"error":"not JSON"}')
                return
            if self.path == "/api/map-design":
                ok, said = mapdesign.save(body)
                log(("saved map design " + said) if ok else ("map design refused: " + said))
                self.send(200 if ok else 400, json.dumps({"ok": True, "path": said} if ok else {"error": said}))
            else:
                ok, lines = mapdesign.build_map(str(body.get("name", "")))
                log("map build %s: %s" % (body.get("name"), "done" if ok else " | ".join(lines)))
                self.send(200, json.dumps({"ok": ok, "lines": lines}))
            return
        if self.path == "/api/command":
            try:
                body = json.loads(self.rfile.read(int(self.headers.get("Content-Length", 0))))
                assert body.get("do") in COMMANDS, "unknown command"
                if body["do"] == "play_map":   # the map designer's Play: a built map by name, from its first night
                    assert mapdesign.NAME.match(str(body.get("map", ""))), "no map name"
                    assert (ROOT / "content/maps" / (body["map"] + ".json")).exists(), "that map is not built yet"
                    body["night"] = 0
                assert isinstance(body.get("night"), int), "no night"
            except (ValueError, AssertionError) as e:
                self.send(400, json.dumps({"error": str(e)}))
                return
            cmd = {"version": 1, "id": uuid.uuid4().hex[:12], "written": datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"),
                   "do": body["do"], "map": body["map"] if body["do"] == "play_map" else "abbey", "night": body["night"], "reload": bool(body.get("reload"))}
            write_json(LIVE / "command.json", cmd)
            log("asked the game: %s %s night %d, reload %s (id %s)" % (cmd["do"], cmd["map"], cmd["night"], cmd["reload"], cmd["id"]))
            self.send(200, json.dumps(cmd))
            return
        if self.path != "/api/save":
            self.send(404, '{"error":"no such page"}')
            return
        try:
            body = json.loads(self.rfile.read(int(self.headers.get("Content-Length", 0))))
            check(body)
        except (ValueError, AssertionError) as e:
            log("save refused: %s" % e)
            self.send(400, json.dumps({"error": str(e)}))
            return
        if SAVE.exists():
            # The backup lives in the git ignored live folder: the build copies every content/**/*.json into the game.
            LIVE.mkdir(parents=True, exist_ok=True)
            (LIVE / "abbey-waves-design.prev.json").write_bytes(SAVE.read_bytes())
        SAVE.write_text(json.dumps(body, indent=1) + "\n")
        log("saved %d nights to %s" % (len(body["waves"]), SAVE))
        log("rebuilding the abbey map")
        built, line = rebuild_map()
        log(("map rebuilt" if built else "map rebuild failed: " + line))
        self.send(200, json.dumps({"ok": True, "path": str(SAVE), "map": built, "mapLine": line}))

    def log_message(self, fmt, *args):
        pass


def main():
    port = int(sys.argv[1]) if len(sys.argv) > 1 else 8795
    PAGE.write_text(build.build())
    log("built %s" % PAGE)
    log("open http://127.0.0.1:%d/" % port)
    http.server.ThreadingHTTPServer(("127.0.0.1", port), Handler).serve_forever()


if __name__ == "__main__":
    main()
