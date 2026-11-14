#!/usr/bin/env python3
"""Print docs/belts-and-routers.html: how belts and routers work, for Yassine, pictures first (14 Nov 2026).

Usage: build_belts.py <output html> [--artifact]
Sources: docs/DESIGN.md, 14 Nov sections (the belt principle, what he draws wins over routers, the list of his builds,
routers get a deep review), and the read only router review of 14 Nov against sim 7b38de6. Nothing was run for this page.
--artifact writes the page without doctype, html, head and body, for publishing as a claude.ai artifact.
"""
import html
import sys

E = html.escape
ARTIFACT = "--artifact" in sys.argv
FIRST = "--first" in sys.argv   # only the today against proposed rows and the two questions

BG, CARD, DIM, LINE, TXT, WHITE = "#0f1216", "#1c2128", "#39414c", "#6b7480", "#aab2bc", "#e6e8eb"
RED, GREEN, AMBER, BLUE, TEAL, PURPLE, STONE = "#e05a48", "#3fbf6a", "#d9a441", "#5aa0e0", "#2fb59a", "#b07ee8", "#9aa3ad"
BELT, BELT_EDGE, ITEM, TREE = "#3a2f1c", "#8a6a34", "#f0c060", "#2f7a3e"
C = 22   # one tile, in drawing units
DIRS = {"E": (1, 0), "W": (-1, 0), "N": (0, -1), "S": (0, 1)}
FONT = "-apple-system,Helvetica,Arial,sans-serif"


class G:
    """One drawing on a tile grid: cols by rows tiles, everything placed in tile coordinates."""

    def __init__(self, cols, rows, grid=True):
        self.cols, self.rows, self.parts = cols, rows, []
        if grid:
            for i in range(cols + 1):
                self.parts.append(f'<line x1="{i * C}" y1="0" x2="{i * C}" y2="{rows * C}" stroke="#1e242c" stroke-width="1"/>')
            for j in range(rows + 1):
                self.parts.append(f'<line x1="0" y1="{j * C}" x2="{cols * C}" y2="{j * C}" stroke="#1e242c" stroke-width="1"/>')

    def add(self, s):
        self.parts.append(s)
        return self

    def svg(self):
        w, h = self.cols * C, self.rows * C
        return f'<svg viewBox="-4 -4 {w + 8} {h + 8}" class="dr" role="img"><rect x="-4" y="-4" width="{w + 8}" height="{h + 8}" rx="6" fill="{BG}"/>{"".join(self.parts)}</svg>'

    # ---- pieces ----
    def tile(self, x, y, din, dout, col=BELT_EDGE, fill=BELT, ghost=False, op=1.0):
        cx, cy = (x + 0.5) * C, (y + 0.5) * C
        ix, iy = cx - DIRS[din][0] * C / 2, cy - DIRS[din][1] * C / 2
        ox, oy = cx + DIRS[dout][0] * C / 2, cy + DIRS[dout][1] * C / 2
        dash = ' stroke-dasharray="3 2"' if ghost else ""
        f = "none" if ghost else fill
        self.add(f'<g opacity="{op}"><rect x="{x * C + 1.5}" y="{y * C + 1.5}" width="{C - 3}" height="{C - 3}" rx="3" fill="{f}" stroke="{col}" stroke-width="1.3"{dash}/>')
        if din == dout:
            self.add(f'<path d="M{ix},{iy} L{ox},{oy}" stroke="{col}" stroke-width="1.6" fill="none"/>')
        else:
            self.add(f'<path d="M{ix},{iy} Q{cx},{cy} {ox},{oy}" stroke="{col}" stroke-width="1.6" fill="none"/>')
        # chevron near the exit edge
        dx, dy = DIRS[dout]
        hx, hy = cx + dx * C * 0.36, cy + dy * C * 0.36
        px, py = -dy, dx
        a = (hx - dx * 5 + px * 4, hy - dy * 5 + py * 4)
        b = (hx - dx * 5 - px * 4, hy - dy * 5 - py * 4)
        self.add(f'<polyline points="{a[0]:.1f},{a[1]:.1f} {hx:.1f},{hy:.1f} {b[0]:.1f},{b[1]:.1f}" stroke="{col}" stroke-width="1.8" fill="none" stroke-linecap="round" stroke-linejoin="round"/></g>')
        return self

    def line(self, pts, din=None, dout=None, **kw):
        """A belt line through tiles pts; din is how it enters the first tile, dout how it leaves the last."""
        def d(a, b):
            return {(1, 0): "E", (-1, 0): "W", (0, -1): "N", (0, 1): "S"}[(b[0] - a[0], b[1] - a[1])]
        for i, p in enumerate(pts):
            i_dir = d(pts[i - 1], p) if i > 0 else (din or d(p, pts[1]))
            o_dir = d(p, pts[i + 1]) if i < len(pts) - 1 else (dout or i_dir)
            self.tile(p[0], p[1], i_dir, o_dir, **kw)
        return self

    def box(self, x, y, w, h, label, col=STONE, txt=BG, op=1.0, outline=False):
        f = "none" if outline else col
        s = f' stroke="{col}" stroke-width="1.6"' if outline else ""
        self.add(f'<g opacity="{op}"><rect x="{x * C + 2}" y="{y * C + 2}" width="{w * C - 4}" height="{h * C - 4}" rx="4" fill="{f}"{s}/>')
        self.add(self._t((x + w / 2) * C, (y + h / 2) * C + 3.5, label, txt if not outline else col, 9, weight=700) + "</g>")
        return self

    def door(self, x, y, side, col=GREEN):
        """A small entry mark on the edge of tile x, y, on side N, S, E or W."""
        cx, cy = (x + 0.5) * C, (y + 0.5) * C
        dx, dy = DIRS[side]
        ex, ey = cx + dx * (C / 2 - 2), cy + dy * (C / 2 - 2)
        w, h = (8, 3) if dy else (3, 8)
        return self.add(f'<rect x="{ex - w / 2}" y="{ey - h / 2}" width="{w}" height="{h}" rx="1" fill="{col}"/>')

    def router(self, x, y, col=PURPLE, op=1.0, label=None):
        cx, cy, r = (x + 0.5) * C, (y + 0.5) * C, C * 0.46
        self.add(f'<polygon points="{cx},{cy - r} {cx + r},{cy} {cx},{cy + r} {cx - r},{cy}" fill="#2a2140" stroke="{col}" stroke-width="1.8" opacity="{op}"/>')
        if label:
            self.add(self._t(cx, cy + 3, label, col, 7.5, weight=700))
        return self

    def item(self, fx, fy, col=ITEM, r=3.6):
        return self.add(f'<circle cx="{fx * C:.1f}" cy="{fy * C:.1f}" r="{r}" fill="{col}" stroke="{BG}" stroke-width="1"/>')

    def tree(self, x, y):
        cx, cy = (x + 0.5) * C, (y + 0.5) * C
        return self.add(f'<circle cx="{cx}" cy="{cy}" r="{C * 0.38}" fill="{TREE}"/><circle cx="{cx - 2}" cy="{cy - 2}" r="{C * 0.18}" fill="#3f9a52"/>')

    def press(self, fx, fy, label="press", col=WHITE):
        self.add(f'<circle cx="{fx * C}" cy="{fy * C}" r="6.5" fill="none" stroke="{col}" stroke-width="1.8"/><circle cx="{fx * C}" cy="{fy * C}" r="2" fill="{col}"/>')
        return self.text(fx, fy - 0.45, label, col, 8)

    def release(self, fx, fy, label="let go", col=WHITE):
        self.add(f'<rect x="{fx * C - 5}" y="{fy * C - 5}" width="10" height="10" rx="2" fill="none" stroke="{col}" stroke-width="1.8"/>')
        return self.text(fx, fy + 0.75, label, col, 8)

    def cursor(self, fx, fy, col=WHITE):
        x, y = fx * C, fy * C
        return self.add(f'<polygon points="{x},{y} {x},{y + 13} {x + 3.5},{y + 9.5} {x + 6.5},{y + 15} {x + 8.5},{y + 14} {x + 5.5},{y + 8.5} {x + 10},{y + 8.5}" fill="{col}" stroke="{BG}" stroke-width="1"/>')

    def cross(self, fx, fy, col=RED, s=5):
        x, y = fx * C, fy * C
        return self.add(f'<path d="M{x - s},{y - s} L{x + s},{y + s} M{x + s},{y - s} L{x - s},{y + s}" stroke="{col}" stroke-width="2.4" stroke-linecap="round"/>')

    def arrow(self, x1, y1, x2, y2, col=WHITE, dash=False, w=1.6):
        import math
        X1, Y1, X2, Y2 = x1 * C, y1 * C, x2 * C, y2 * C
        a = math.atan2(Y2 - Y1, X2 - X1)
        h1 = (X2 - 6 * math.cos(a - 0.45), Y2 - 6 * math.sin(a - 0.45))
        h2 = (X2 - 6 * math.cos(a + 0.45), Y2 - 6 * math.sin(a + 0.45))
        d = ' stroke-dasharray="3 3"' if dash else ""
        return self.add(f'<line x1="{X1:.1f}" y1="{Y1:.1f}" x2="{X2:.1f}" y2="{Y2:.1f}" stroke="{col}" stroke-width="{w}"{d} stroke-linecap="round"/>'
                        f'<polygon points="{X2:.1f},{Y2:.1f} {h1[0]:.1f},{h1[1]:.1f} {h2[0]:.1f},{h2[1]:.1f}" fill="{col}"/>')

    def path(self, d_tiles, col=WHITE, dash=True, w=1.4):
        """A free line through tile coordinates, for the mouse path."""
        pts = " ".join(f"{x * C:.1f},{y * C:.1f}" for x, y in d_tiles)
        dd = ' stroke-dasharray="2 3"' if dash else ""
        return self.add(f'<polyline points="{pts}" fill="none" stroke="{col}" stroke-width="{w}"{dd} stroke-linecap="round" stroke-linejoin="round"/>')

    def text(self, fx, fy, s, col=TXT, size=8.5, anchor="middle", weight=400):
        return self.add(self._t(fx * C, fy * C, s, col, size, anchor, weight))

    def words(self, fx, fy, s, col=RED, w=None):
        w = w or len(s) * 4.6 + 12
        x, y = fx * C - w / 2, fy * C - 8
        self.add(f'<rect x="{x:.1f}" y="{y:.1f}" width="{w:.1f}" height="16" rx="5" fill="#000" stroke="{col}" stroke-width="1.2"/>')
        return self.text(fx, fy + 0.15, s, col, 8)

    @staticmethod
    def _t(x, y, s, c, size, anchor="middle", weight=400):
        return f'<text x="{x:.1f}" y="{y:.1f}" fill="{c}" font-size="{size}" font-weight="{weight}" text-anchor="{anchor}" font-family="{FONT}">{E(s)}</text>'


