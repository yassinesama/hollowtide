using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    public sealed partial class WorldGame
    {
        // 17 Nov, the stake trap (feel's Art/Feel/wood-set/stake_trap.glb, one 1 m tile, the enemy from +z; sim 0afa27d: RenderSnapshot
        // TrapCount and per trap From/To, Tiles, Charges of ChargesMax, Burn01, PushedBy). A row of 1 to 4 copies side by side from
        // From to To, its +z turned away from the fire (where the enemies come from). Its look by what is left:
        //   fresh      every stake (Charges == ChargesMax): frame, stakes, stakes_break shown; stubs and burnt hidden
        //   half used  some gone: stakes_break hidden, stubs shown
        //   burnt      it burnt out (TrapGone, kind 1): only stake_trap_burnt, lying 4 s, then gone
        // Pushed: the sim moves From and To each tick, so the row simply follows. Burning (Burn01 > 0) keeps the look and tells feel
        // (FeelHooks.StakeBurnStart and StakeBurnEnd with the trap id), which adds the fire.
        sealed class TrapLook { public int Id; public Transform Row; public readonly List<Transform> Tiles = new List<Transform>(); public int State = -1; public bool Burning; public Vector3 Mid; }
        readonly Dictionary<int, TrapLook> traps = new Dictionary<int, TrapLook>();
        readonly List<(Transform row, float until)> burntTraps = new List<(Transform, float)>();
        readonly HashSet<int> trapSeen = new HashSet<int>();
        readonly List<int> trapGone = new List<int>();
        Transform trapBox;
        const float BurntSeconds = 4f;
        public int TrapsDrawn => traps.Count;   // for the parade's check
        public int TrapTilesDrawn { get { int n = 0; foreach (var t in traps.Values) n += t.Tiles.Count; return n; } }

        Transform Box(ref Transform box, string name)
        {
            if (box != null) return box;
            box = new GameObject(name).transform;
            box.SetParent(transform, false);
            var ls = transform.lossyScale;
            box.localScale = new Vector3(1f / Mathf.Max(0.001f, ls.x), 1f / Mathf.Max(0.001f, ls.y), 1f / Mathf.Max(0.001f, ls.z));
            return box;
        }

        void Traps(RenderSnapshot cur)
        {
            // The burnt ones TrapGone named this frame (Kind 1) are kept as wrecks; the rest just go.
            var burntNow = new HashSet<int>();
            foreach (var e in runner.Events) if (e.Type == Hollowtide.Core.CoreEvents.TrapGone && e.Kind == 1) burntNow.Add(e.Id);

            trapSeen.Clear();
            var model = ArtTable.Model("stake_trap");
            for (int i = 0; i < cur.TrapCount; i++)
            {
                int id = cur.TrapId[i];
                trapSeen.Add(id);
                if (model == null) continue;
                var from = WorldKit.ToWorld(cur.TrapFromX[i], cur.TrapFromY[i]);
                var to = WorldKit.ToWorld(cur.TrapToX[i], cur.TrapToY[i]);
                int tiles = Mathf.Clamp(cur.TrapTiles[i], 1, 4);
                if (!traps.TryGetValue(id, out var t)) traps[id] = t = new TrapLook { Id = id, Row = new GameObject("stake trap " + id).transform };
                if (t.Row.parent != Box(ref trapBox, "stake traps")) t.Row.SetParent(trapBox, false);
                while (t.Tiles.Count < tiles) { var c = Instantiate(model, t.Row).transform; c.name = "stake tile"; t.Tiles.Add(c); t.State = -1; }
                while (t.Tiles.Count > tiles) { Destroy(t.Tiles[t.Tiles.Count - 1].gameObject); t.Tiles.RemoveAt(t.Tiles.Count - 1); }
                // Along the row x, out toward the enemies +z: away from the fire, on the side of the row the fire is not.
                var along = to - from; along.y = 0f;
                var mid = (from + to) / 2f;
                var fire = WorldKit.ToWorld(cur.HearthX, cur.HearthY);
                var away = mid - fire; away.y = 0f;
                Vector3 outward;
                if (along.sqrMagnitude < 0.01f) outward = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
                else
                {
                    var side = Vector3.Cross(Vector3.up, along.normalized);   // one side of the row
                    outward = Vector3.Dot(side, away) >= 0f ? side : -side;
                }
                var turn = Quaternion.LookRotation(outward, Vector3.up);
                for (int k = 0; k < tiles; k++)
                {
                    float u = tiles == 1 ? 0.5f : k / (float)(tiles - 1);
                    var at = Vector3.Lerp(from, to, u);
                    at.y = WorldKit.ToWorld(at.x, at.z).y;
                    t.Tiles[k].SetPositionAndRotation(at, turn);
                }
                t.Mid = mid;
                bool seen = FogRenderer.Revealed(cur, (cur.TrapFromX[i] + cur.TrapToX[i]) / 2f, (cur.TrapFromY[i] + cur.TrapToY[i]) / 2f);
                if (t.Row.gameObject.activeSelf != seen) t.Row.gameObject.SetActive(seen);
                int state = cur.TrapCharges[i] >= cur.TrapChargesMax[i] ? 0 : 1;
                if (state != t.State) { t.State = state; foreach (var tile in t.Tiles) TrapParts(tile, state); }
                bool burning = cur.TrapBurn01[i] > 0f;
                if (burning != t.Burning)
                {
                    t.Burning = burning;
                    if (burning) { FeelHooks.RaiseStakeBurnStart(id, mid); FeelHooks.RaiseStakeBurnRow(id, t.Tiles[0].position, t.Tiles[t.Tiles.Count - 1].position); }
                    else FeelHooks.RaiseStakeBurnEnd(id);
                }
            }
            trapGone.Clear();
            foreach (var id in traps.Keys) if (!trapSeen.Contains(id)) trapGone.Add(id);
            foreach (var id in trapGone)
            {
                var t = traps[id]; traps.Remove(id);
                if (t.Burning) FeelHooks.RaiseStakeBurnEnd(id);
                if (burntNow.Contains(id) && t.Row != null) { foreach (var tile in t.Tiles) TrapParts(tile, 2); burntTraps.Add((t.Row, Time.time + BurntSeconds)); }
                else if (t.Row != null) Destroy(t.Row.gameObject);
            }
            for (int i = burntTraps.Count - 1; i >= 0; i--)
                if (Time.time > burntTraps[i].until) { if (burntTraps[i].row != null) Destroy(burntTraps[i].row.gameObject); burntTraps.RemoveAt(i); }
        }

        // 0 fresh, 1 half used, 2 burnt: which of feel's parts show.
        static void TrapParts(Transform tile, int state)
        {
            Show(Deepest(tile, "stake_trap_frame"), state < 2);
            Show(Deepest(tile, "stake_trap_stakes"), state < 2);
            Show(Deepest(tile, "stake_trap_stakes_break"), state == 0);
            Show(Deepest(tile, "stake_trap_stubs"), state == 1);
            Show(Deepest(tile, "stake_trap_burnt"), state == 2);
        }
    }
}
