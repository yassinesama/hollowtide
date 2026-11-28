using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // What a tutorial step shows over the game: the drawn key, the step card, the gold arrow and ring on the map, the lit bar buttons.
    public partial class HollowtideUI
    {
        void KeyHintFrame(UiState s)
        {
            if (keyHint == null) return;
            var t = s.tutorial;
            if (!t.active || t.finished) { keyHint.Hide(); hintStep = null; allowNow.Clear(); return; }
            string step = t.game + ":" + t.step;
            if (step != hintStep)
            {
                allowBefore.Clear();
                if (hintStep != null) allowBefore.AddRange(allowNow);
                allowNow.Clear(); allowNow.AddRange(t.allow);
                hintStep = step; hintUsed = false; weaponAtStep = s.hero.weapon;
            }
            var h = KeyHintPlan.For(t.allow, allowBefore, t.text + " " + t.missionText, k => Catalog.Row(k)?.label, Catalog.ChordOf, k => k == Catalog.PlainBelt?.kind);
            if (h != null && h.Value.kind != null && Placement.Row != null && Placement.Row.kind == h.Value.kind) hintUsed = true;
            if (h != null && h.Value.point == KeyHintPlan.WeaponPoint && s.hero.weapon != weaponAtStep) hintUsed = true;
            keyHint.Refresh(hintUsed || t.done ? null : h);
        }

        void SpotlightFrame(UiState s)
        {
            if (spotlight == null) return;
            var t = s.tutorial;
            // "coverRoad" (19 Nov): while this step places a tower, the road cells its reach covers are lit.
            Placement.CoverRoad = t != null && t.active && !t.done && t.helperKind == "coverRoad";
            // The mission: big, then into the log under the strip; one popup at a time (12 Nov, Yassine).
            bool toastUp = toast != null && toast.gameObject.activeSelf;
            float logLeft = portrait != null && portrait.ScreenRect != null ? HeroPortrait.RightEdge : 8f;
            // The step card is the Tutorial's alone (19 Nov, Yassine: the tutorial is separate from the game); the plain game has none.
            questLog.Refresh(t, CoverUnits(), MissionPlan.PopupHolds(toastUp, banners.Showing, banners.ShownFor), logLeft);
            KeyHintFrame(s);
            TutorialPointerFrame(s, t);
            if (!questLog.Plan.HoldsOthers && heldToast != null) { var w = heldToast; heldToast = null; Say(w); }
            // A card opened in a tutorial tells the sim, for a "click the building" step. A new step sends the card already open
            // again (16 Nov, Yassine stuck on "read the camp's light": his camp was selected before the step began, so nothing went).
            string stepKey = t.active ? t.game + ":" + t.step : null;
            if (stepKey != selectedStep) { selectedStep = stepKey; selectedSent = 0; }
            if (t.active && selection.SelectedId != 0 && selection.SelectedId != selectedSent) { selectedSent = selection.SelectedId; Send(new SelectBuilding { id = selectedSent }); }
            if (selection.SelectedId == 0) selectedSent = 0;
            LightTheStepsButtons(s, t);
            spotlight.Apply(t, spotLit, litTokens);
        }

        // The gold arrow a step puts on the map (over a building, a unit, a hurt wall, a place) and the ring where it sends a unit.
        // Each helper of content names its own spot; a later one in this list wins over an earlier one.
        void TutorialPointerFrame(UiState s, UiTutorial t)
        {
            Vector2? at = null;
            var cam = Cam;
            bool guided = t.Guided && !t.done && cam != null, running = t.active && !t.done && cam != null;
            // A guided step that asks to click a building: over its look building until its card is open.
            if (guided && t.lookAt != 0 && selection.SelectedId != t.lookAt)
            {
                var lb = s.buildings.Find(x => x.id == t.lookAt);
                if (lb != null) AimAt(ref at, cam, lb.pos, 2.5f);
            }
            // "arrowToUnit" (16 Nov, content's "Your fire mage can move: click him, then right click by the gate"): the arrow
            // over the first unit of the step's kind until one of that kind is selected, then over the step's spot.
            if (guided && t.helperKind == "arrowToUnit" && (t.hasSpot || !string.IsNullOrEmpty(t.helperUnit)))
            {
                var world = UnitArrowSpot(s, t);
                if (world.HasValue) AimAt(ref at, cam, world.Value, 2.5f);
            }
            // "arrowToWall" (17 Nov, content's repair step "Press Y, then click the wall"): the arrow over the most hurt piece.
            if (guided && t.helperKind == "arrowToWall")
            {
                float low = 1f;
                var worst = MostHurtWall(s, ref low);
                if (worst != null) AimAt(ref at, cam, (worst.from + worst.to) / 2f, 1.5f);
            }
            // "arrowToHurt" (19 Nov, content's repair lesson): the arrow over the thing most in need, until nothing is hurt.
            if (running && t.helperKind == "arrowToHurt")
            {
                var spot = MostHurtSpot(s);
                if (spot != null) AimAt(ref at, cam, spot.Value, 1.8f);
            }
            // "arrowToBuilding" (sim 1e69c97): the arrow over the nearest building or wall piece of the helper's kind (the gate).
            // With "ui": "focus" (content's towerFocus step), once a building is selected the arrow moves to its Focus first row.
            if (guided && t.helperKind == "arrowToBuilding" && t.hasSpot)
            {
                var row = t.helperUi == "focus" && selection.SelectedId != 0 && !selection.SelectedIsUnit && focusRow != null ? focusRow.TopMiddle : null;
                if (row.HasValue) at = row;
                else AimAt(ref at, cam, t.spot, 2.5f);
            }
            // "arrowToUi" with "ui": "focus" (FTT-479, step "pick Flyers under Focus first"): the arrow over the Focus first row's top edge.
            if (guided && t.helperKind == "arrowToUi" && t.helperUi == "focus" && focusRow != null && focusRow.TopMiddle.HasValue) at = focusRow.TopMiddle;
            // "arrowToPlace" (19 Nov, the guided opening: an arrow on the ground per step): over the step's place, the whole step.
            if (running && t.helperKind == "arrowToPlace" && t.hasSpot && !PlaceMarkDone(s, t)) AimAt(ref at, cam, t.spot, 2.5f);
            worldPointer?.Refresh(at);
            PlaceRingFrame(s, t, cam);
        }

        // Where a spot of the map, this high over the ground, shows on the screen. Behind the camera: at stays as it was.
        void AimAt(ref Vector2? at, Camera cam, Vector2 world, float height)
        {
            var q = cam.WorldToScreenPoint(Ghost.Ground(world, height));
            if (q.z > 0) at = new Vector2(q.x, q.y);
        }

        // "arrowToUnit": the first unit of the step's kind (or the step's spot) until one is selected, then the place to send it.
        Vector2? UnitArrowSpot(UiState s, UiTutorial t)
        {
            bool picked = false;
            for (int i = 0; i < s.unitCount; i++)
                if (selection.SelectedIsUnit && selection.SelectedId == s.units[i].id && (string.IsNullOrEmpty(t.helperUnit) ? t.hasSpot && (s.units[i].pos - t.spot).sqrMagnitude < 4f : s.units[i].kind == t.helperUnit)) { picked = true; break; }
            // Sim 1e69c97: Spot is the unit itself; the place to send it (the helper's "place", the gate side) is Place.
            if (picked) return t.hasPlace ? t.place : (Vector2?)null;
            if (t.hasSpot) return t.spot;
            for (int i = 0; i < s.unitCount; i++) if (s.units[i].kind == t.helperUnit) return s.units[i].pos;
            return null;
        }

        // The wall piece with the smallest share of health left, under low; low comes back as its share. Null: none is hurt that much.
        static UiWall MostHurtWall(UiState s, ref float low)
        {
            UiWall worst = null;
            foreach (var w in s.walls) if (w.maxHp > 0f && w.hp < w.maxHp && w.hp / w.maxHp < low) { low = w.hp / w.maxHp; worst = w; }
            return worst;
        }

        // The thing most in need: a ruin first, else the most hurt building, tower or wall piece (its share of health left).
        Vector2? MostHurtSpot(UiState s)
        {
            Vector2? spot = null; float low = 1f;
            foreach (var b in s.buildings)
            {
                if (b.id == s.hearthfire.id) continue;
                float share = b.wrecked ? 0f : b.maxHp > 0f ? b.hp / b.maxHp : 1f;
                if (share < low - 0.001f || (b.wrecked && spot == null)) { low = share; spot = b.pos; }
            }
            var wall = MostHurtWall(s, ref low);
            if (wall != null) spot = (wall.from + wall.to) / 2f;
            return spot != null && low < 1f ? spot : null;
        }

        // A step's place mark (arrow and ring) is done for the step once the hero has stood in it (WalkPlan.ReachedMark).
        string placeMarkDoneFor;
        bool PlaceMarkDone(UiState s, UiTutorial t) => WalkPlan.ReachedMark(ref placeMarkDoneFor, t.game + ":" + t.step, s.hero.pos.x, s.hero.pos.y, t.spot.x, t.spot.y, PlaceRingMetres + 1f);

        // The place the step sends the unit to (sim Place, the gate side): a pulsing ring on the ground, the whole step.
        void PlaceRingFrame(UiState s, UiTutorial t, Camera cam)
        {
            Vector2[] ring = null;
            bool placeMark = t.helperKind == "arrowToPlace" && t.hasSpot && !PlaceMarkDone(s, t);
            var markAt = t.hasPlace ? t.place : t.spot;
            if ((t.Guided || placeMark) && t.active && !t.done && cam != null && (t.hasPlace || placeMark))
            {
                ring = placeRing;
                for (int i = 0; i < WorldPointer.MarkDots && ring != null; i++)
                {
                    float a = i * Mathf.PI * 2f / WorldPointer.MarkDots;
                    var q = cam.WorldToScreenPoint(Ghost.Ground(markAt + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * PlaceRingMetres, 0.05f));
                    if (q.z <= 0) ring = null; else ring[i] = new Vector2(q.x, q.y);
                }
            }
            worldPointer?.RefreshMark(ring);
        }

        // A guided step lights the bar buttons it brings in, by each button's own rect.
        void LightTheStepsButtons(UiState s, UiTutorial t)
        {
            spotLit.Clear();
            if (t.Guided)
            {
                if (selection.SelectedId != 0)
                {
                    var b = s.buildings.Find(x => x.id == selection.SelectedId);
                    if (!Spotlight.MaySelect(t, selection.SelectedId, b?.kind)) selection.Clear();
                }
                // The button's own rect, never a square guessed round a point (a retina screen showed it off by half a button).
                // Only what this step brings in, until it is done (16 Nov): a kind it still allows from before stays unlit.
                litTokens.Clear();
                litTokens.AddRange(KeyHintPlan.Lit(t.allow, allowBefore, t.done || t.finished));
                foreach (var kind in Spotlight.BarOf(t, Catalog.IsBarKind))
                {
                    if (!litTokens.Contains("bar:" + kind) && !litTokens.Contains(kind)) continue;   // lit by "bar:<kind>" or by its bare name
                    var rt = bar.ButtonRect(kind);
                    if (rt != null) spotLit.Add(Spotlight.ScreenRect(rt));
                }
            }
        }
    }
}