def tip(text, pop, cls=""):
    return f'<span class="tip {cls}" tabindex="0">{text}<span class="pop">{pop}</span></span>'


def panel(g, line, detail, mark=None, colour=None):
    m = f'<span class="badge" style="background:{colour}">{E(mark)}</span>' if mark else ""
    return f'<div class="panel">{g.svg()}<div class="cap">{m}{tip(E(line), E(detail))}</div></div>'


# ---------------- 1. drawing a belt ----------------

def p_flow():
    g = G(7, 4)
    g.line([(1, 2), (2, 2), (3, 2), (4, 2), (5, 2)])
    g.press(1.5, 2.5).release(5.5, 2.5)
    return panel(g, "It flows from where you press to where you let go.",
                 "Always. No router or building next to it flips it or turns it round. The preview and the result are the same computation, so what the ghost shows is what gets laid (DESIGN.md, 14 Nov, what he draws wins).")


def p_corner_out():
    g = G(6, 5)
    g.box(0, 2, 2, 2, "mine")
    g.line([(2, 3), (2, 2), (2, 1), (2, 0)], din="E")
    g.text(4.3, 3.3, "a real corner", GREEN, 8.5, weight=700)
    g.arrow(3.3, 3.1, 2.75, 3.1, GREEN)
    return panel(g, "Out of a building, the first tile is a real corner.",
                 "The mine pushes east into the first tile, the line then goes north. That first tile turns, and it is drawn as a curve. Cases 1, 9, 10 and 19 of your builds.")


def p_lock():
    g = G(9, 6)
    g.box(0, 0, 9, 1, "towers", STONE)
    g.line([(0, 2), (1, 2), (1, 1)], din="E", dout="N", col=GREEN, fill="#1f3524")
    g.line([(2, 1), (2, 2), (3, 2), (3, 1)], din="S", dout="N", col=GREEN, fill="#1f3524")
    g.text(2.2, 3.2, "near: turns after 1 tile", GREEN, 8, weight=700)
    g.line([(0, 5), (1, 5), (2, 5), (3, 5), (4, 5), (5, 5), (6, 5), (7, 5), (8, 5)])
    g.path([(0.5, 5.5), (2.5, 5.5), (2.8, 4.6), (3.5, 4.6), (3.6, 5.5), (8.5, 5.5)])
    g.text(6.2, 4.3, "open ground: a 1 tile wobble is ignored", AMBER, 8, weight=700)
    return panel(g, "Turns lock after 1 tile near anything built, after 2 in the open.",
                 "Near a building, tower, router, belt, wall, tree, rock, cliff or water (2 tiles or closer), a turn counts after 1 tile, so you can zigzag between towers. In open ground it needs 2 tiles, so a shaky mouse still gives a straight line (dotted: your mouse). Once you make one 1 tile turn in a drag, the rest of that drag stays precise. Resting a quarter second on the side tile also locks it. Case 18.")


def p_entry():
    g = G(8, 6)
    g.box(4, 1, 3, 3, "Hearthfire", AMBER)
    for x, y, s in ((5, 1, "N"), (4, 2, "W"), (6, 2, "E"), (5, 3, "S")):
        g.door(x, y, s, DIM)
    g.door(5, 3, "S", GREEN)
    g.line([(0, 4), (1, 4), (2, 4), (3, 4), (4, 4), (5, 4)], dout="N", ghost=True, col=GREEN)
    g.cursor(5.7, 4.6)
    g.text(2.2, 1.2, "4 free entries", TXT, 8)
    g.text(2.2, 5.6, "the ghost goes to the nearest one", GREEN, 8, weight=700)
    return panel(g, "Let go on a building: the line takes the free entry nearest your cursor.",
                 "Move the cursor around the building and the ghost follows it from entry to entry. Let go and it lays exactly what the ghost showed. Case 5 (one press, four cursor spots, four entries).")


def p_block():
    g = G(8, 6)
    g.box(6, 1, 2, 2, "forge", STONE)
    g.tree(3, 1)
    g.path([(0.5, 1.5), (6.2, 1.5)])
    g.line([(0, 1), (1, 1), (2, 1), (2, 2), (3, 2), (4, 2), (4, 1), (5, 1)], dout="E", col=GREEN, fill="#1f3524")
    g.text(3.2, 3.4, "around the tree", GREEN, 8, weight=700)
    g.tree(3, 4).tree(3, 5).tree(4, 4).tree(4, 5).tree(4, 3)
    g.line([(0, 5), (1, 5), (2, 5)])
    g.cross(2.9, 5.5)
    g.text(6.4, 4.3, "no way round:", RED, 8, weight=700)
    g.text(6.4, 5.0, "it stops, and", RED, 8)
    g.text(6.4, 5.7, "says why", RED, 8)
    return panel(g, "Something in the way: it walks around it, or stops and says why.",
                 "Your path is kept up to the blocker, then the shortest way around it to a free entry. If there is no way, the line stops before it and the screen says why in words, never a silent half belt. Cases 2 and 3.")


# ---------------- 2. existing belts ----------------

def p_redraw():
    g = G(7, 4)
    g.line([(0, 1), (1, 1), (2, 1), (3, 1), (4, 1), (5, 1), (6, 1)], op=0.25)
    g.line([(1, 1), (1, 2), (2, 2), (3, 2), (4, 2), (5, 2), (5, 1), (6, 1)], col=GREEN, fill="#1f3524")
    g.press(1.5, 1.5, "press on it", WHITE)
    return panel(g, "Pressed on a belt: you redraw it.",
                 "Pressing on an existing belt says you are aiming at it, so the new line replaces those tiles (the faded line is the old one).")


def p_join():
    g = G(7, 5)
    g.line([(0, 3), (1, 3), (2, 3), (3, 3), (4, 3), (5, 3), (6, 3)])
    g.line([(3, 0), (3, 1), (3, 2)], dout="S", col=GREEN, fill="#1f3524")
    g.release(3.5, 3.5, "let go on it")
    g.item(3.5, 1.5).item(1.5, 3.5).item(4.8, 3.5)
    return panel(g, "Let go on a belt: you join it, from the side.",
                 "A line that ends on another line merges into it from the side. The old line keeps its direction; your items slip in between its items.")


def p_bridge():
    g = G(7, 5)
    g.line([(0, 2), (1, 2), (2, 2), (3, 2), (4, 2), (5, 2), (6, 2)])
    g.line([(3, 0), (3, 1)], dout="S", col=GREEN, fill="#1f3524")
    g.tile(3, 2, "S", "S", col=BLUE, fill="none")
    g.line([(3, 3), (3, 4)], din="S", col=GREEN, fill="#1f3524")
    g.text(5.0, 1.0, "bridge", BLUE, 8.5, weight=700)
    g.arrow(4.6, 1.2, 3.75, 2.1, BLUE)
    return panel(g, "Not aimed at it: a new line bridges straight across.",
                 "The old belt keeps running underneath, nothing about it changes. Case 21: running along an old belt with the mouse no longer counts as aiming at it.")


def p_beside():
    g = G(7, 5)
    g.box(0, 0, 2, 2, "combiner", STONE)
    g.box(5, 2, 2, 3, "Hearthfire", AMBER)
    g.line([(2, 1), (3, 1), (4, 1), (4, 2), (4, 3)], din="E", dout="E")
    g.line([(1, 2), (1, 3), (1, 4), (2, 4), (3, 4), (4, 4)], din="S", dout="E", col=GREEN, fill="#1f3524")
    g.text(2.5, 3.2, "new, beside", GREEN, 8, weight=700)
    return panel(g, "Or it goes beside the old line, to another free entry.",
                 "Case 4: the new line from the combiner to the Hearthfire used to be laid on top of the old one. Now it runs beside it and uses another entry.")


def p_stop():
    g = G(7, 4)
    g.line([(0, 2), (1, 2), (2, 2), (3, 2), (4, 2), (5, 2), (6, 2)])
    g.line([(3, 0)], din="S", dout="S", col=GREEN, fill="#1f3524")
    g.cross(3.5, 1.5)
    g.words(3.5, 3.4, "Cannot lay over this belt", RED, 118)
    return panel(g, "Or it stops before it, with words.",
                 "When neither a bridge nor a way beside works, the line stops before the old belt and the screen says why. The old belt is never cut or turned.")


# ---------------- 3. what feeds what ----------------

def p_feeds():
    g = G(7, 3)
    g.box(0, 0, 2, 3, "M", STONE)
    g.door(1, 1, "E")
    g.line([(2, 1), (3, 1), (4, 1), (5, 1), (6, 1)], din="E")
    g.item(2.5, 1.5).item(4.0, 1.5).item(5.5, 1.5)
    return panel(g, "M ----  feeds.", "A belt that starts at the building and runs away from it is fed by it. This is one of the two narrow exceptions you asked for (the belt principle, 14 Nov).", "feeds", GREEN)


def p_nofeed():
    g = G(7, 4)
    g.box(0, 0, 2, 3, "M", STONE)
    g.line([(2, 0), (2, 1), (2, 2), (2, 3)], din="S")
    g.cross(3.4, 1.5)
    g.text(5.0, 1.6, "nothing", RED, 8.5, weight=700)
    return panel(g, "M |  does not feed.", "A belt that only passes beside the building is left alone: placing a building never changes a belt that is already there.", "no", RED)


def p_dragfeed():
    g = G(7, 4)
    g.box(0, 0, 2, 3, "M", STONE)
    g.line([(2, 0), (2, 1)], din="S", dout="S")
    g.tile(2, 1, "E", "S", col=GREEN, fill="#1f3524")
    g.line([(2, 2), (2, 3)], din="S")
    g.press(1.0, 1.5, "press")
    g.arrow(1.3, 1.5, 2.3, 1.5, WHITE, True)
    g.item(2.5, 2.5).item(2.5, 3.6)
    return panel(g, "Until you drag from the building onto it.",
                 "Press on the building and drag onto the belt: now you aimed at it, so that tile becomes a corner that takes the building's items from the side. Cases 1, 9, 10, 19.", "now feeds", GREEN)


# ---------------- 4. routers today ----------------

def router_scene(g, op_out=1.0):
    g.line([(0, 2), (1, 2)], din="E")
    g.router(2, 2)
    g.line([(3, 2), (4, 2)], din="E", op=op_out)
    g.line([(2, 1), (2, 0)], din="N", op=op_out)
    return g


def p_today_1():
    g = router_scene(G(5, 5))
    g.item(1.9, 2.5)
    g.text(2.5, 4.4, "an item comes in", TXT, 8.5)
    return panel(g, "1. An item comes in.", "From the west belt into the router. Routers run before belts each tick, so the item waits one tick at the belt end before it is pulled in (a small hitch every time).", "today", AMBER)


