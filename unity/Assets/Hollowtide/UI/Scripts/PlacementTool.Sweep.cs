using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.UI
{
    // The tools that sweep over what is built: holding a belt run, taking things down, mending walls.
    public partial class PlacementTool
    {
        void FindRun(UiState s, UiBelt start) => FindRunInto(run, s, start);

        // The belt ids of the run a tile belongs to (the tiles joined end to end, stopping at a fork), for the world to light up
        // the selected run (26 Nov, FTT-221). Empty when the id is no belt tile.
        public static void RunIds(UiState s, int id, List<int> into)
        {
            into.Clear();
            var start = s.belts.Find(b => b.id == id);
            if (start == null) return;
            var tiles = new List<UiBelt>();
            FindRunInto(tiles, s, start);
            foreach (var b in tiles) into.Add(b.id);
        }

        static void FindRunInto(List<UiBelt> run, UiState s, UiBelt start)
        {
            run.Clear();
            run.Add(start);
            bool grew = true;
            while (grew)
            {
                grew = false;
                foreach (var b in s.belts)
                {
                    if (run.Contains(b)) continue;
                    foreach (var r in run)
                        if (((b.from - r.to).sqrMagnitude < 0.01f || (b.to - r.from).sqrMagnitude < 0.01f) && !Fork(s, b.from) && !Fork(s, b.to)) { run.Add(b); grew = true; break; }
                }
            }
        }

        // A point where more than two belt ends meet: the run stops there, as the sim's RemoveBeltRun does (14 Nov).
        static bool Fork(UiState s, Vector2 q)
        {
            int ends = 0;
            foreach (var b in s.belts) { if ((b.from - q).sqrMagnitude < 0.01f) ends++; if ((b.to - q).sqrMagnitude < 0.01f) ends++; }
            return ends > 2;
        }

        // Take down: press and stay still on a belt (14 Nov, Yassine) and after HoldForRun the whole joined line goes
        // (RemoveBeltRun), its tiles lighting up while the press builds. A short click takes one tile; moving off sweeps.
        public const float HoldForRun = 0.5f;
        int holdBelt; float holdSince; Vector2 holdScreen, holdAt;
        public float HoldProgress => holdBelt == 0 ? 0f : Mathf.Clamp01((Time.unscaledTime - holdSince) / HoldForRun);   // shots

        // True while a hold on a belt is deciding; it draws and sends what it decides.
        bool BeltHold(UiInput input, IUiGame game)
        {
            if (holdBelt == 0) return false;
            var s = game.State;
            var piece = s.belts.Find(b => b.id == holdBelt);
            if (piece == null) { holdBelt = 0; return false; }
            int id = holdBelt;
            if (!input.leftHeld)
            {
                // A short click: this tile, as before.
                holdBelt = 0;
                SendNow(game, new Remove { id = id }, holdAt, new Pending { a = holdAt, size = 0.5f, height = 0.1f });
                return true;
            }
            if ((input.mouse - holdScreen).magnitude > 12f)
            {
                // He moved: the sweep, starting with the tile he pressed.
                holdBelt = 0;
                SendNow(game, new Remove { id = id }, holdAt, new Pending { a = holdAt, size = 0.5f, height = 0.1f });
                return false;
            }
            FindRun(s, piece);
            float t = HoldProgress;
            var lit = new Color(1f, 0.25f, 0.2f, 0.2f + 0.45f * t);
            foreach (var b in run) BeltBars(ghost, b, 0.8f, 0.4f + 0.3f * t, lit);
            CursorText = run.Count > 1 ? "Keep holding: the whole line (" + run.Count + " tiles)" : "Take down this belt tile"; CursorColor = UiKit.Text;
            if (t < 1f) return true;
            holdBelt = 0;
            var shape = new Pending { line = true, size = 0.8f, height = 0.1f };
            foreach (var b in run) { shape.pts.Add(b.from); shape.pts.Add(b.to); sweepDone.Add(b.id); }
            SendNow(game, new RemoveBeltRun { id = id }, holdAt, shape);
            return true;
        }

        // Take down and Repair act on a press, and while it is held on everything passed over. With a
        // mouse that is the left button; on touch the Place button, the map sliding under the cross.
        readonly HashSet<int> sweepDone = new HashSet<int>();
        readonly HashSet<Vector2> bridgesTaken = new HashSet<Vector2>();
        bool sweeping, heldLast, actedThisHold;
        public bool PlaceHeld { get; set; }

        // True on the frame of the press. sweep says this is a later frame of the same hold.
        bool SweepPress(UiInput input, out bool sweep)
        {
            bool press;
            if (ConfirmMode)
            {
                // The button's click comes on release: a hold has acted by then, so it is ignored.
                press = (PlaceHeld && !heldLast) || runRequested || (confirmRequested && !actedThisHold);
                sweep = PlaceHeld && !press;
                actedThisHold = PlaceHeld;
                heldLast = PlaceHeld;
                confirmRequested = false;
            }
            else
            {
                press = input.leftDown && !input.overUi;
                sweep = !press && sweeping && input.leftHeld;
                sweeping = press || (sweeping && input.leftHeld);
            }
            if (press) { sweepDone.Clear(); bridgesTaken.Clear(); }
            return press;
        }

        void DismantleFrame(UiInput input, Vector2 g, IUiGame game)
        {
            var state = game.State;
            bool take = SweepPress(input, out bool sweep);
            bool wantRun = runRequested;
            runRequested = false;
            if (!ConfirmMode && BeltHold(input, game)) return;
            var hit = Picked.At(state, g, catalog, false);
            TargetIsBelt = false;
            bool tree = hit.kind == Picked.Kind.Node && NodePlan.IsTrees(hit.node.kind);
            if (hit.kind == Picked.Kind.None || (hit.kind == Picked.Kind.Node && !tree) || hit.kind == Picked.Kind.Hearthfire || hit.kind == Picked.Kind.Gap)
            {
                CursorText = ConfirmMode ? "Slide the map to a building, a belt, a wall or a tree" : "Click a building, a belt, a wall or a tree"; CursorColor = UiKit.Text;
                return;
            }
            var red = new Color(1f, 0.25f, 0.2f, 0.55f);
            var pale = new Color(1f, 0.45f, 0.35f, 0.3f);
            bool isBelt = hit.kind == Picked.Kind.Belt, crossed = false;
            var heldTile = SnapPoint(g);
            if (isBelt)
            {
                var piece = state.belts.Find(b => b.id == hit.id);
                crossed = piece != null && piece.bridge && state.belts.Exists(b => b != piece && OnTile(b, heldTile));
                if (piece != null) FindRun(state, piece); else run.Clear();
                TargetIsBelt = run.Count > 1;
                foreach (var b in run) if (b != piece) BeltBars(ghost, b, 0.7f, 0.4f, pale);
            }
            if (hit.kind == Picked.Kind.Building || tree) ghost.Box(Ghost.Foot(hit.pos, hit.size / 2f, 0.6f), new Vector3(hit.size, 1.2f, hit.size), 0, red);   // round the building, where it stands
            else if (isBelt) BeltBars(ghost, new UiBelt { from = hit.from, to = hit.to }, 0.8f, 0.6f, red);
            else ghost.Bar(hit.from, hit.to, 0.8f, 0.6f, red);
            var check = Ask(game, new Remove { id = hit.id }, out _);
            string unit = "tile";
            string name = hit.kind == Picked.Kind.Building ? (catalog.Row(hit.building.kind)?.label ?? hit.building.kind) : isBelt ? "belt " + unit : "wall";
            bool comingDown = UiCatalog.ComingDown(state, hit.id);
            if (!check.ok) { CursorText = catalog.ReasonText(check.reason, state, hit.id); CursorColor = UiKit.Bad; }
            // Already on its way out (12 Nov): a second Take down does nothing, so the cursor says so, no toggle.
            else if (comingDown) { CursorText = "Already coming down"; CursorColor = UiKit.TextDim; }
            else if (TargetIsBelt)
            {
                CursorText = ConfirmMode
                    ? "Take down this " + unit + ", or the whole run (" + run.Count + " " + unit + "s)"
                    : "Click: this " + unit + ". Shift click: the whole run (" + run.Count + " " + unit + "s)";
                CursorColor = UiKit.Text;
            }
            else if (tree) { CursorText = "Take down the tree (no wood)"; CursorColor = UiKit.Text; }
            else { CursorText = "Take down the " + name.ToLower(); CursorColor = UiKit.Text; }
            if (crossed && check.ok && !comingDown) CursorText += ". Takes the bridge first";

            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool whole = TargetIsBelt && (ConfirmMode ? wantRun : shift);
            // A hold takes each new thing it passes, one piece at a time, and skips what the game refuses
            // and what is already coming down: a second Take down would stop that one. The belt under a
            // bridge the hold just took stays: it needs its own click.
            if (sweep && check.ok && !comingDown && !sweepDone.Contains(hit.id) && !bridgesTaken.Contains(heldTile)) take = true;
            if (!take) return;
            sweepDone.Add(hit.id);
            if (crossed) bridgesTaken.Add(heldTile);
            // A fresh mouse press on a belt, no shift: wait to see if it is a click, a hold or a sweep (BeltHold).
            if (!ConfirmMode && isBelt && !whole && !sweep)
            {
                holdBelt = hit.id; holdSince = Time.unscaledTime; holdScreen = input.mouse; holdAt = hit.pos;
                return;
            }
            if (whole)
            {
                var shape = new Pending { line = true, size = 0.8f, height = 0.1f };
                foreach (var b in run) { shape.pts.Add(b.from); shape.pts.Add(b.to); sweepDone.Add(b.id); }
                SendNow(game, new RemoveBeltRun { id = hit.id }, hit.pos, shape);
            }
            else
                SendNow(game, new Remove { id = hit.id }, hit.pos, new Pending { a = hit.pos, size = 0.5f, height = 0.1f });
        }

        // Repair: a press on a damaged wall mends it whole from the pile, and the game names the price.
        void RepairFrame(UiInput input, Vector2 g, IUiGame game)
        {
            bool mend = SweepPress(input, out bool sweep);
            runRequested = false;
            var hit = Picked.At(game.State, g, catalog, false);
            if (hit.kind != Picked.Kind.Wall)
            {
                CursorText = ConfirmMode ? "Slide the map to a damaged wall" : "Click a damaged wall"; CursorColor = UiKit.Text;
                return;
            }
            var check = Ask(game, new RepairWall { id = hit.id }, out _);
            ghost.Bar(hit.from, hit.to, 0.8f, 0.6f, check.ok ? new Color(0.3f, 1f, 0.45f, 0.55f) : new Color(1f, 0.25f, 0.2f, 0.55f));
            CursorColor = check.ok ? UiKit.Text : UiKit.Bad;
            CursorText = check.ok ? "Mend: " + WoodPay.Words(WoodPay.Of(check.cost), PileNow, catalog.ItemName)
                : check.missing != null && check.missing.Count > 0 ? "Mend: " + catalog.Words.Short(check.missing)
                : catalog.ReasonText(check.reason, game.State, hit.id);
            if (mend || (sweep && check.ok && !sweepDone.Contains(hit.id)))
            {
                sweepDone.Add(hit.id);
                SendNow(game, new RepairWall { id = hit.id }, hit.pos, new Pending { a = hit.pos, size = 0.5f, height = 0.1f });
            }
        }

        // Upgrade belts (26 Nov, FTT-233): a press on a belt tile steps it one level up its ladder, and while it is held every tile
        // passed over steps too, each paid at its own price (UpgradeBuilding on the tile, the game's rules 131). The cursor names the price.
        void UpgradeBeltsFrame(UiInput input, Vector2 g, IUiGame game)
        {
            bool press = SweepPress(input, out bool sweep);
            runRequested = false;
            var hit = Picked.At(game.State, g, catalog, false);
            if (hit.kind != Picked.Kind.Belt)
            {
                CursorText = ConfirmMode ? "Slide the map to a belt" : "Click or sweep over belts"; CursorColor = UiKit.Text;
                return;
            }
            var check = Ask(game, new UpgradeBuilding { id = hit.id }, out _);
            // A crossed tile holds two belts and Picked.At gives the bridge on top: when the bridge cannot go up (top of its ladder, or
            // not enough), the belt under it is the one this press upgrades.
            if (!check.ok)
            {
                var tile = SnapPoint(g);
                foreach (var other in game.State.belts)
                {
                    if (other.id == hit.id || !OnTile(other, tile)) continue;
                    var alt = Ask(game, new UpgradeBuilding { id = other.id }, out _);
                    if (!alt.ok) continue;
                    check = alt; hit.id = other.id; hit.from = other.from; hit.to = other.to; hit.pos = (other.from + other.to) / 2f;
                    break;
                }
            }
            BeltBars(ghost, new UiBelt { from = hit.from, to = hit.to }, 0.8f, 0.6f, check.ok ? new Color(0.3f, 1f, 0.45f, 0.55f) : new Color(1f, 0.25f, 0.2f, 0.55f));
            CursorColor = check.ok ? UiKit.Text : UiKit.Bad;
            CursorText = check.ok ? "Upgrade: " + WoodPay.Words(WoodPay.Of(check.cost), PileNow, catalog.ItemName)
                : check.missing != null && check.missing.Count > 0 ? "Upgrade: " + catalog.Words.Short(check.missing)
                : catalog.ReasonText(check.reason, game.State, hit.id);
            if (press || (sweep && check.ok && !sweepDone.Contains(hit.id)))
            {
                sweepDone.Add(hit.id);
                SendNow(game, new UpgradeBuilding { id = hit.id }, hit.pos, new Pending { a = hit.pos, size = 0.5f, height = 0.1f });
            }
        }
    }
}
