using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // The world showing its work (shift-feel). It starts by itself with the game, reads the sim's
    // worksites every frame, keeps one woodcutter per lumber camp and draws the trees that were cut.
    // Nothing here keeps its own clock: every motion comes from the sim's numbers and events.
    public sealed class WorkLayer : MonoBehaviour
    {
        static WorkLayer me;
        readonly Dictionary<int, Woodcutter> cutters = new Dictionary<int, Woodcutter>();
        readonly HashSet<int> seen = new HashSet<int>();
        readonly List<int> gone = new List<int>();
        readonly CutTrees trees = new CutTrees();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            CampLooks.Fill();
            var go = new GameObject("feel: work");
            DontDestroyOnLoad(go);
            me = go.AddComponent<WorkLayer>();
            FeelHooks.BuildingProduced -= Produced;
            FeelHooks.BuildingProduced += Produced;
            FeelHooks.HeroGatherTick -= HeroSwing;
            FeelHooks.HeroGatherTick += HeroSwing;
            FeelHooks.NodeDry -= Dry;
            FeelHooks.NodeDry += Dry;
            FeelShots.StartIfAsked();
        }

        // One wood out of a camp: the hit. The tree its woodcutter is working takes it.
        static void Produced(int building, string item, Vector3 at)
        {
            if (me == null) return;
            var sites = FeelHooks.Worksites;
            for (int i = 0; i < sites.Count; i++)
                if (sites[i].BuildingId == building && sites[i].Node != 0) { me.trees.Hit(sites[i].Node, at); return; }
        }

        // The hero's own swing cuts a tree the same way.
        static void HeroSwing(int node, string item, Vector3 at)
        {
            if (me == null) return;
            var hero = FeelHooks.Hero;
            me.trees.Hit(node, hero != null ? hero.position : at);
        }

        static void Dry(int node, string item, Vector3 at, int emptiedBy) { if (me != null) me.trees.Dried(node); }

        static bool Cuts(in FeelHooks.Worksite s) =>
            !s.Wrecked && (s.Kind == "lumber_camp" || (s.Kind == "drill" && s.Node != 0 && FeelHooks.NodeKind(s.Node) == "woods"));

        void LateUpdate()
        {
            var view = WorldKit.GroundRect(Camera.main, 6f);
            seen.Clear();
            var sites = FeelHooks.Worksites;
            for (int i = 0; i < sites.Count; i++)
            {
                var site = sites[i];
                if (!Cuts(site)) continue;
                seen.Add(site.BuildingId);
                if (!cutters.TryGetValue(site.BuildingId, out var cutter))
                {
                    cutter = new Woodcutter(transform);
                    cutters[site.BuildingId] = cutter;
                }
                cutter.Tick(site, view);
                if (site.Node != 0 && site.Stall == "") trees.Worked(site.Node);
            }
            gone.Clear();
            foreach (var id in cutters.Keys) if (!seen.Contains(id)) gone.Add(id);
            foreach (var id in gone) { cutters[id].Remove(); cutters.Remove(id); }
            trees.Show(view);
        }
    }
}