def p_today_2():
    g = router_scene(G(5, 5))
    g.item(2.3, 2.5)
    g.arrow(2.6, 2.5, 3.6, 2.5, GREEN)
    g.text(2.5, 4.4, "exit chosen at the door: east", GREEN, 8.5, weight=700)
    return panel(g, "2. Its exit is picked at the door.", "The router picks an exit the moment it takes the item in, by turns, and the item slides toward it.", "today", AMBER)


def p_today_3():
    g = router_scene(G(5, 5))
    g.box(4, 0, 1, 1, "", STONE, op=0.9)
    g.text(3.4, 0.55, "new", STONE, 7.5)
    g.item(2.85, 2.5, RED, 3)
    g.item(2.5, 1.2)
    g.arrow(2.85, 2.3, 2.6, 1.55, RED, True)
    g.text(2.5, 4.4, "built anywhere: exit wiped", RED, 8.5, weight=700)
    return panel(g, "3. Jump one: something is built anywhere on the map.",
                 "Any change to the layout makes every router on the map recompute its sides, and that wipes the exit of every item inside. The item picks again, gets north, and appears on the north belt from the east edge: a jump. Defect 1 of the review.", "teleport", RED)


def p_today_4():
    g = router_scene(G(5, 5))
    g.item(3.15, 2.5, ITEM, 3.2)
    g.item(2.85, 2.5, RED, 3)
    g.item(2.5, 1.2)
    g.arrow(2.85, 2.3, 2.6, 1.55, RED, True)
    g.text(2.5, 4.4, "east full for one tick", RED, 8.5, weight=700)
    return panel(g, "4. Jump two: the exit is full for an instant.",
                 "If the east belt has no room in that exact tick, the item is handed at the edge to any other exit with room. It jumps from the east edge onto the north belt. Defect 2 of the review.", "teleport", RED)


def anim_today():
    g = router_scene(G(5, 5))
    # one item: in from the west, toward east, then a jump onto the north belt (two key times almost together)
    xs = [0.2, 2.5, 2.9, 2.5, 2.5, 2.5]
    ys = [2.5, 2.5, 2.5, 1.5, 0.2, 0.2]
    kt = "0;0.4;0.55;0.56;0.95;1"
    g.add(f'<circle r="4" fill="{ITEM}" stroke="{BG}" stroke-width="1"><animate attributeName="cx" dur="3.2s" repeatCount="indefinite" values="{";".join(str(x * C) for x in xs)}" keyTimes="{kt}"/>'
          f'<animate attributeName="cy" dur="3.2s" repeatCount="indefinite" values="{";".join(str(y * C) for y in ys)}" keyTimes="{kt}"/></circle>')
    g.text(2.5, 4.4, "watch the jump", RED, 8.5, weight=700)
    return panel(g, "Today, moving.", "One item heads east, then lands on the north belt without travelling there. This is what you saw in play.", "today", AMBER)


DEFECTS = [
    ("Exit re-rolled after a change anywhere", "confirmed by reading", "Any layout change, even far away, wipes the exit of every item inside every router; the item picks again but keeps sliding to the old spot, then jumps. Your teleport."),
    ("Exit switched when full for one tick", "confirmed by reading", "An exit with no room in that exact tick hands the item to another exit at the edge. The other teleport."),
    ("Arrows and card do not match the real flow", "confirmed by reading", "The arrows come from a separate calculation that never draws a router to router link. The card shows a tower's \"0 of 10\" instead of what is inside (2 at most)."),
    ("A column of routers goes dead", "confirmed by reading, not run", "Direction marks spread to every router along a row both ways. With one belt leaving north and one south, every router gets both marks and none passes to its neighbour. Likely your five arrow towers (case 6)."),
    ("A hitch on entry", "confirmed by reading", "The router pulls an item one tick late and drops the leftover distance, so each item stands still about one tick per router. The stripes flicker."),
    ("Router slower than a belt", "suspicion", "A half second pause after giving to a building, and intake in whole ticks, may pass fewer than 2 items a second."),
    ("Ghost differs from the result", "confirmed by reading", "The code that joins line ends to routers runs only when the line is laid, never in the preview. It also bends a loose end into a router it was not aimed at."),
    ("A remembered way follows the router", "suspicion", "A stored direction is never deleted."),
    ("One item drawn sliding into another", "low suspicion", "Belt item slots may be reused in the same tick, so the screen draws a slide between two different items."),
]


# ---------------- 5. proposal ----------------

def anim_proposal():
    g = G(5, 5)
    g.line([(0, 2), (1, 2)], din="E")
    g.router(2, 2)
    g.line([(3, 2), (4, 2)], din="E")
    g.line([(2, 1), (2, 0)], din="N")
    period, n = 4.0, 8
    for k in range(n):
        east = k % 2 == 0
        xs = [0.0, 2.5, 5.0] if east else [0.0, 2.5, 2.5]
        ys = [2.5, 2.5, 2.5] if east else [2.5, 2.5, 0.0]
        begin = -k * period / n * 2 / 2
        g.add(f'<circle r="3.6" fill="{ITEM}" stroke="{BG}" stroke-width="1" cx="-50" cy="-50">'
              f'<animate attributeName="cx" dur="{period}s" begin="{begin:.2f}s" repeatCount="indefinite" values="{";".join(str(x * C) for x in xs)}" keyTimes="0;0.5;1"/>'
              f'<animate attributeName="cy" dur="{period}s" begin="{begin:.2f}s" repeatCount="indefinite" values="{";".join(str(y * C) for y in ys)}" keyTimes="0;0.5;1"/></circle>')
    g.text(2.5, 4.4, "east, north, east...", GREEN, 8.5, weight=700)
    return panel(g, "Proposed, moving: even spacing, no stops, exits take turns.",
                 "Items keep belt speed and belt spacing through the router: a router passes exactly what a belt does. The half second pause is removed.", "proposal", BLUE)


def p_prop_middle():
    g = G(5, 5)
    g.line([(0, 2), (1, 2)], din="E")
    g.router(2, 2)
    g.line([(3, 2), (4, 2)], din="E")
    g.line([(2, 1), (2, 0)], din="N")
    g.item(2.5, 2.5, GREEN, 4)
    g.add(f'<circle cx="{2.5 * C}" cy="{2.5 * C}" r="9" fill="none" stroke="{GREEN}" stroke-width="1.4" stroke-dasharray="2 2"/>')
    g.arrow(2.75, 2.5, 3.7, 2.5, GREEN)
    g.text(2.5, 4.4, "chosen once, in the middle", GREEN, 8.5, weight=700)
    return panel(g, "The exit is chosen once, in the middle, and never changed.",
                 "Only among exits that can take the item by the time it gets there. If none can, it waits in the middle. A change to the layout keeps each item's exit, matched by side; only if that side is gone does the item go back to the middle and choose again.", "proposal", BLUE)


def p_prop_skip():
    g = G(5, 5)
    g.line([(0, 2), (1, 2)], din="E")
    g.router(2, 2)
    g.line([(3, 2), (4, 2)], din="E")
    for fx in (3.2, 3.55, 3.9, 4.25, 4.6):
        g.item(fx, 2.5, RED, 2.6)
    g.line([(2, 1), (2, 0)], din="N")
    g.item(2.5, 1.4)
    g.text(4.0, 3.3, "full: skipped", RED, 8, weight=700)
    g.text(2.5, 4.4, "goes where there is room", GREEN, 8.5, weight=700)
    return panel(g, "A full exit is skipped. Entries take turns too.",
                 "Exits take turns among those that can take an item, so a full one is passed over until it has room. When several belts come in, they take turns among those that have an item ready.", "proposal", BLUE)


def p_prop_sides():
    g = G(5, 5)
    g.line([(0, 2), (1, 2)], din="E")
    g.router(2, 2)
    g.line([(2, 1), (2, 0)], din="N")
    g.line([(2, 3), (2, 4)], din="N")
    g.text(0.9, 1.5, "in", GREEN, 8, weight=700)
    g.text(1.4, 0.7, "out", AMBER, 8, weight=700)
    g.text(1.4, 3.8, "in", GREEN, 8, weight=700)
    g.cross(3.5, 2.5, DIM, 4)
    g.text(4.1, 1.6, "nothing:", TXT, 7.5)
    g.text(4.1, 2.0, "closed", TXT, 7.5)
    return panel(g, "Its sides are exactly the belts touching it.",
                 "A belt drawn into it is an entry, a belt drawn out of it is an exit, nothing is closed. It re-reads them whenever a belt touching it is laid, removed or replaced (case 7), and never turns a belt round.", "proposal", BLUE)


def p_prop_card():
    g = G(5, 5, grid=False)
    g.add(f'<rect x="8" y="14" width="{5 * C - 16}" height="{3 * C + 6}" rx="8" fill="#232932" stroke="{LINE}" stroke-width="1"/>')
    g.router(0.6, 1.0)
    g.text(1.9, 1.75, "Router", WHITE, 10, "start", 700)
    g.text(0.6, 2.75, "1 of 2 inside", GREEN, 11, "start", 700)
    g.text(0.6, 3.5, "today it says 0 of 10", RED, 8, "start")
    return panel(g, "Its card says what is inside: 1 of 2.",
                 "A router holds 2 items at most. Today the card shows a tower's \"0 of 10\". The arrows and the card will read the same links that move the items, and the line ghost runs the same join code as the build.", "proposal", BLUE)


# ---------------- today against proposed ----------------

def p_hitch_today():
    g = G(5, 5)
    g.line([(0, 2), (1, 2)], din="E")
    g.router(2, 2)
    g.box(3, 1, 2, 3, "tower", STONE)
    g.item(1.85, 2.5)
    g.add(f'<circle cx="{1.85 * C}" cy="{2.5 * C}" r="8" fill="none" stroke="{RED}" stroke-width="1.4"/>')
    g.text(1.5, 1.4, "stops 1 tick", RED, 8, weight=700)
    g.text(2.5, 4.6, "then a 0.5 s rest after each item", RED, 8, weight=700)
    return panel(g, "Items stop at every router, and rest after feeding a building.",
                 "The router pulls an item one tick late and loses the leftover distance, so each item stands still about one tick per router; stripes flicker. After giving to a building it takes nothing for half a second, so it may pass fewer than 2 items a second (suspicion, not measured).", "today", AMBER)


