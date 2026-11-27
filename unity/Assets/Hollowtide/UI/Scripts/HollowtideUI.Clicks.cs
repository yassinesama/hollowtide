using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // Clicks on the world with no tool in hand, and the box dragged to select many things.
    public partial class HollowtideUI
    {
        // No tool in hand: left click selects, right click moves a barracks rally flag when one is
        // selected and otherwise drives the hero, Escape clears, hovering a tower says how well it is fed.
        void WorldClicks(UiInput input, Vector2? ground, UiState s, ref string cursorText)
        {
            pickScreen = input.mouse;
            // E, or the panel's Edit: the selected building in hand as a ghost.
            if (input.edit && !input.overUi && EditKeyTaken) { if (!MoveGroupNow()) EditSelected(); }
            if (Placement.Active || BuildMode) attackArmed = false;
            else if (AttackMoveFrame(input, ground, s, ref cursorText)) return;
            if (input.cancel && !hero.LoadMenuOpen) { selection.Clear(); group.Clear(); heroPicked = false; nodeCard.Hide(); attackRingId = 0; }
            if (BoxDrag(input, s)) return;
            // Units (and the hero with them) selected: a right click walks them there, or attacks the
            // enemy under it (10 Nov). One unit alone walks, not the hero (9 Nov, 13:27 game).
            if (input.rightDown && ground != null && !input.overUi && OrderRightClick(input, ground.Value, s)) return;
            // Something that can attack is selected: a sword over an enemy.
            // The sword before the click: a left click attacks with the selection, a right click with the hero too (13 Nov).
            if (ground != null && !input.overUi && (CanAttackNow(s) || CanAttackRight(s)) && EnemyAt(s, ground.Value, out _) != 0) { swordWanted = 1; cursorText = CanAttackNow(s) ? "Attack" : "Right click: attack"; }
            if (group.MoveArmed) cursorText = "Right click where they should stand";
            var hit = ground != null && !input.overUi ? Picked.At(s, ground.Value, Catalog, true) : default;
            overlay.LockHover = hit.kind == Picked.Kind.Node && hit.node != null ? hit.node.id : 0;
            // A rock or tree the hero can gather (open, something left): the cursor becomes its material.
            if (hit.kind == Picked.Kind.Node && hit.node != null && hit.node.remaining > 0 && hit.node.openLevel <= s.hearthfire.level) materialWanted = NodePlan.Gives(hit.node.kind) ?? hit.node.kind;
            bool rallyClick = false;
            if (selection.SelectedId != 0 && !selection.SelectedIsUnit)
            {
                var sb = s.buildings.Find(x => x.id == selection.SelectedId);
                var sr = sb != null ? Catalog.Row(sb.kind) : null;
                rallyClick = sr != null && sr.hasRally;
            }
            if (ground == null || input.overUi)
            {
                var none = default(Picked);
                string ignore = null;
                hero.World(new UiInput { weapon = input.weapon, call = input.call, release = input.release, cancel = input.cancel }, null, none, s, ref ignore);
                return;
            }
            if (input.leftDown)
            {
                hero.CloseLoadMenu();
                if (OrderClick(input, hit, ground.Value, s)) return;
                PickAt(hit);
            }
            if (hit.kind == Picked.Kind.Gap)
            {
                var belt = Catalog.PlainBelt;
                float len = (hit.to - hit.from).magnitude;
                int wood = belt != null ? belt.LineCost("wood", len / PlacementTool.Tile) : 0;   // the price is per tile
                cursorText = "Broken belt. Right click to repair it (" + wood + " wood)";
                if (input.rightDown)
                {
                    var cmd = new PlaceBelt();
                    cmd.points.Add(hit.from); cmd.points.Add(hit.to);
                    var at = hit.pos;
                    Game.Send(cmd, r => { overlay.Float(r.ok ? "Repaired" : Catalog.ReasonText(r.reason), at, r.ok ? UiKit.Good : UiKit.Bad); if (!r.ok) Refused(r.reason, at); });
                    return;
                }
            }
            if (input.rightDown && rallyClick)
                Send(new SetRally { barracksId = selection.SelectedId, pos = PlacementTool.SnapPoint(ground.Value) }, ground.Value);
            if (hit.kind == Picked.Kind.Wall)
            {
                var w = s.walls.Find(x => x.id == hit.id);
                if (w != null && w.hp < w.maxHp)
                {
                    var wr = Catalog.Row(w.kind);
                    cursorText = (wr != null ? wr.label : w.kind) + ", " + Mathf.CeilToInt(w.hp) + " of " + Mathf.CeilToInt(w.maxHp) + "\n" + SelectionPanel.WallRepairLine(w, Catalog);
                }
            }
            if (hit.kind == Picked.Kind.Building)
            {
                hoverBuilding = hit.building;
            }
            // The core has no hover card: its lantern's reason goes on the cursor.
            if (hit.kind == Picked.Kind.Hearthfire) cursorText = LightWords.Text(s.hearthfire.light, s.hearthfire.lightReason) ?? cursorText;
            var heroInput = input;
            if (rallyClick) heroInput.rightDown = false;
            hero.World(heroInput, ground, hit, s, ref cursorText);
        }

        // A left click that was no order: what is under it becomes the selection, or the resource card.
        void PickAt(Picked hit)
        {
            group.Clear();
            heroPicked = false;
            if (hit.kind == Picked.Kind.Unit) selection.Select(hit.id, true);
            else if (hit.kind == Picked.Kind.Building || hit.kind == Picked.Kind.Hearthfire || hit.kind == Picked.Kind.Wall || hit.kind == Picked.Kind.Ruin || hit.kind == Picked.Kind.Trap || hit.kind == Picked.Kind.Belt) selection.Select(hit.id, false);   // a belt tile: its card (FTT-221)
            else selection.Clear();
            // A tree clump, rock or deposit: its card with what is left (13 Nov).
            if (hit.kind == Picked.Kind.Node && hit.node != null) nodeCard.Show(hit.node.id); else nodeCard.Hide();
        }

        // A film plays (23 Nov, Yassine: "in the replay i wanna be able to click things, group selector etc just like in the
        // game"): the same picks as above (a click, a double click, shift, the box, an enemy's card), and never an order.
        // Escape lets go of what is picked first; true when it did, so it does not also leave the film.
        bool FilmClicks(UiInput input, UiState s)
        {
            pickScreen = input.mouse;
            var ground = GroundUnder(input.mouse);
            EnemyHoverId = ground != null && !input.overUi ? EnemyAt(s, ground.Value, out _) : 0;
            if (input.cancel && (selection.SelectedId != 0 || group.Active || heroPicked || nodeCard.Open || (enemyCard != null && enemyCard.Shown)))
            {
                ClearPicks(); nodeCard.Hide(); enemyGroup?.Clear(); enemyCard?.Close();
                return true;
            }
            if (BoxDrag(input, s) || !input.leftDown || ground == null || input.overUi) return false;
            var hit = Picked.At(s, ground.Value, Catalog, true);
            if (!OrderClick(input, hit, ground.Value, s)) PickAt(hit);
            return false;
        }

        // ----- the box selection: left drag with nothing in hand -----
        bool boxArmed, boxOn;
        Vector2 boxStart;
        Image boxImage;
        readonly List<int> boxBuildings = new List<int>(), boxWalls = new List<int>(), boxUnits = new List<int>();
        public bool BoxSelecting => boxOn;

        // True while the drag is a box (the click under it is not a click then). On release, the
        // things inside: one becomes the normal selection, several the group panel.
        bool BoxDrag(UiInput input, UiState s)
        {
            if (touch != null) return false;   // a finger slides the map
            if (input.leftDown && !input.overUi) { boxArmed = true; boxStart = input.mouse; }
            if (!boxArmed) { ShowBox(false, default); return false; }
            if (input.leftHeld && !boxOn && (input.mouse - boxStart).magnitude > 10f) boxOn = true;
            var r = Rect.MinMaxRect(Mathf.Min(boxStart.x, input.mouse.x), Mathf.Min(boxStart.y, input.mouse.y), Mathf.Max(boxStart.x, input.mouse.x), Mathf.Max(boxStart.y, input.mouse.y));
            if (boxOn) ShowBox(true, r);
            if (input.leftUp || !input.leftHeld)
            {
                bool was = boxOn;
                boxArmed = boxOn = false;
                ShowBox(false, default);
                if (was) { PickInBox(r, s, input.shift); return true; }
            }
            return boxOn;
        }

        void PickInBox(Rect r, UiState s, bool add)
        {
            if (!Game.TryPickInRect(r, boxBuildings, boxWalls, boxUnits)) ProjectInBox(r, s);
            AddGapsInBox(r, s);
            var list = GroupPanel.From(s, Catalog, boxBuildings, boxWalls, boxUnits, IsSeen);
            // The hero comes too when the box holds him (10 Nov).
            var cam = Cam;
            if (!s.hero.dead && cam != null)
            {
                var q = cam.WorldToScreenPoint(Ghost.Ground(s.hero.pos, 1f));
                if (q.z > 0 && r.Contains(new Vector2(q.x, q.y))) list.Insert(0, OrderPlan.Hero);
            }
            // Nothing of ours in the box but monsters (19 Nov): the monsters as a group.
            if (list.Count == 0 && !add) { var en = EnemiesIn(r, s); if (en.Count > 0) { SelectEnemies(en); return; } }
            // Shift: the box adds to what was selected.
            if (add) list = OrderPlan.Merge(Selected(s, true), list);
            SetSelected(list, s, true);
        }

        // Belt ruins in the box (FTT-317): the game's pick lists buildings, walls and units, so the gaps are caught by their middles.
        void AddGapsInBox(Rect r, UiState s)
        {
            var cam = Cam;
            if (cam == null) return;
            var gaps = new List<(int, float, float)>();
            foreach (var g in s.beltGaps) { var m = (g.from + g.to) / 2f; gaps.Add((g.id, m.x, m.y)); }
            foreach (int id in BeltRuinPlan.InBox(gaps, (x, y) => { var q = cam.WorldToScreenPoint(Ghost.Ground(new Vector2(x, y), 1f)); return q.z > 0 && r.Contains(new Vector2(q.x, q.y)); }, (x, y) => IsSeen == null || IsSeen(new Vector2(x, y))))
                if (!boxBuildings.Contains(id)) boxBuildings.Add(id);
        }

        // The game could not tell: the middles through our own camera, on flat ground.
        void ProjectInBox(Rect r, UiState s)
        {
            boxBuildings.Clear(); boxWalls.Clear(); boxUnits.Clear();
            var cam = Cam;
            if (cam == null) return;
            bool In(Vector2 p, float up) { var q = cam.WorldToScreenPoint(Ghost.Ground(p, up)); return q.z > 0 && r.Contains(new Vector2(q.x, q.y)); }
            foreach (var b in s.buildings) if (In(b.pos, 1f)) boxBuildings.Add(b.id);
            foreach (var w in s.walls) if (In((w.from + w.to) / 2f, 1f)) boxWalls.Add(w.id);
            foreach (var wr in s.wallRuins) if (In((wr.from + wr.to) / 2f, 1f)) boxWalls.Add(wr.id);   // ruins ride with the walls: Restore builds them back
            for (int i = 0; i < s.unitCount; i++) if (In(s.units[i].pos, 0.8f)) boxUnits.Add(s.units[i].id);
        }

        void ShowBox(bool on, Rect r)
        {
            if (boxImage == null)
            {
                if (!on) return;
                boxImage = UiKit.Image("SelectBox", transform, new Color(0.4f, 1f, 0.4f, 0.12f));
                boxImage.raycastTarget = false;
                var o = boxImage.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(0.4f, 1f, 0.4f, 0.9f); o.effectDistance = new Vector2(2, -2);
                var rt = boxImage.rectTransform;
                rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero;
            }
            boxImage.gameObject.SetActive(on);
            if (!on) return;
            float k = canvas.scaleFactor > 0 ? canvas.scaleFactor : 1f;
            boxImage.rectTransform.anchoredPosition = r.min / k;
            boxImage.rectTransform.sizeDelta = r.size / k;
            boxImage.rectTransform.SetAsLastSibling();
        }
    }
}
