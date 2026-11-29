using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // FTT-508 (his ask 29 Nov: he could not tell what a mine was mining): one mine beside a node of each ore kind on the abbey. Each must carry the board with the icon
    // of the item the rules gathered there (the first BuildingProduced item of that mine, the rules' own word), and two mines of different kinds show different icons.
    public sealed partial class Parade
    {
        internal static readonly bool Scene_minesigns = Scene("minesigns", "maps/abbey", "proof", "-", "300", p => p.MineSignsScene());

        IEnumerator MineSignsScene()
        {
            string dir = ShotDir("minesigns");
            yield return FishingPrepare();
            GrantPriceOf("mine");
            var wg = WorldGame.Current;
            var hearth = new Vector2(Cur.HearthX, Cur.HearthY);
            // The nearest node of each ore kind (not the trees, not the pond), at least 7 m from the fire.
            var nearest = new Dictionary<string, Vector2>();
            for (int i = 0; i < Cur.NodeCount; i++)
            {
                string k = Cur.NodeKind[i];
                if (k == null || k == "woods" || k == "pond") continue;
                var p = new Vector2(Cur.NodeX[i], Cur.NodeY[i]);
                if ((p - hearth).magnitude < 7f) continue;
                if (!nearest.TryGetValue(k, out var q) || (p - hearth).sqrMagnitude < (q - hearth).sqrMagnitude) nearest[k] = p;
            }
            Check("the map has nodes of two ore kinds or more", nearest.Count >= 2, string.Join(", ", nearest.Keys));
            var mines = new List<(string kind, int id, Vector2 at)>();
            foreach (var kv in nearest)
            {
                if (mines.Count >= 3) break;
                int id = -1; Vector2 at = default;
                yield return PlaceBeside("mine", kv.Value, (i, p) => { id = i; at = p; });
                if (id >= 0) mines.Add((kv.Key, id, at));
            }
            Check("a mine stands beside nodes of two kinds or more", mines.Count >= 2, string.Join(", ", mines.ConvertAll(m => $"{m.kind} {m.id}")));
            var gathered = new Dictionary<int, string>();
            System.Action<int, string, Vector3> made = (b, item, p) => { if (!gathered.ContainsKey(b)) gathered[b] = item; };
            FeelHooks.BuildingProduced += made;
            yield return WaitFor(() => mines.TrueForAll(m => gathered.ContainsKey(m.id)), 90f);
            FeelHooks.BuildingProduced -= made;
            var shown = new HashSet<string>();
            foreach (var m in mines)
            {
                string sign = wg.WorkSignItem(m.id), got = gathered.TryGetValue(m.id, out var g) ? g : null;
                if (sign != null) shown.Add(sign);
                Check($"the mine at the {m.kind} shows the icon of what the rules gathered there", sign != null && sign == got, $"sign {sign ?? "none"}, gathered {got ?? "nothing yet"}");
            }
            Check("mines at different kinds show different icons", shown.Count == mines.Count && mines.Count >= 2, string.Join(", ", shown));
            // The pictures: each mine from four sides, and the first two side by side from above.
            Time.timeScale = 0f;
            foreach (var m in mines) yield return PhotoAround(dir, "mine-" + m.kind, WorldKit.ToWorld(m.at.x, m.at.y, 1.5f), 9f, 35f);
            if (mines.Count >= 2)
            {
                var mid = (mines[0].at + mines[1].at) * 0.5f;
                yield return PhotoAround(dir, "two-mines", WorldKit.ToWorld(mid.x, mid.y, 1.5f), Mathf.Max(12f, (mines[0].at - mines[1].at).magnitude * 0.9f), 50f);
            }
            Time.timeScale = 1f;
        }
    }
}