def column(g, proposed):
    g.line([(0, 3), (1, 3)], din="E")
    for y in range(1, 6):
        g.router(2, y)
        g.box(3, y, 1, 1, "T", STONE)
    g.line([(2, 0)], din="N")
    g.line([(2, 6)], din="S")
    if proposed:
        for y in (1, 2, 4, 5):
            g.item(3.5, y + 0.5)
        for y0, y1 in ((3, 2), (2, 1), (3, 4), (4, 5)):
            g.arrow(2.5, y0 + 0.5 + (y1 - y0) * 0.3, 2.5, y1 + 0.5 - (y1 - y0) * 0.25, GREEN, w=1.3)
        g.item(2.5, 0.5).item(2.5, 6.5)
        g.text(5.6, 3.6, "one way", GREEN, 8, weight=700)
        g.text(5.6, 4.2, "per pair", GREEN, 8, weight=700)
    else:
        g.item(3.5, 3.5)
        for y in (1, 2, 4, 5):
            g.cross(4.4, y + 0.5, RED, 3.5)
        g.text(5.8, 3.6, "only the", RED, 8, weight=700)
        g.text(5.8, 4.2, "middle fed", RED, 8, weight=700)
    return g


def p_column_today():
    return panel(column(G(7, 7), False), "A row of routers goes dead.",
                 "Each router's direction marks spread to every router along the row, both ways. With one belt leaving north and one south, every router gets both marks and none passes to its neighbour: only the middle tower is fed. Likely your five arrow towers (case 6). Confirmed by reading, not run.", "today", AMBER)


def p_column_prop():
    return panel(column(G(7, 7), True), "One direction per pair of routers.",
                 "Each pair of touching routers passes one way only, set by how you placed them (question 2 below). The items spread from the middle out to every tower.", "proposal", BLUE)


def p_card_today():
    g = G(5, 5, grid=False)
    g.add(f'<rect x="8" y="14" width="{5 * C - 16}" height="{3 * C + 6}" rx="8" fill="#232932" stroke="{LINE}" stroke-width="1"/>')
    g.router(0.6, 1.0)
    g.text(1.9, 1.75, "Router", WHITE, 10, "start", 700)
    g.text(0.6, 2.75, "0 of 10 inside", RED, 11, "start", 700)
    g.text(0.6, 3.5, "a tower's number", RED, 8, "start")
    g.router(1, 4.1, op=0.9).router(2, 4.1, op=0.9)
    g.text(3.3, 4.75, "no arrow", RED, 8, "start", 700)
    return panel(g, "Arrows and card do not match what moves.",
                 "The arrows come from a separate calculation that never draws a router to router link, though items do pass. The card shows the tower hopper reading \"0 of 10\", not what the router holds (2 at most).", "today", AMBER)


def p_overwrite_today():
    g = G(7, 4)
    g.line([(0, 2), (1, 2), (2, 2)], op=0.9)
    g.line([(3, 2), (4, 2), (5, 2), (6, 2)], op=0.25)
    g.line([(3, 0), (3, 1), (3, 2), (4, 2), (5, 2), (6, 2)], col=RED, fill="#3a1d1a")
    g.text(4.9, 3.5, "old head overwritten", RED, 8, weight=700)
    return panel(g, "A new line runs along an old belt and overwrites it.",
                 "Case 21: \"the ghost went over and overwrote an existing belt. That is exactly what I do not want.\" Running along it with the mouse counted as aiming at it.", "today", AMBER)


def p_flip_today():
    g = G(7, 4)
    g.router(4, 1)
    g.line([(5, 1), (6, 1)], din="E")
    g.tile(3, 1, "E", "E", ghost=True, col=GREEN)
    g.tile(3, 2, "W", "W", col=RED, fill="#3a1d1a")
    g.text(1.4, 1.65, "drawn", GREEN, 8, weight=700)
    g.text(1.4, 2.65, "laid", RED, 8, weight=700)
    g.text(3.5, 3.6, "the router turned it round", RED, 8, weight=700)
    return panel(g, "A short line next to a router gets flipped.",
                 "Case 8: a one tile belt beside routers flowed the other way from what the preview showed, because the router took priority. The top tile is what you drew, the bottom one what got laid (same tile, shown twice).", "today", AMBER)


def p_flip_rule():
    g = G(7, 4)
    g.router(4, 1)
    g.line([(5, 1), (6, 1)], din="E")
    g.tile(3, 1, "E", "E", col=GREEN, fill="#1f3524")
    g.item(3.8, 1.5).item(5.5, 1.5)
    g.text(3.5, 3.0, "drawn east, laid east", GREEN, 8, weight=700)
    return panel(g, "What you draw wins over routers.",
                 "The router takes the belt as it flows, never reverses it. The preview and the result are one computation.", "rule", GREEN)


def compare_rows():
    rows = [
        ("Routers: where the exit is chosen", [p_today_2(), anim_today()], [p_prop_middle(), anim_proposal()], "proposal"),
        ("Routers: the two jumps", [p_today_3(), p_today_4()], [p_prop_middle_keep(), p_prop_skip()], "proposal"),
        ("Routers: stops and rests", [p_hitch_today()], [anim_proposal_alone()], "proposal"),
        ("Routers: a row of routers", [p_column_today()], [p_column_prop()], "proposal"),
        ("Routers: arrows and card", [p_card_today()], [p_prop_card(), p_prop_sides()], "proposal"),
        ("Drawn belts: overwrite", [p_overwrite_today()], [p_bridge(), p_redraw()], "rule"),
        ("Drawn belts: flipped by a router", [p_flip_today()], [p_flip_rule(), p_flow()], "rule"),
    ]
    out = []
    for title, today, prop, kind in rows:
        right = "PROPOSED, not built" if kind == "proposal" else "THE RULE OF 14 NOV, being built"
        rc = BLUE if kind == "proposal" else GREEN
        out.append(f'<div class="row"><div class="rh">{E(title)}</div><div class="pair">'
                   f'<div class="side"><div class="sh" style="color:{AMBER}">TODAY</div><div class="sp n{len(today)}">{"".join(today)}</div></div>'
                   f'<div class="side"><div class="sh" style="color:{rc}">{right}</div><div class="sp n{len(prop)}">{"".join(prop)}</div></div></div></div>')
    return "".join(out)


def p_prop_middle_keep():
    g = G(5, 5)
    g.line([(0, 2), (1, 2)], din="E")
    g.router(2, 2)
    g.line([(3, 2), (4, 2)], din="E")
    g.line([(2, 1), (2, 0)], din="N")
    g.box(4, 0, 1, 1, "", STONE, op=0.9)
    g.text(3.4, 0.55, "new", STONE, 7.5)
    g.item(2.9, 2.5, GREEN, 4)
    g.arrow(3.1, 2.5, 3.8, 2.5, GREEN)
    g.text(2.5, 4.4, "built anywhere: exit kept", GREEN, 8.5, weight=700)
    return panel(g, "A change elsewhere keeps every item's exit.",
                 "After a relink each item keeps its exit, matched by side. Only if that side is gone does it go back to the middle and choose again, so it never jumps.", "proposal", BLUE)


def anim_proposal_alone():
    return anim_proposal()



# ---------------- belt maths ----------------

def m_tiles():
    g = G(7, 4)
    g.line([(0, 1), (1, 1), (2, 1), (3, 1), (4, 1), (5, 1), (6, 1)])
    for fx in (0.3, 1.05, 1.8, 2.55, 3.3, 4.6):
        g.item(fx, 1.5)
    g.add(f'<path d="M{2 * C},{0.55 * C} L{2 * C},{0.35 * C} L{3 * C},{0.35 * C} L{3 * C},{0.55 * C}" stroke="{TXT}" fill="none"/>')
    g.text(2.5, 0.25, "1 m", TXT, 8, weight=700)
    g.add(f'<path d="M{1.05 * C},{2.3 * C} L{1.05 * C},{2.5 * C} L{1.8 * C},{2.5 * C} L{1.8 * C},{2.3 * C}" stroke="{AMBER}" fill="none"/>')
    g.text(1.4, 3.0, "0.75 m apart", AMBER, 8, weight=700)
    g.text(4.9, 3.0, "item: tile 4, 0.60 m in", BLUE, 8, weight=700)
    g.arrow(4.6, 2.75, 4.6, 1.8, BLUE)
    return panel(g, "Every tile is its own 1 m conveyor; every item its own record.",
                 "Each item knows which tile it is on and how far along it is. A tile keeps a queue of its items, 0.75 m apart at most packed, so a full tile holds 1 or 2.", "today", AMBER)


def m_tick():
    g = G(8, 4, grid=False)
    steps = [("1", "buildings push", STONE), ("2", "routers pass", PURPLE), ("3", "tiles move", AMBER), ("4", "front hands on", GREEN)]
    for i, (n, w, col) in enumerate(steps):
        x = 0.2 + i * 1.95
        g.add(f'<rect x="{x * C}" y="{0.9 * C}" width="{1.75 * C}" height="{1.6 * C}" rx="6" fill="#232932" stroke="{col}" stroke-width="1.4"/>')
        g.text(x + 0.875, 1.55, n, col, 12, weight=800)
        g.text(x + 0.875, 2.25, w.split(" ")[0], TXT, 7.5)
        g.text(x + 0.875, 2.75 + 0.1, " ".join(w.split(" ")[1:]), TXT, 7.5)
    g.text(4.0, 0.5, "each tick, 20 times a second", WHITE, 8.5, weight=700)
    g.text(4.0, 3.6, "every tile, every tick", AMBER, 8.5, weight=700)
    return panel(g, "Each tick, 20 a second, in this order.",
                 "Buildings push their output, routers pass items, then every belt tile moves each of its items forward and hands the front one to the next tile.", "today", AMBER)


def m_blocked():
    g = G(7, 4)
    g.line([(0, 1), (1, 1), (2, 1), (3, 1), (4, 1), (5, 1)], dout="E")
    g.box(6, 0, 1, 3, "", STONE)
    for k in range(8):
        g.item(0.3 + k * 0.75, 1.5)
    for x in range(6):
        g.add(f'<circle cx="{(x + 0.5) * C}" cy="{2.6 * C}" r="3" fill="none" stroke="{RED}" stroke-width="1.2"/>')
    g.text(3.0, 3.5, "full and stopped, still checked", RED, 8, weight=700)
    return panel(g, "A blocked belt is still visited.",
                 "A line that is full and cannot move is still walked tile by tile every tick, though nothing will change.", "today", AMBER)


def m_relink():
    g = G(8, 5)
    spots = [(1, 1), (5, 0), (6, 3), (2, 3), (4, 2)]
    for x, y in spots:
        g.router(x, y)
        g.add(f'<circle cx="{(x + 0.5) * C}" cy="{(y + 0.5) * C}" r="{C * 0.62}" fill="none" stroke="{RED}" stroke-width="1.2" stroke-dasharray="2 2"/>')
    g.box(7, 4, 1, 1, "", GREEN)
    g.text(6.0, 4.75, "1 new", GREEN, 8, weight=700)
    g.text(2.5, 4.75, "all recomputed", RED, 8, weight=700)
    return panel(g, "Any change on the map recomputes all links.",
                 "Placing or removing anything, anywhere, makes every belt, router and building work out its links again on the next tick.", "today", AMBER)


