using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.UI
{
    // Card gather-place-help (28 Nov, his play): while a lumber camp, a mine or any gatherer is being placed, the spots round the
    // pointer where the rules would take it light up soft green, one mark where its middle may go. Each spot is the rules' own place
    // check (the same question the ghost asks for the pointer); GatherSpotPlan picks the window and keeps the yeses.
    public partial class PlacementTool
    {
        static readonly Color SpotGhost = Tint(GhostTint.Spot);
        const float SpotsEvery = 0.25f;   // seconds between two readings of the answers (they arrive from the rules' thread)

        readonly List<(float x, float y)> litSpots = new List<(float x, float y)>();
        Vector2 spotsAt = new Vector2(float.NaN, float.NaN);
        string spotsKind;
        float spotsReadAt = -1f;
        public IReadOnlyList<(float x, float y)> LitSpots => litSpots;   // proof scenes: the spots lit now

        void MarkGatherSpots(Vector2 p, IUiGame game)
        {
            if (MovingId != 0 || Row.mode != PlaceMode.Point || !Row.Traits.worksNodes) return;
            if (p != spotsAt || Row.kind != spotsKind || Time.unscaledTime - spotsReadAt > SpotsEvery)
            {
                spotsAt = p; spotsKind = Row.kind; spotsReadAt = Time.unscaledTime;
                var lit = GatherSpotPlan.Spots(GatherSpotPlan.Candidates(p.x, p.y, Tile), (x, y) =>
                    game.TryCheck(PointCommand(new Vector2(x, y)), out var r) && r.reason != "unchecked" ? r.ok : (bool?)null);
                litSpots.Clear(); litSpots.AddRange(lit);
            }
            float side = Tile * 0.7f;
            foreach (var s in litSpots) ghost.Tile(new Vector2(s.x, s.y), 0f, new Vector3(side, 0.03f, side), 0.02f, SpotGhost);
        }

        // Card FTT-509: a line from the ghost to the node the rules say it will work; HollowtideUI puts that node's item icon at its end.
        static readonly Color WorksGhost = new Color(SpotGhost.r, SpotGhost.g, SpotGhost.b, 0.75f);
        public Vector2? WorksAt { get; private set; }   // the node at the line's end, null when none is shown
        public string WorksItem { get; private set; }

        void MarkWorksNode(Vector2 p, UiResult check, bool sure)
        {
            WorksAt = null; WorksItem = null;
            if (MovingId != 0 || !Row.Traits.worksNodes) return;
            var line = GatherSpotPlan.WorksLine(sure, check.ok, check.worksAt is Vector2 w ? (w.x, w.y) : ((float, float)?)null, check.worksItem);
            if (line == null) return;
            var to = new Vector2(line.Value.to.x, line.Value.to.y);
            WorksAt = to; WorksItem = line.Value.item;
            ghost.Bar(p, to, 0.12f, 0.06f, WorksGhost);
        }
    }
}
