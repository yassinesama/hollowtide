using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The marks on the ground: the selection, the tutorial's places, belts that need a look, a box selection, the hero's build queue.
    public partial class HollowtideUI
    {
        void DrawMarks(UiState s)
        {
            marks.Begin();
            EnemyGroupMarks(s);
            FarMessageFrame(s);   // a too far click: the line from the hero to the thing, and the words
            SelectionMarks(s);
            TutorialMarks(s);

            BeltMarks(s);
            if (hero.MoveMarkerAge < 0.7f)
            {
                float k = 1f - hero.MoveMarkerAge / 0.7f;
                marks.Square(hero.MoveMarker, 0.6f + 0.8f * k, new Color(0.4f, 1f, 0.4f, k));
            }
            GroupMarks(s);
            BuildQueueMarks(s);
            // Make gate hovered (19 Nov): the pieces that would become the gate, lit gold on the ground.
            var gp = statsCard.Card.GatePreview;
            if (gp != null) foreach (var piece in gp) marks.Square((piece.from + piece.to) / 2f, Mathf.Max(PlacementTool.Tile * 0.9f, (piece.to - piece.from).magnitude), new Color(1f, 0.82f, 0.3f, 0.75f));
            if (heroPicked && !s.hero.dead) { marks.Square(s.hero.pos, 1.4f, new Color(0.4f, 1f, 0.4f, 0.9f)); if (s.hero.range > 0f) marks.Ring(s.hero.pos, s.hero.range, AttackRing(0.85f)); }   // clicked on his own (11 Nov)
            // A hovered tower's reach, lighter than a selected one's (17 Nov, Yassine: "When I click on a turret, I want to see its
            // range. Or even when I hover them").
            if (hoverBuilding != null && hoverBuilding.id != selection.SelectedId && !Placement.Active) ReachRings(hoverBuilding, Catalog.Row(hoverBuilding.kind), 0.4f);
            HeroRingOn = !s.hero.dead && selection.SelectedId == 0 && !group.Active;
            marks.End();
        }

        // The attack order's red ring, and the selected unit or building with its reach and rally flag.
        void SelectionMarks(UiState s)
        {
            // The enemy the last attack order went at: a red ring until it dies or another order goes out (13 Nov).
            if (attackRingId != 0)
            {
                bool alive = false;
                for (int i = 0; i < s.enemyCount; i++)
                    if (s.enemies[i].id == attackRingId) { alive = true; marks.Ring(s.enemies[i].pos, 0.9f, new Color(1f, 0.25f, 0.2f, 0.95f)); break; }
                if (!alive) attackRingId = 0;
            }
            if (selection.SelectedId != 0)
            {
                if (selection.SelectedIsUnit)
                {
                    for (int i = 0; i < s.unitCount; i++)
                        if (s.units[i].id == selection.SelectedId) { marks.Square(s.units[i].pos, 1.2f, new Color(0.4f, 1f, 0.4f, 0.9f)); if (s.units[i].range > 0f) marks.Ring(s.units[i].pos, s.units[i].range, AttackRing(0.85f)); }
                }
                else
                {
                    var b = s.buildings.Find(x => x.id == selection.SelectedId);
                    if (b != null)
                    {
                        var row = SelectedBox(b);
                        ReachRings(b, row, 0.85f);
                        if (b.hasRally) { marks.Bar(b.pos, b.rally, 0.08f, 0.05f, new Color(1f, 0.85f, 0.3f, 0.7f)); marks.Box(Ghost.Ground(b.rally, 0.9f), new Vector3(0.15f, 1.8f, 0.15f), 0, new Color(1f, 0.85f, 0.3f, 0.95f)); }
                    }
                }
            }
        }

        // What a tutorial step draws on the ground: the old glowing line, the gold demonstration, the suggested places.
        void TutorialMarks(UiState s)
        {
            // First Night's glowing line, once the player stalls on it.
            var tl = s.tutorial;
            // Old First Night only: a guided step is free (12 Nov), and a straight gold line from giver to taker
            // read as "lay it here" beside the real route ghost.
            if (tl.active && tl.stalled && !tl.done && tl.isLine && !TopStrip.GuidedGame(s)) marks.Bar(tl.from, tl.to, 0.5f, 0.1f, new Color(1f, 0.85f, 0.3f, 0.8f));
            // The step's suggested places (19 Nov, the first day: "3 spots highlighted in gold on the ground where a lumber camp could
            // go"): a gold square on the ground each, the size of the building the step places, softly pulsing.
            DemoFrame(tl);
            if (tl.active && !tl.done && tl.spots.Count > 0)
            {
                float side = Catalog.Row(tl.spotsKind ?? tl.barKind)?.size ?? 2f;
                float glow = 0.25f + 0.15f * Mathf.Sin(Time.unscaledTime * 3f);
                foreach (var sp in tl.spots)
                {
                    marks.Box(Ghost.Foot(sp, side / 2f, 0.03f), new Vector3(side, 0.06f, side), 0, new Color(1f, 0.82f, 0.3f, glow));
                    marks.Square(sp, side, new Color(1f, 0.85f, 0.3f, 0.95f));
                }
            }
        }

        // Belts that need a look: a post where one ends in the open or is refused, dashes where a piece broke.
        void BeltMarks(UiState s)
        {
            // A belt that ends in the open: a small yellow post at its end, items will stop there. One that ends at a building
            // that does not take what comes (17 Nov, a belt into the main base, jammed): the same post, red.
            foreach (var b in s.belts)
            {
                if ((!b.deadEnd && !b.endRefused) || (IsSeen != null && !IsSeen(b.to))) continue;
                marks.Box(Ghost.Ground(b.to, 0.5f), new Vector3(0.35f, 1f, 0.35f), 0, b.endRefused ? new Color(1f, 0.3f, 0.2f, 0.95f) : new Color(1f, 0.8f, 0.2f, 0.9f));
            }

            // Broken belt pieces: a dashed red line where the piece was.
            foreach (var g in s.beltGaps)
            {
                if (IsSeen != null && !IsSeen((g.from + g.to) / 2f)) continue;
                var d = g.to - g.from;
                float len = d.magnitude;
                int dashes = Mathf.Max(1, Mathf.FloorToInt(len / 0.5f));
                for (int i = 0; i < dashes; i += 2)
                {
                    var a = g.from + d * (i / (float)dashes);
                    var b = g.from + d * (Mathf.Min(i + 1, dashes) / (float)dashes);
                    marks.Bar(a, b, 0.35f, 0.08f, new Color(1f, 0.3f, 0.2f, 0.85f));
                }
            }
        }

        // A box selection: every member marked on the ground.
        void GroupMarks(UiState s)
        {
            // The hero's ground ring belongs to the world renderer; the UI only says when it is on.
            // A box selection: every member marked, a wall piece along its length.
            foreach (var m in group.Members)
            {
                if (m.thing == GroupThing.Wall) { var w = s.walls.Find(x => x.id == m.id); if (w != null) marks.Bar(w.from, w.to, 0.7f, 0.06f, new Color(0.4f, 1f, 0.4f, 0.9f)); }
                else if (m.thing == GroupThing.Unit) { for (int i = 0; i < s.unitCount; i++) if (s.units[i].id == m.id) marks.Square(s.units[i].pos, 1.2f, new Color(0.4f, 1f, 0.4f, 0.9f)); }
                else if (m.thing == GroupThing.Hero) { if (!s.hero.dead) marks.Square(s.hero.pos, 1.4f, new Color(0.4f, 1f, 0.4f, 0.9f)); }
                else { var b = s.buildings.Find(x => x.id == m.id); if (b != null) SelectedBox(b); }
            }
        }

        // The green square round a selected building, a little wider than its footprint. Gives back its bar row.
        BarRow SelectedBox(UiBuilding b)
        {
            var row = Catalog.Row(b.kind);
            var box = BuildingBox.Of(b.id, b.pos, row != null ? row.size : PlacementTool.Tile);
            marks.SquareLevel(box.centre, box.side + 0.6f, Ghost.FootHeight(b.pos, (row != null && row.size > 0f ? row.size : PlacementTool.Tile) / 2f), new Color(0.4f, 1f, 0.4f, 0.9f));   // FTT-374: every corner at the building's base, not down a cliff
            return row;
        }

        // What the hero still has to walk to and build, drawn pale on the ground.
        void BuildQueueMarks(UiState s)
        {
            // The hero's queued builds (17 Nov, Yassine: placing out of reach is accepted, he walks there and builds): each a pale
            // ghost (a building's box, a wall's line, a ring on a piece to mend), a line from him to the first and on to the next.
            if (s.buildQueue.Count > 0 && !s.hero.dead)
            {
                var ghost = new Color(0.55f, 0.8f, 1f, 0.45f);
                var path = new Color(0.55f, 0.8f, 1f, s.walkingToBuild ? 0.85f : 0.45f);
                Vector2 prev = s.hero.pos;
                foreach (var q in s.buildQueue)
                {
                    if (q.belt != null && q.belt.Count >= 2) { for (int i = 1; i < q.belt.Count; i++) marks.Bar(q.belt[i - 1], q.belt[i], 0.6f, 0.15f, ghost); }   // a belt walked along and laid stretch by stretch
                    else if (q.wall) marks.Bar(q.from, q.to, 0.5f, 0.8f, ghost);
                    else if (q.repairId != 0) marks.Ring(q.spot, 1f, new Color(0.45f, 1f, 0.45f, 0.7f));
                    else { float side = Catalog.Row(q.kind)?.size ?? PlacementTool.Tile; marks.Box(Ghost.Foot(q.pos, side / 2f, 0.6f), new Vector3(side, 1.2f, side), q.rotation, ghost); }
                    marks.Bar(prev, q.spot, 0.08f, 0.05f, path);
                    prev = q.spot;
                }
            }
        }
    }
}