def m_draw():
    g = G(7, 4)
    g.line([(0, 1), (1, 1), (2, 1), (3, 1), (4, 1), (5, 1), (6, 1)])
    for k in range(9):
        fx = 0.3 + k * 0.75
        g.item(fx, 1.5)
        g.add(f'<rect x="{fx * C - 5}" y="{1.5 * C - 5}" width="10" height="10" fill="none" stroke="{BLUE}" stroke-width="0.8"/>')
    g.text(3.5, 3.0, "9 items = 9 things drawn, every frame", BLUE, 8, weight=700)
    return panel(g, "Every item is one drawn object, every frame.",
                 "The screen draws each item on its own, 60 or more times a second, even off screen.", "today", AMBER)


def o_a():
    g = G(7, 4)
    g.line([(0, 1), (1, 1), (2, 1), (3, 1), (4, 1), (5, 1), (6, 1)])
    g.item(0.5, 1.5).item(1.5, 1.5)
    for x in (2, 3, 4):
        g.add(f'<rect x="{x * C + 2}" y="{C + 2}" width="{C - 4}" height="{C - 4}" fill="{BG}" opacity="0.6"/>')
    g.text(3.5, 2.8, "empty: skipped", TXT, 8)
    g.router(5, 3)
    g.add(f'<circle cx="{5.5 * C}" cy="{3.5 * C}" r="{C * 0.75}" fill="none" stroke="{GREEN}" stroke-width="1.2" stroke-dasharray="2 2"/>')
    g.text(2.5, 3.75, "links redone only here", GREEN, 8, weight=700)
    return g.svg()


def o_b():
    g = G(8, 3)
    g.box(0, 0, 1, 3, "", STONE)
    g.box(7, 0, 1, 3, "", STONE)
    g.add(f'<rect x="{1 * C + 1}" y="{1 * C + 3}" width="{6 * C - 2}" height="{C - 6}" rx="4" fill="{BELT}" stroke="{BELT_EDGE}" stroke-width="1.3"/>')
    xs = [1.3, 2.05, 2.8, 4.9, 5.65, 6.4]
    for fx in xs:
        g.item(fx, 1.5)
    gaps = ["0.75", "0.75", "2.1", "0.75", "0.75"]
    for i, gp in enumerate(gaps):
        g.text((xs[i] + xs[i + 1]) / 2, 2.6, gp, TXT, 7)
    g.text(5.3, 0.6, "only the front gap", GREEN, 7.5, weight=700)
    g.arrow(6.5, 0.6, 6.75, 1.25, GREEN)
    return g.svg()


def o_c():
    g = G(8, 3)
    g.box(0, 0, 1, 3, "", STONE)
    g.box(7, 0, 1, 3, "", STONE)
    g.add(f'<rect x="{1 * C + 1}" y="{1 * C + 3}" width="{6 * C - 2}" height="{C - 6}" rx="4" fill="#5a4520" stroke="{BELT_EDGE}" stroke-width="1.3"/>')
    g.text(4.0, 1.65, "40 a minute", ITEM, 8.5, weight=700)
    g.text(4.0, 2.7, "no real items, only a rate", RED, 8)
    return g.svg()


def o_d():
    g = G(8, 4)
    g.line([(0, 2), (1, 2), (2, 2), (3, 2), (4, 2), (5, 2), (6, 2), (7, 2)])
    for k in range(10):
        g.item(0.3 + k * 0.75, 2.5)
    g.add(f'<rect x="{2 * C}" y="{0.6 * C}" width="{4 * C}" height="{2.9 * C}" fill="none" stroke="{WHITE}" stroke-width="1.4"/>')
    g.add(f'<rect x="-4" y="-4" width="{2 * C + 4}" height="{4 * C + 8}" fill="{BG}" opacity="0.65"/><rect x="{6 * C}" y="-4" width="{2 * C + 4}" height="{4 * C + 8}" fill="{BG}" opacity="0.65"/>')
    g.text(4.0, 1.15, "screen", WHITE, 8, weight=700)
    g.text(4.0, 3.9, "one batch per line, nothing off screen", BLUE, 8)
    return g.svg()


OPTIONS = [
    ("A", "Keep it, add shortcuts", "Skip empty or blocked tiles; recompute links only around a change.", o_a, "a few thousand items", "small", True,
     "The same model with two shortcuts: a tile with nothing to do is not visited, and a change only redoes the links near it. Game design's pick for now."),
    ("B", "Lines instead of tiles", "A run between two buildings or routers is one line that stores the gaps between items.", o_b, "tens of thousands", "large rewrite", False,
     "When a line flows, only the front gap changes, so a line costs about the same whether it holds 2 items or 200."),
    ("C", "Flow, no real items", "A belt only knows a rate, like 40 a minute.", o_c, "unlimited", "large", False,
     "Loses exact items: you could not see or count each one. Not recommended."),
    ("D", "Draw smarter", "Draw each line's items in one batch, skip what is off screen.", o_d, "screen cost only", "medium", False,
     "Independent of the others: it can go with A or B. It helps the frame rate, not the rules."),
]


def option_card(k, name, line, draw, cap, cost, pick, detail):
    mine = '<span class="mine">pick for now</span>' if pick else ""
    return (f'<div class="card{" picked" if pick else ""}"><div class="hd"><span class="ok">{k}</span><span class="tt">{E(name)}</span>{mine}</div>'
            f'<p class="ln">{tip(E(line), E(detail))}</p>{draw()}'
            f'<div class="meta"><span>holds: <b>{E(cap)}</b></span><span>work: <b>{E(cost)}</b></span></div></div>')


def q_scale():
    g = G(8, 4, grid=False)
    for i, (n, w, col, lab) in enumerate(((3000, 3000 / 10000 * 7.4, GREEN, "3000: A is enough"), (10000, 7.4, BLUE, "10000: needs B"))):
        y = 0.6 + i * 1.7
        g.add(f'<rect x="{0.3 * C}" y="{y * C}" width="{w * C:.1f}" height="{0.8 * C}" rx="4" fill="{col}"/>')
        g.text(0.3, y + 1.35, lab, col, 8.5, "start", 700)
    return g.svg()


SCALE_Q = ("How big should a late game factory get?", "This decides between A and B. Count the items riding on belts at once.", q_scale,
           [("1", "About 1000 to 3000 items on belts", "A is enough: the same rules, made cheaper.", False),
            ("2", "10000 and more", "B: belts become lines, a large rewrite of the belt rules.", False)],
           "Game design leaves this to you. None of these numbers is measured yet; the next build measures it.")

# ---------------- 6. decisions ----------------

def d_model():
    g = G(5, 5)
    g.line([(0, 2), (1, 2)], din="E")
    g.router(2, 2)
    g.line([(3, 2), (4, 2)], din="E")
    g.line([(2, 1), (2, 0)], din="N")
    for fx in (0.3, 1.0, 1.7):
        g.item(fx, 2.5)
    g.item(3.3, 2.5).item(4.7, 2.5).item(2.5, 1.0)
    return g.svg()


def d_touch():
    g = G(9, 5)
    g.text(2.0, 0.7, "A: first placed feeds", GREEN, 8, weight=700)
    g.line([(0, 2)], din="E")
    g.router(1, 2, label="1")
    g.router(2, 2, label="2")
    g.arrow(1.75, 2.5, 2.25, 2.5, GREEN)
    g.line([(3, 2)], din="E")
    g.line([(1, 3), (2, 3)], din="W", dout="W", col=AMBER)
    g.text(1.5, 4.6, "a belt between wins", AMBER, 7.5)
    g.add(f'<line x1="{4.5 * C}" y1="6" x2="{4.5 * C}" y2="{5 * C - 6}" stroke="{DIM}"/>')
    g.text(6.9, 0.7, "B: never pass", RED, 8, weight=700)
    g.line([(5, 2)], din="E")
    g.router(6, 2)
    g.router(7, 2)
    g.cross(7.0, 2.5, RED, 3.5)
    g.line([(8, 2)], din="E")
    return g.svg()


QUESTIONS = [
    ("Build the proposed router model?", "Section 5: exit chosen once in the middle, smooth motion at belt speed, exits and entries take turns, sides are the belts touching it, card says what is inside.", d_model,
     [("Yes", "Build it", "Rules level 9: items move through routers like on a belt, no jumps, fair splitting. Your router cases (6, 7, 22, 23) get tested against it.", True),
      ("No", "Fix only the two jumps", "Smaller change: keep today's router and stop the two teleports. The hitch, the dead column and the wrong card stay.", False)],
     "Your answer, 14 Nov: yes (\"I agree with the approach\"). Source: the router review of 14 Nov, section C."),
    ("Two routers touching each other", "Who gives to whom when two routers sit side by side with no belt between them.", d_touch,
     [("A", "The first placed feeds the second; a belt between them always wins", "One direction per pair, set by the order you placed them. If you draw a belt between them, the belt's direction decides instead.", True),
      ("B", "Touching routers never pass to each other", "Simple and predictable: you always draw a belt between two routers to link them.", False)],
     "Your answer, 14 Nov: A. Today a direction spreads along the whole row, which is what kills the column at your towers (defect 4)."),
]


# ---------------- 7. his 23 cases ----------------

STATES = {
    "fixed": ("Fixed, shown failing first", GREEN, "Reproduced from your run log, seen failing on the build you played, passing after the fix."),
    "ui": ("Fixed, the fault was the screen's repair code", TEAL, "The rules were fine; the code that tidies your drawn line before it is sent did the wrong thing."),
    "built": ("Built, not reproduced failing", AMBER, "The fix is in, but the test was never seen failing on the old build first."),
    "feature": ("New feature built", BLUE, "Something you asked for that did not exist."),
    "open": ("Open", RED, "Not done yet."),
    "look": ("Drawing fix, not yet seen in game", PURPLE, "Fixed in files, waiting for a build to check by eye."),
    "unknown": ("No state given", DIM, "This half has no state in game design's list."),
}
CASES = [
    (1, "Camp to the belt beside it: joins with a curve", ["fixed"]),
    (2, "Sawmill to combiner past two trees", ["fixed"]),
    (3, "Loose end to the combiner 3 tiles away", ["ui"]),
    (4, "Combiner to Hearthfire beside your old line", ["ui"]),
    (5, "Pick the entry with the cursor", ["feature"]),
    (6, "Routers at the five arrow towers jam", ["fixed"]),
    (7, "Router goes stale when belts change around it", ["fixed"]),
    (8, "Drawn direction wins over a router", ["built"]),
    (9, "Unloader, one tile out then into the line", ["built", "unknown"]),
    (10, "Mine, one tile out onto a line start", ["fixed"]),
    (11, "Hold to remove a whole line", ["feature"]),
    (12, "Lab cases of 13 Nov: side lumberjack, mine to belt", ["open"]),
    (13, "Hero trapped by a moved building", ["feature"]),
    (14, "Wall leg up the cliff face", ["look"]),
    (15, "Runners up the canyon cliff beside the wall", ["open"]),
    (16, "Runner bodies overlap the plank wall", ["open"]),
    (17, "Preview red past a second mine, no words", ["look"]),
    (18, "Zigzag along towers: turns after 1 or 2 tiles", ["feature"]),
    (19, "Mine onto a line's first tile, drawn as a curve", ["fixed"]),
    (20, "Two mines side by side, router on the meeting tile", ["fixed"]),
    (21, "Drawn line overwrote the head of a belt", ["ui", "open"]),
    (22, "Unloader feeding a router from a distance", ["open"]),
    (23, "Router among four catapults hides its west side", ["open"]),
]
HALF = {9: ("sim half", "other half"), 21: ("first half", "sim half")}


