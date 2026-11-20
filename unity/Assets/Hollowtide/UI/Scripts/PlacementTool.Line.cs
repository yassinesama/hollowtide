using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.UI
{
    // Drawing a belt or a wall line, frame by frame: press, drag, release, the route between two clicked buildings, the words while nothing is drawn.
    public partial class PlacementTool
    {
        void LineFrame(UiInput input, Vector2 groundRaw, Vector2 p, IUiGame game)
        {
            var state = game.State;
            BeltFlowChevrons(state, groundRaw);
            DoorArrows(state, groundRaw);
            if (ConfirmMode && confirmRequested)
            {
                confirmRequested = false;
                if (!Dragging) { Dragging = true; dragFrom = EndAt(groundRaw, p, game); waypoints.Clear(); }
                else
                {
                    Dragging = false;
                    dragTo = EndAt(groundRaw, p, game);
                    if (SameTile) { if (dragFrom.id == 0) SendPiece(game, PieceAt(dragFrom.p, game)); return; }
                    LayDrawnLine(game, p);
                    return;
                }
            }
            if (input.leftDown && !input.overUi) { pressing = true; drawn = false; gesture = null; lastGhost.Clear(); pressScreen = input.mouse; pressGround = p; pressRaw = groundRaw; }
            // The finger or mouse has to move a little before it counts as drawing.
            if (pressing && !drawn && input.leftHeld && (input.mouse - pressScreen).magnitude > 12f)
            {
                drawn = true; Dragging = true; dragFrom = EndAt(pressRaw, pressGround, game); linePending = false; routed = false; routeFrom = 0; routeNote = null; routeMark = null;
                waypoints.Clear();
                crossed.Clear(); crossOrigin = SnapPoint(pressRaw);
                // The drawn belt goes through BeltGesture, the same code sim's HisBuilds suite replays (14 Nov).
                gesture = Row.mode == PlaceMode.Belt && !ConfirmMode ? new BeltGesture(Tile, new GameBeltAnswers(game, catalog, BeltKind, Tile)) : null;
                gesture?.Press((crossOrigin.x, crossOrigin.y), dragFrom.id);
                if (gesture != null) crossed.Add((0, 0));
                restCell = (0, 0); restSince = Time.unscaledTime;
            }
            if (pressing && (input.leftUp || !input.leftHeld))
            {
                pressing = false;
                if (!drawn) Tap(groundRaw, game);
                else
                {
                    Dragging = false;
                    dragTo = EndAt(groundRaw, p, game);
                    if (SameTile) { Tap(groundRaw, game); return; }
                    LayDrawnLine(game, p);
                }
            }

            // Pressed ON a building (13 Nov, Yassine): it lights green as the belt's start while the button is down.
            if (Row.mode == PlaceMode.Belt)
            {
                int startId = Dragging ? dragFrom.id : pressing ? TileEnd(pressRaw, game).id : 0;
                if (startId != 0) LightStart(state, startId);
            }

            if (Dragging) { DragFrame(groundRaw, p, game, state); return; }

            // The building picked first: outlined, its free output sockets glowing.
            if (routeAskTo != 0) { AskRoute(game); if (routeAskTo != 0) return; }
            RouteStartLit(state, groundRaw);

            if (linePending) { PendingLineFrame(input, groundRaw, game, state); return; }

            IdleLineWords(state, groundRaw, p, game);
        }

        // The drawn line's far end is set, off its first tile: laid when it is a tile long or more, else the words for a short line.
        void LayDrawnLine(IUiGame game, Vector2 p)
        {
            FillLine(game);
            if (Length(pts) >= Tile) ApplyAll(game, p);
            else ShortLine(game, p);
        }

        // Which way belts run, while a belt is in hand: thin chevrons on the belt line under the pointer and at the drawn line's end.
        void BeltFlowChevrons(UiState state, Vector2 groundRaw)
        {
            // The belts' way while a belt tool is in hand (18 Nov evening, Yassine: white arrows on every belt were "horrible"): only
            // on the belt line under the pointer, a small thin chevron in the wood's own tone every 4 pieces. The drawn line: one at its end.
            if (Row.mode == PlaceMode.Belt)
            {
                flowPieces.Clear(); flowBelts.Clear();
                foreach (var bl in state.belts)
                    if (!bl.bridge && (bl.to - bl.from).sqrMagnitude > 0.0001f) { flowPieces.Add(new BeltFlowPlan.Piece(bl.from.x, bl.from.y, bl.to.x, bl.to.y)); flowBelts.Add(bl); }
                int under = BeltFlowPlan.Under(flowPieces, groundRaw.x, groundRaw.y, Tile);
                foreach (int i in BeltFlowPlan.Marked(BeltFlowPlan.Line(flowPieces, under), 4))
                {
                    var bl = flowBelts[i];
                    Chevron(ghost.Over, (bl.from + bl.to) / 2f, (bl.to - bl.from).normalized, FlowChevron);
                }
                if ((Dragging || linePending) && pts.Count >= 2 && (pts[pts.Count - 1] - pts[pts.Count - 2]).sqrMagnitude > 0.0001f)
                    Chevron(ghost.Over, pts[pts.Count - 1], (pts[pts.Count - 1] - pts[pts.Count - 2]).normalized, FlowChevron);
            }
        }

        // The base's doors while a belt is in hand: a small gold arrow in at each door on the side the pointer is near.
        void DoorArrows(UiState state, Vector2 groundRaw)
        {
            // The base's doors while laying a belt (18 Nov, sim no_door): a small thin gold arrow in at each door on the side of the base
            // the pointer is near (18 Nov evening, Yassine: they were too big); the door a drag will end on alone when there is one.
            if (Row.mode == PlaceMode.Belt && state.doors != null && state.doors.Count > 0)
            {
                var centre = Vector2.zero;
                foreach (var d in state.doors) centre += d.pos;
                centre /= state.doors.Count;
                int near = SideMath.SideOf(groundRaw.x - centre.x, groundRaw.y - centre.y);
                foreach (var d in state.doors)
                {
                    bool target = snapDoor.HasValue && (snapDoor.Value - d.pos).sqrMagnitude < 0.01f;
                    if (snapDoor.HasValue ? !target : d.side != near) continue;
                    int a = SideMath.SimToAngle(d.side);
                    var dir = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
                    DrawSocketOn(ghost.Over, d.pos - dir * (Tile / 2f), Tile, a, true, InColor, target ? 0.6f : 0.45f, 0f);   // the base takes in: red
                }
            }
        }

        // The button is down and the line is being drawn: the belt follows the pointer, its far end lights, the line and its price show.
        void DragFrame(Vector2 groundRaw, Vector2 p, IUiGame game, UiState state)
        {
            dragTo = EndAt(groundRaw, p, game);
            // The tiles the pointer crosses, for a belt that follows the mouse (13 Nov). Not on touch: there the map slides.
            // Committed corners plus one live leg (13 Nov, "keep the last turn as true"): PathPlan.Sketch.
            if (gesture != null)
            {
                var snapped = SnapPoint(groundRaw); var c = CellOf(snapped);
                // Resting a quarter of a second on a tile makes a 1 tile turn lock there (14 Nov, his canyon zigzag).
                if (c != restCell) { restCell = c; restSince = Time.unscaledTime; }
                bool rested = Time.unscaledTime - restSince >= BeltGesture.RestSeconds;
                gesture.Move((groundRaw.x, groundRaw.y), TileEnd(groundRaw, game).id, rested);   // raw: the 1 tile step needs intent
            }
            // The far end too (13 Nov, Yassine: "true for output"): a building under the pointer lights green, the belt goes into it.
            if (Row.mode == PlaceMode.Belt && dragTo.id != 0 && dragTo.id != dragFrom.id) { EndLit = dragTo.id; LightGreen(state, dragTo.id); }
            if (SameTile)
            {
                // Still on the first tile: what a click there would do.
                if (dragFrom.id == 0) ShowPiece(game, PieceAt(dragFrom.p, game));
                else { CursorText = ConfirmMode ? "Slide the map to the tile it should reach" : "Drag to the tile it should reach"; CursorColor = UiKit.Text; }
                if (ConfirmMode && dragFrom.id == 0 && CursorColor != UiKit.Bad) CursorText = "Slide the map to the end, or tap Place for one piece";
                return;
            }
            FillLine(game);
            foreach (var w in waypoints) ghost.Square(w, 0.7f, new Color(1f, 1f, 1f, 0.7f));
            ShowLine(game, ConfirmMode ? ". Tap Place to lay it" : "");
            RoadWords();
            return;
        }

        // Click then click: the building picked first stays green as the start, the one under the pointer green as where it goes.
        void RouteStartLit(UiState state, Vector2 groundRaw)
        {
            if (routeFrom != 0)
            {
                var from = state.buildings.Find(x => x.id == routeFrom);
                if (from == null) routeFrom = 0;
                else
                {
                    // Click then click (13 Nov, Yassine): the first building green as the start, the same as a press and
                    // drag, and the building under the pointer green as where it goes.
                    LightStart(state, routeFrom);
                    var under = Picked.At(state, groundRaw, catalog, false);
                    bool target = under.kind == Picked.Kind.Building || under.kind == Picked.Kind.Hearthfire;
                    if (target && under.id != routeFrom) { EndLit = under.id; LightGreen(state, under.id); }
                    CursorText = "Now tap where it should go";
                    CursorColor = UiKit.Text;
                }
            }
        }

        // A line waits to be laid (drawn, or the game's route between two clicked buildings): shown, and laid on Enter or a click on it.
        void PendingLineFrame(UiInput input, Vector2 groundRaw, IUiGame game, UiState state)
        {
            // The route proposed between two clicked buildings: both stay green until it is laid or cancelled.
            if (routed && routedFrom != 0) { LightStart(state, routedFrom); if (routedTo != 0) { EndLit = routedTo; LightGreen(state, routedTo); } }
            if (!routed && !usingRoad) FillLine(game);
            ShowLine(game, routed ? ". Click it or press Enter" : "");
            if (!routed) RoadWords();
            bool enter = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
            bool clickOnIt = routed && input.leftUp && !drawn && OnLine(groundRaw);
            if (enter || clickOnIt)
            {
                linePending = false; routed = false;
                ApplyAll(game, pts[pts.Count - 1]);
            }
            return;
        }

        // Nothing drawn and nothing proposed yet: the game's refusal of a route, else what a click or a drag here would do.
        void IdleLineWords(UiState state, Vector2 groundRaw, Vector2 p, IUiGame game)
        {
            if (routeNote != null) { CursorText = routeNote; CursorColor = UiKit.Bad; if (routeMark is Vector2 rm) MarkTile(rm); }
            if (routeFrom == 0 && routeNote == null && Row.mode == PlaceMode.Belt)
            {
                // Before anything: the one piece a click would lay here, green or red.
                var over = Picked.At(state, groundRaw, catalog, false);
                if (over.kind == Picked.Kind.Building || over.kind == Picked.Kind.Hearthfire)
                {
                    CursorText = ConfirmMode ? "Tap Place to start a belt from this building, slide the map, tap Place at its end" : "Drag from it to lay its belt, or click it then where it goes";
                    CursorColor = UiKit.Text;
                    return;
                }
                ShowPiece(game, PieceAt(SnapPoint(groundRaw), game));
                if (CursorColor != UiKit.Bad) CursorText = (ConfirmMode ? "Tap Place to start a belt here, slide the map, tap Place at its end" : "Click: one belt piece (R turns it). Drag: draw a run, right click adds a bend point") + ". " + CursorText;
                return;
            }
            if (routeFrom == 0 && routeNote == null)
            {
                // Before anything: a small square where a hand drawn line would start.
                ghost.Box(Ghost.Foot(p, Row.size / 2f + 0.1f, 0.15f), new Vector3(Row.size + 0.2f, 0.3f, Row.size + 0.2f), 0, GreenGhost);
                CursorText = Row.mode == PlaceMode.Belt
                    ? "Click a building with a blue arrow to start, then one with a red arrow. Or drag to draw"
                    : (ConfirmMode ? "Tap Place to start the " + Row.label.ToLower() + ", slide the map, tap Place at its end" : "Click and drag to draw a " + Row.label.ToLower()) + StoneSoon();
                CursorColor = UiKit.Text;
            }
        }
    }
}
