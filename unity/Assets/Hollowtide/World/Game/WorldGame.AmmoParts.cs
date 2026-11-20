using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // 18 Nov (Yassine: see which ammo a tower shoots; feel 46e8e0b2): a tower model holds one loaded part per ammo, named
    // <kind>_ammo_<projectile> (arrow_tower_ammo_stoneArrow, ballista_mast_ammo_ironBolt, volley_tower_ammo_stoneVolley). The one for
    // the tower's last shot is shown, the others hidden; before its first shot, the wood one. The flying missile follows the shot's own
    // projectile (ShotLook by name), so both switch together. A level change rebuilds the model: its parts are found again.
    public sealed partial class WorldGame
    {
        // A new run starts this part again (WorldGame.PerRun: each part declares its own reset, beside its state).
        static readonly bool newRunAmmoParts = PerRun(w => { w.ammoParts.Clear(); w.lastShotProj.Clear(); });

        sealed class AmmoParts { public Transform Model; public readonly List<(string proj, Transform part)> Parts = new List<(string, Transform)>(); public string Shown; }
        readonly Dictionary<int, AmmoParts> ammoParts = new Dictionary<int, AmmoParts>();
        readonly Dictionary<int, string> lastShotProj = new Dictionary<int, string>();
        readonly HashSet<int> ammoSeen = new HashSet<int>();
        public int AmmoPartsShown { get; private set; }   // towers showing an ammo part this frame (barshots)

        static string WoodAmmo(string kind) => LookTable.BuildingWord(kind, "ammoPart");   // "arrow", "bolt", "volley": the row's word, null for a tower that shows none

        void ShowAmmoParts(RenderSnapshot cur)
        {
            if (cur == null) return;
            var sim = runner.Sim;
            foreach (var e in runner.Events)
                if (e.Type == EventTypes.ShotFired && SimIds.IsBuilding(e.Id) && e.Kind >= 0 && e.Kind < sim.ProjectileNames.Count) lastShotProj[e.Id] = sim.ProjectileNames[e.Kind];
            ammoSeen.Clear(); AmmoPartsShown = 0;
            for (int i = 0; i < cur.BuildingCount; i++)
            {
                int k = cur.BuildingKind[i];
                string kind = k >= 0 && k < sim.BuildingNames.Count ? sim.BuildingNames[k] : null;
                string wood = WoodAmmo(kind);
                if (wood == null) continue;
                int id = cur.BuildingId[i];
                ammoSeen.Add(id);
                var root = buildings.Find(id);
                if (root == null) continue;
                if (!ammoParts.TryGetValue(id, out var ap)) ammoParts[id] = ap = new AmmoParts();
                // The model under the root changes on an upgrade (stone, iron): find the parts again.
                var model = root.childCount > 0 ? root.GetChild(0) : root;
                if (ap.Model != model)
                {
                    ap.Model = model; ap.Parts.Clear(); ap.Shown = null;
                    string prefix = kind + "_ammo_";
                    foreach (var t in model.GetComponentsInChildren<Transform>(true))
                        if (t.name.StartsWith(prefix)) ap.Parts.Add((t.name.Substring(prefix.Length), t));
                }
                if (ap.Parts.Count == 0) continue;
                string want = lastShotProj.TryGetValue(id, out var p) ? p : wood;
                if (ap.Shown != want)
                {
                    bool any = false;
                    foreach (var (proj, part) in ap.Parts) { bool on = proj == want; any |= on; if (part.gameObject.activeSelf != on) part.gameObject.SetActive(on); }
                    if (!any) foreach (var (proj, part) in ap.Parts) if (proj == wood) part.gameObject.SetActive(true);   // an ammo with no part of its own: the wood one
                    ap.Shown = want;
                }
                AmmoPartsShown++;
            }
            if (ammoParts.Count > ammoSeen.Count)
            {
                var gone = new List<int>();
                foreach (var id in ammoParts.Keys) if (!ammoSeen.Contains(id)) gone.Add(id);
                foreach (var id in gone) { ammoParts.Remove(id); lastShotProj.Remove(id); }
            }
        }
    }
}