def case_cell(n, name, states):
    if len(states) == 1:
        col = STATES[states[0]][1]
        style = f"background:{col}"
        pop = f"<b>Case {n}</b>: {E(name)}<br>{E(STATES[states[0]][0])}. {E(STATES[states[0]][2])}"
    else:
        a, b = (STATES[s][1] for s in states)
        style = f"background:linear-gradient(135deg,{a} 50%,{b} 50%)"
        h = HALF[n]
        pop = f"<b>Case {n}</b>: {E(name)}<br>" + "<br>".join(f"{E(h[i])}: {E(STATES[s][0])}" for i, s in enumerate(states))
    return tip(f'<span class="sq" style="{style}">{n}</span>', pop, "cell")


# ---------------- page ----------------

CSS = """
:root { color-scheme:dark; }
body { margin:0; background:#14171c; color:#e6e8eb; font:16px/1.45 -apple-system,"Segoe UI",Helvetica,Arial,sans-serif; }
main { max-width:1080px; margin:0 auto; padding-block:18px 90px; padding-left:max(16px, env(safe-area-inset-left, 0px)); padding-right:max(16px, env(safe-area-inset-right, 0px)); }
h1 { font-size:26px; margin:0 0 4px; } h2 { font-size:20px; margin:30px 0 8px; display:flex; gap:10px; align-items:center; flex-wrap:wrap; }
.sub { color:#aab2bc; margin:0 0 12px; font-size:15px; }
.real { background:#2a1f12; border:1px solid #d9a441; border-radius:10px; padding:9px 12px; font-size:14px; color:#f0d9a8; margin:10px 0; }
.legend { display:flex; flex-wrap:wrap; gap:6px 14px; font-size:13px; color:#aab2bc; margin:4px 0 10px; }
.legend svg.dr { width:22px; height:22px; vertical-align:middle; margin-right:4px; }
.tip { position:relative; cursor:help; outline:none; }
.pop { display:none; position:fixed; z-index:1000; width:300px; box-sizing:border-box; background:#000; color:#fff; border:1px solid #6b7480; border-radius:8px; padding:9px 11px; font-size:14px; font-weight:400; line-height:1.45; box-shadow:0 6px 18px #000; text-align:left; pointer-events:none; }
.tip.open > .pop { display:block; }
@media (max-width:700px) { .pop { left:max(12px, env(safe-area-inset-left, 0px)) !important; right:max(12px, env(safe-area-inset-right, 0px)); top:auto !important; bottom:calc(12px + env(safe-area-inset-bottom, 0px)); width:auto; font-size:15px; } }
.grid { display:grid; grid-template-columns:repeat(3, minmax(0,1fr)); gap:12px; }
.grid.four { grid-template-columns:repeat(4, minmax(0,1fr)); }
.panel { background:#1c2128; border:1px solid #39414c; border-radius:12px; padding:10px; min-width:0; display:flex; flex-direction:column; gap:8px; }
.cap { font-size:14px; color:#dfe3e7; }
.badge { display:inline-block; font-size:11px; font-weight:800; color:#0f1216; border-radius:7px; padding:1px 7px; margin-right:6px; text-transform:uppercase; letter-spacing:0.04em; }
.tag { font-size:12px; font-weight:800; color:#0f1216; background:#5aa0e0; border-radius:7px; padding:2px 9px; letter-spacing:0.05em; }
.tag.red { background:#e05a48; }
svg.dr { width:100%; height:auto; display:block; border-radius:6px; }
.chips { display:flex; flex-wrap:wrap; gap:6px; margin-top:10px; }
.chip { background:#232932; border:1px solid #39414c; border-radius:8px; padding:5px 9px; font-size:13px; }
.chip i { font-style:normal; font-size:11px; font-weight:800; margin-left:6px; }
.cards { display:grid; grid-template-columns:repeat(2, minmax(0,1fr)); gap:12px; }
.card { background:#1c2128; border:1px solid #39414c; border-radius:12px; padding:12px; min-width:0; }
.tt { font-size:17px; font-weight:700; } .ln { font-size:14px; color:#cfd3d8; margin:4px 0 8px; }
.opts { display:flex; flex-direction:column; gap:6px; margin-top:8px; }
.opt { display:flex; gap:8px; align-items:center; background:#232932; border:1px solid #39414c; border-radius:9px; padding:7px 9px; font-size:14px; }
.opt .k { flex:none; min-width:26px; height:26px; padding:0 4px; box-sizing:border-box; border-radius:7px; background:#39414c; color:#e6e8eb; font-weight:800; display:flex; align-items:center; justify-content:center; font-size:13px; }
.opt.pick { border-color:#3fbf6a; background:#1f3a2b; } .opt.pick .k { background:#3fbf6a; color:#0f1216; }
.mine { margin-left:auto; flex:none; font-size:11px; font-weight:800; color:#0f1216; background:#3fbf6a; border-radius:8px; padding:1px 7px; }
.h3 { font-size:17px; margin:18px 0 8px; }
.hd { display:flex; gap:8px; align-items:center; margin-bottom:4px; }
.ok { flex:none; width:30px; height:30px; border-radius:8px; background:#39414c; color:#e6e8eb; font-weight:800; display:flex; align-items:center; justify-content:center; }
.card.picked { border-color:#3fbf6a; } .card.picked .ok { background:#3fbf6a; color:#0f1216; }
.meta { display:flex; gap:14px; flex-wrap:wrap; font-size:13px; color:#aab2bc; margin-top:8px; }
.src { font-size:12px; color:#8b939d; margin-top:8px; }
.squares { display:flex; flex-wrap:wrap; gap:6px; }
.sq { display:flex; width:34px; height:34px; border-radius:8px; align-items:center; justify-content:center; font-weight:800; font-size:14px; color:#0f1216; }
.keys { display:flex; flex-wrap:wrap; gap:6px 14px; font-size:13px; color:#cfd3d8; margin:10px 0; }
.keys span.k { display:inline-block; width:12px; height:12px; border-radius:3px; vertical-align:-1px; margin-right:5px; }
details { background:#1c2128; border:1px solid #39414c; border-radius:12px; padding:10px 12px; margin-top:10px; }
summary { cursor:pointer; font-weight:700; }
.tw { overflow-x:auto; } table { border-collapse:collapse; width:100%; font-size:14px; margin-top:8px; }
td { padding:5px 8px; border-top:1px solid #2a3039; vertical-align:top; } td.n { width:28px; font-weight:800; }
td .st { display:inline-block; border-radius:6px; padding:1px 7px; font-size:12px; font-weight:700; color:#0f1216; margin:1px 4px 1px 0; }
.algo { display:grid; grid-template-columns:minmax(0,300px) minmax(0,1fr); gap:14px; background:#171b21; border:1px solid #2a3039; border-radius:14px; padding:12px; margin-top:12px; }
.ad, .ab { min-width:0; } .ab .tt { margin-bottom:6px; }
pre.code { margin:0; background:#0f1216; border:1px solid #2a3039; border-radius:8px; padding:10px 12px; font:12.5px/1.5 ui-monospace,Menlo,Consolas,monospace; color:#dfe3e7; overflow-x:auto; white-space:pre; }
pre.code u { text-decoration-color:#5aa0e0; text-underline-offset:3px; }
.two { display:grid; grid-template-columns:minmax(0,1fr); gap:10px; }
.fms { display:grid; grid-template-columns:repeat(3, minmax(0,1fr)); gap:8px; }
.fm { background:#1c2128; border:1px solid #39414c; border-radius:9px; padding:8px 10px; font-size:13px; display:flex; flex-direction:column; gap:3px; min-width:0; }
.fm code { font:12.5px ui-monospace,Menlo,Consolas,monospace; color:#d9a441; } .fm span { color:#cfd3d8; }
@media (max-width:900px) { .algo { grid-template-columns:1fr; } .ad { max-width:340px; } .two, .fms { grid-template-columns:1fr; } }
.row { background:#171b21; border:1px solid #2a3039; border-radius:14px; padding:12px; margin-top:14px; }
.rh { font-size:18px; font-weight:800; margin-bottom:8px; }
.pair { display:grid; grid-template-columns:repeat(2, minmax(0,1fr)); gap:14px; }
.side { min-width:0; } .sh { font-size:12px; font-weight:800; letter-spacing:0.08em; margin-bottom:6px; }
.sp { display:grid; gap:10px; grid-template-columns:minmax(0,1fr); }
.sp.n2 { grid-template-columns:repeat(2, minmax(0,1fr)); }
.sp.n1 .panel { max-width:300px; }
.card svg.dr { max-width:320px; margin:0 auto; }
@media (max-width:760px) { .pair { grid-template-columns:1fr; } }
@media (max-width:420px) { .sp.n2 { grid-template-columns:1fr; } }
@media (max-width:900px) { .grid, .grid.four { grid-template-columns:repeat(2, minmax(0,1fr)); } }
@media (max-width:560px) { .grid, .grid.four, .cards { grid-template-columns:1fr; } }
"""

JS = """
(function () {
  function place(tip, show) {
    var pop = tip.querySelector('.pop'); if (!pop || window.innerWidth <= 700) return;
    var r = tip.getBoundingClientRect(), w = Math.min(300, window.innerWidth - 16);
    pop.style.left = Math.min(Math.max(8, r.left), window.innerWidth - w - 8) + 'px';
    if (!show) return;
    var h = pop.offsetHeight, top = r.bottom + 6;
    if (top + h > window.innerHeight - 8) top = Math.max(8, r.top - h - 6);
    pop.style.top = top + 'px';
  }
  var openedAt = 0;
  function closeAll(except) { document.querySelectorAll('.tip.open').forEach(function (t) { if (t !== except) t.classList.remove('open'); }); }
  function open(tip) { closeAll(tip); tip.classList.add('open'); place(tip, true); openedAt = Date.now(); }
  var hover = matchMedia('(hover: hover)').matches;
  document.addEventListener('mouseover', function (e) { var t = e.target.closest && e.target.closest('.tip'); if (t && hover && !t.classList.contains('open')) open(t); });
  document.addEventListener('mouseout', function (e) { var t = e.target.closest && e.target.closest('.tip'); if (t && hover && !t.contains(e.relatedTarget)) t.classList.remove('open'); });
  document.addEventListener('focusin', function (e) { var t = e.target.closest && e.target.closest('.tip'); if (t) open(t); });
  document.addEventListener('click', function (e) {
    var t = e.target.closest && e.target.closest('.tip');
    if (!t) { closeAll(null); return; }
    if (t.classList.contains('open') && Date.now() - openedAt > 400) { t.classList.remove('open'); t.blur(); } else open(t);
  });
  document.addEventListener('keydown', function (e) { if (e.key === 'Escape') closeAll(null); });
  function placeAll() { document.querySelectorAll('.tip').forEach(function (t) { place(t, false); }); }
  addEventListener('load', placeAll); addEventListener('resize', placeAll);
  addEventListener('scroll', function () { document.querySelectorAll('.tip.open').forEach(function (t) { place(t, true); }); }, true);
})();
"""


def legend():
    def mini(build):
        g = G(1, 1, grid=False)
        build(g)
        return g.svg()
    keys = [
        (mini(lambda g: g.tile(0, 0, "E", "E")), "belt, arrow = way it flows"),
        (mini(lambda g: g.tile(0, 0, "E", "E", col=GREEN, fill="#1f3524")), "the new line"),
        (mini(lambda g: g.tile(0, 0, "E", "E", ghost=True, col=GREEN)), "preview (ghost)"),
        (mini(lambda g: g.box(0, 0, 1, 1, "", STONE)), "building"),
        (mini(lambda g: g.router(0, 0)), "router"),
        (mini(lambda g: g.item(0.5, 0.5)), "item"),
        (mini(lambda g: g.tree(0, 0)), "tree"),
    ]
    return '<div class="legend">' + "".join(f"<span>{s}{E(w)}</span>" for s, w in keys) + "</div>"


# ---------------- the algorithm (read from sim/Core/World.Belts.cs and World.ForkChain.cs, content/buildings.json) ----------------

V, S, L, DT = 1.5, 0.75, 1.0, 0.05   # belt speed m/s, spacing m, tile length m, tick s (content belt row; Basics.cs TicksPerSecond 20; Content.cs TileSize 1)


def a_data():
    g = G(8, 4, grid=False)
    g.add(f'<rect x="{0.3 * C}" y="{0.4 * C}" width="{4.4 * C}" height="{1.4 * C}" rx="5" fill="{BELT}" stroke="{BELT_EDGE}" stroke-width="1.4"/>')
    g.text(0.3, 0.25, "0 m", TXT, 8, "start").text(4.7, 0.25, "L = 1 m", TXT, 8, "end")
    for fx, lab in ((4.0, "head"), (2.2, ""), (0.6, "tail")):
        g.item(fx, 1.1, ITEM, 5)
        if lab:
            g.text(fx, 2.35, lab, AMBER, 8, weight=700)
    g.arrow(3.75, 1.1, 2.5, 1.1, BLUE, w=1.2).arrow(1.95, 1.1, 0.9, 1.1, BLUE, w=1.2)
    g.text(2.5, 2.95, "next: front to back", BLUE, 8)
    g.add(f'<rect x="{5.1 * C}" y="{0.4 * C}" width="{2.8 * C}" height="{2.6 * C}" rx="6" fill="#232932" stroke="{LINE}"/>')
    for i, row in enumerate(("item", "kind: plank", "tile: 412", "dist: 0.90", "next: 7")):
        g.add(G._t(5.3 * C, (0.95 + i * 0.47) * C, row, WHITE if i == 0 else TXT, 8.5, "start", 700 if i == 0 else 400))
    return g.svg()


def a_tick():
    g = G(8, 4, grid=False)
    steps = [("1", "buildings", "push", STONE), ("2", "routers", "take, give", PURPLE), ("3", "tiles", "move", AMBER)]
    for i, (n, a, b, col) in enumerate(steps):
        x = 0.25 + i * 2.6
        g.add(f'<rect x="{x * C}" y="{0.8 * C}" width="{2.3 * C}" height="{1.8 * C}" rx="6" fill="#232932" stroke="{col}" stroke-width="1.4"/>')
        g.text(x + 1.15, 1.5, n, col, 13, weight=800).text(x + 1.15, 2.05, a, TXT, 8).text(x + 1.15, 2.45, b, TXT, 8)
        if i < 2:
            g.arrow(x + 2.32, 1.7, x + 2.58, 1.7, LINE, w=1.2)
    g.text(4.0, 0.45, "one tick = 1/20 s = 0.05 s", WHITE, 9, weight=700)
    g.text(4.0, 3.45, "every item moves v x dt = 0.075 m", AMBER, 8.5, weight=700)
    return g.svg()


def a_full():
    g = G(8, 3)
    g.line([(0, 1), (1, 1), (2, 1), (3, 1), (4, 1), (5, 1), (6, 1)], dout="E")
    g.box(7, 0, 1, 3, "", STONE)
    for k in range(9):
        g.item(7.0 - k * 0.75, 1.5)
    for k in range(3):
        a, b = 7.0 - k * 0.75, 7.0 - (k + 1) * 0.75
        g.add(f'<path d="M{b * C},{2.3 * C} L{b * C},{2.45 * C} L{a * C},{2.45 * C} L{a * C},{2.3 * C}" stroke="{AMBER}" fill="none"/>')
    g.text(5.9, 2.95, "0.75 m each", AMBER, 8, weight=700)
    g.text(3.6, 0.55, "full: every item at its limit, nothing moves", RED, 8, weight=700)
    return g.svg()


def a_cost():
    g = G(8, 4, grid=False)
    rows = [("his game, ~315", 315 * 20, GREEN), ("3000 items", 3000 * 20, AMBER), ("10000 items", 10000 * 20, RED)]
    top = 10000 * 20
    for i, (lab, n, col) in enumerate(rows):
        y = 0.45 + i * 1.15
        g.add(f'<rect x="{2.7 * C}" y="{y * C}" width="{max(2, 5.0 * C * n / top):.1f}" height="{0.6 * C}" rx="3" fill="{col}"/>')
        g.text(2.55, y + 0.45, lab, TXT, 8, "end")
        g.text(2.75 + 5.0 * n / top + 0.1 if n < top * 0.6 else 2.85, y + 0.45, f"{n:,} a s", WHITE if n >= top * 0.6 else col, 8, "start", 700)
    g.text(4.0, 3.9, "item updates a second (x 20 ticks)", TXT, 8)
    return g.svg()


def a_router():
    g = G(5, 5)
    g.line([(0, 2), (1, 2)], din="E")
    g.router(2, 2)
    g.line([(3, 2), (4, 2)], din="E")
    g.line([(2, 1), (2, 0)], din="N")
    g.item(2.5, 2.5, GREEN, 4)
    g.add(f'<circle cx="{2.5 * C}" cy="{2.5 * C}" r="9" fill="none" stroke="{GREEN}" stroke-width="1.4" stroke-dasharray="2 2"/>')
    g.arrow(2.75, 2.5, 3.7, 2.5, GREEN)
    g.text(2.5, 4.4, "exit fixed at the centre", GREEN, 8.5, weight=700)
    return g.svg()


def code(text, terms=()):
    out = E(text)
    for word_, pop in terms:
        out = out.replace(E(word_), tip(f'<u>{E(word_)}</u>', E(pop)), 1)
    return f'<pre class="code">{out}</pre>'


TICK_CODE = """every tick (dt = 0.05 s, v = 1.5 m/s, s = 0.75 m, L = 1 m):

  # 1. buildings push (StepBelts, step 1)
  for b in buildings:                      # in slot order
    for each exit of b, starting at b.rr:  # round robin
      b.rr += 1
      if exit is a router: break           # the router pulls it in step 2
      if exit.can_take(item): give(item); break

  # 2. routers (StepMerges)
  for r in routers: slide, give, take      # see the router block below

  # 3. tiles (StepBelts, step 3)
  for tile in tiles:                       # slot order, not line order
    if tile.count == 0: continue
    limit = L
    a = tile ahead's last item
    if a and a.dist < s: limit = L - (s - a.dist)   # spacing over the edge
    for it in tile.queue, front to back:
      d = it.dist + v * dt                 # + 0.075 m
      if it is the front and d >= L:
        if hand_over(it, d - L): continue  # gone to the next thing
        d = L; tile.stopped = true
      d = min(d, limit)                    # keep spacing
      d = max(d, it.dist)                  # never roll back
      it.dist = d; limit = d - s"""

TICK_TERMS = (
    ("slot order", "The order tiles sit in the game's memory, which is the order they were built, not the order along a line. Read, not run: an item handed to a tile that comes later in that order moves a second time in the same tick."),
    ("hand_over", "Next tile: it takes the item only if it is empty or its last item is at least s = 0.75 m in (CanAppend), and when two belts feed one tile the one that went last waits if the other has an item ready. Building: only if it Accepts that kind. Router: only if it has room inside. The item keeps its leftover distance d - L."),
    ("b.rr", "The building's round robin pointer over its exits: each try moves it on by one, so exits take turns."),
)

ROUTER_TODAY = """router today (StepMerges), every tick:
  for item inside: slide v * dt toward its exit, s behind the one ahead
  if the front item reached its exit edge:
    if its exit was wiped by a relink: pick again        # jump one
    give it; if that exit has no room this tick:
      give it to any other exit with room                # jump two
    after giving to a building: wait s / v = 0.5 s
  if room inside: take the next feeder's item in turn,
    pick its exit now, at the door: first open one from r.rr
    r.rr = exit + 1"""

ROUTER_NEW = """router proposed:
  for item inside (front first):
    move v * dt, carrying the leftover from the belt, s behind the one ahead
    if item reaches the centre and item.exit is None:
      item.exit = next exit from r.rr that can take it by arrival
      if none: wait at the centre
      else: r.rr = item.exit + 1           # skip full exits, take turns
    if item reaches its exit edge: hand over, keeping the leftover
      if no room yet: wait there           # the exit never changes
  if room inside: take from the next feeder in turn (r.in_rr)
on relink: keep item.exit if that side still exists, else exit = None
sides = exactly the belts touching it: into it = entry, out of it = exit"""

LINES_CODE = """line = items[1..n], gaps[1..n], first_loose
  # gaps[1] = from the line's end to the front item
  # gaps[i] = from item i-1 to item i, never under s
every tick, for line in lines:
  move = v * dt
  i = line.first_loose                     # first gap that can shrink
  while move > 0 and i <= n:
    room = gaps[i] - (0 if i == 1 else s)
    take = min(move, room)
    gaps[i] -= take; move -= take          # everyone behind moves with it
    if room == take: i += 1
  line.first_loose = i
  if gaps[1] == 0: hand the front item over, pop it
place a router inside a line: split items and gaps at that point, once"""

FORMULAS = [
    ("Step per tick", "v x dt", "1.5 x 0.05 = 0.075 m a tick"),
    ("Tile capacity", "floor(L / s) + 1", "1 / 0.75 = 1.33, so 2 items fit in one tile; a long full line holds 1.33 a tile on average"),
    ("Belt rate", "v / s", "1.5 / 0.75 = 2 items a second, 120 a minute; Quick belts (+25%): 2.5 a second"),
    ("Travel time", "n x L / v", "10 tiles: 10 / 1.5 = 6.7 s"),
    ("Full belt", "every gap = s, movement = 0", "each tick every item gets +0.075 m and is clamped straight back, yet still visited"),
    ("Two feeders, one tile", "they alternate", "both full: 1 item a second each, 2 together, the belt's rate"),
    ("Router size", "path / s", "in edge to centre to out edge = 1 m; 1 / 0.75: 2 items at once (3 slots kept)"),
    ("Router into a building", "wait s / v", "0.75 / 1.5 = 0.5 s, so at most 2 a second, the belt's rate"),
    ("Router turns", "rr = exit + 1", "2 exits, both open: items go A, B, A, B; one full: all go to the other"),
]


def algorithm():
    blk = lambda draw, title, body, why: (f'<div class="algo"><div class="ad">{draw}</div><div class="ab"><div class="tt">{tip(E(title), E(why))}</div>{body}</div></div>')
    out = ['<h2>The algorithm <span class="tag">read in the code, sim of 14 Nov</span></h2>',
           '<p class="sub">How the game really moves items, in the code\'s own order. Numbers from content/buildings.json (belt speed 1.5 m/s, spacing 0.75 m), Basics.cs (20 ticks a second) and Content.cs (a tile is 1 m). Underlined words have a note.</p>']
    out.append(blk(a_data(), "1. The data", code("tile = { head, tail, count, length L = 1 m, next thing }\nitem = { kind, tile, dist (0 to L), next }   # next = the item behind it\n\na tile's items form a queue: head is the front, tail the back"),
                   "Each belt tile is its own short conveyor holding a linked queue of its items. dist is how far an item has gone along its tile."))
    out.append(blk(a_tick(), "2. One tick", code(TICK_CODE, TICK_TERMS), "StepBelts in sim/Core/World.Belts.cs, which calls StepMerges in World.ForkChain.cs between steps 1 and 3."))
    cards = "".join(f'<div class="fm"><b>{E(n)}</b><code>{E(f)}</code><span>{E(w)}</span></div>' for n, f, w in FORMULAS)
    out.append(blk(a_full(), "3. The formulas, with numbers", f'<div class="fms">{cards}</div>', "v = belt speed, s = spacing, L = tile length, dt = one tick."))
    cost = code("work per tick  = buildings + routers + tiles + items\nwork per second = 20 x that\n\nitems updated a second = 20 x items on belts\nany change on the map  = every link recomputed (all tiles, routers, buildings)")
    cost += ('<p class="ln">Each item update is a few additions and comparisons. Full and stopped lines cost the same as moving ones. Your game had about 315 items on belts (reported by game design): 6,300 item updates a second. 3000 items: 60,000. 10000 items: 200,000. '
             'None of this is measured yet; the next build measures it.</p>')
    out.append(blk(a_cost(), "4. What it costs", cost, "The item count is per tick, so it scales straight with the number of items, moving or not."))
    out.append(blk(o_b(), "5. Option B in the same terms: lines", code(LINES_CODE, (("first_loose", "The front-most gap that is still bigger than its minimum. Everything in front of it is packed tight and cannot move, so it is skipped."),)) +
                   '<p class="ln">Shrinking one gap moves every item behind it at once, so the cost per tick is per line, not per item. A full line has no loose gap: it costs nothing. For example, 10000 items on 200 lines would be about 200 updates a tick instead of 10000 (an estimate, not measured).</p>',
                   "A line is a run of belt between two buildings or routers. Items are stored by the gaps between them, not by their positions."))
    out.append(blk(a_router(), "6. Routers, today and proposed", '<div class="two">' + code(ROUTER_TODAY) + code(ROUTER_NEW) + '</div>',
                   "Left: StepMerges today, with the two jumps marked. Right: the model you agreed on. A router holds 2 items at once."))
    return "".join(out)


def q_card(title, line, draw, opts, source):
    o = []
    for k, label, detail, pick in opts:
        mine = '<span class="mine">your answer</span>' if pick else ""
        body = f'<span class="k">{E(k)}</span><span>{E(label)}</span>{mine}'
        o.append(tip(body, E(detail), "opt" + (" pick" if pick else "")))
    return (f'<div class="card"><div class="tt">{E(title)}</div><p class="ln">{E(line)}</p>{draw()}'
            f'<div class="opts">{"".join(o)}</div><div class="src">{tip("Source", E(source))}</div></div>')


def page():
    p = []
    head = '<title>Belts and Routers</title><style>' + CSS + '</style>'
    if ARTIFACT:
        p.append(head + '<main>')
    else:
        p.append('<!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1, viewport-fit=cover">' + head + '</head><body><main>')
    p.append('<h1>Belts and routers: today and proposed</h1>')
    p.append('<p class="sub">Left, how it works today. Right, what we propose. One rule above all: what you place never changes what is already there unless you aim at it. Tap any caption for the detail.</p>')
    p.append('<div class="real">Router drawings come from reading the code (router review of 14 Nov, sim 7b38de6); nothing was run. The router side on the right is a proposal, not built.</div>')
    p.append(legend())
    p.append(compare_rows())
    p.append('<h2>Two decisions <span class="tag" style="background:#3fbf6a">answered</span></h2>')
    p.append('<p class="sub">You agreed with the approach (14 Nov): build the proposed router model, and between two touching routers the first placed feeds the second, a belt between them always winning.</p>')
    p.append('<div class="cards">' + "".join(q_card(*q) for q in QUESTIONS) + '</div>')
    if FIRST:
        p.append('<p class="src">More coming on this page: how drawing a belt works step by step, what feeds what, and your 23 builds with their state.</p>')
        p.append('</main><script>' + JS + '</script>' + ('' if ARTIFACT else '</body></html>'))
        return "\n".join(p)
    p.append('<h2 style="margin-top:44px">The details</h2>')
    p.append(algorithm())
    p.append(legend())
    p.append('<h2>1. Drawing a belt</h2><div class="grid">' + p_flow() + p_corner_out() + p_lock() + p_entry() + p_block() + '</div>')
    p.append('<h2>2. Old belts are never changed unless you aim at them</h2><div class="grid">' + p_redraw() + p_join() + p_bridge() + p_beside() + p_stop() + '</div>')
    p.append('<h2>3. What feeds what</h2><div class="grid">' + p_feeds() + p_nofeed() + p_dragfeed() + '</div>')
    p.append('<h2>4. What the router review found <span class="tag red">read in the code, not run</span></h2>')
    p.append('<div class="grid four">' + p_today_1() + p_today_2() + p_today_3() + p_today_4() + '</div>')
    conf = {"confirmed by reading": RED, "confirmed by reading, not run": RED, "suspicion": AMBER, "low suspicion": DIM}
    p.append('<div class="chips">' + "".join(tip(f'<span class="chip">{E(n)}<i style="color:{conf[k]}">{E(k)}</i></span>', E(d)) for n, k, d in DEFECTS) + '</div>')
    p.append('<h2>5. How the belt maths works, and how it scales <span class="tag red">not measured yet</span></h2>')
    p.append('<div class="real">None of this is measured yet. The next build writes the frame time, the rules time and the item counts every 5 s, so these options can be judged on numbers.</div>')
    p.append('<div class="grid">' + m_tiles() + m_tick() + m_blocked() + m_relink() + m_draw() + '</div>')
    p.append('<h3 class="h3">Four ways to make it hold more</h3><div class="cards">' + "".join(option_card(*o) for o in OPTIONS) + '</div>')
    p.append('<div class="cards" style="margin-top:12px">' + q_card(*SCALE_Q) + '</div>')
    p.append('<h2>6. Your 23 builds</h2>')
    counts = {}
    for _, _, sts in CASES:
        for s in sts:
            counts[s] = counts.get(s, 0) + (1 if len(sts) == 1 else 0.5)
    keys = "".join(f'<span><span class="k" style="background:{STATES[k][1]}"></span>{E(STATES[k][0])} ({counts[k]:g})</span>' for k in STATES if k in counts)
    p.append('<div class="squares">' + "".join(case_cell(*c) for c in CASES) + '</div><div class="keys">' + keys + '</div>')
    rows = []
    for n, name, sts in CASES:
        st = "".join(f'<span class="st" style="background:{STATES[s][1]}">{E((HALF[n][i] + ": ") if len(sts) > 1 else "")}{E(STATES[s][0])}</span>' for i, s in enumerate(sts))
        rows.append(f'<tr><td class="n">{n}</td><td>{E(name)}</td><td>{st}</td></tr>')
    p.append('<details><summary>The table, case by case</summary><div class="tw"><table>' + "".join(rows) + '</table></div></details>')

    p.append('<div class="real">What is real here: sections 1 to 3 are the rules as decided on 14 Nov. The router drawings and section 4 come from reading the code (router review of 14 Nov, sim 7b38de6); nothing was run. The proposed router model is not built. Section 5 is a description of the code plus options, with nothing measured. The states in section 6 are game design\'s list.</div>')
    p.append('<details><summary>Sources</summary><p class="src">docs/DESIGN.md, 14 Nov: the belt principle; his builds become tests; what he draws wins over routers; the list of his builds (cases 1 to 23); routers get a deep review. The read only router review of 14 Nov. Made by shift-sound for shift-game-design.</p></details>')
    p.append('</main><script>' + JS + '</script>' + ('' if ARTIFACT else '</body></html>'))
    return "\n".join(p)


out = page()
for bad in ("—", "–"):
    assert bad not in out, bad
open(sys.argv[1], "w").write(out)
print("wrote", sys.argv[1], len(out) // 1024, "KB")
