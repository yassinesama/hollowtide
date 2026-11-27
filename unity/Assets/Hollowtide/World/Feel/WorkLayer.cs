using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // The world showing its work (shift-feel). It starts by itself with the game, reads the sim's
    // worksites every frame, keeps one worker per lumber camp or mine, the item hops on a refiner no pass
    // draws through, and draws the cut trees and rocks. Nothing here keeps its own clock: every motion comes from the sim's
    // numbers and events.
    public sealed class WorkLayer : MonoBehaviour
    {
        static WorkLayer me;
        // Whether this layer poses bodies this frame (the hero's stack is placed after it, HeroLook.AfterPoses).
        public static int WorkersShown => me != null ? me.workers.Count : 0;   // checks: walking workers kept (none for a machine that moves itself)
        public static bool On => me != null && me.isActiveAndEnabled;
        readonly Dictionary<int, Worker> workers = new Dictionary<int, Worker>();
        readonly HashSet<int> seen = new HashSet<int>();
        readonly List<int> gone = new List<int>();
        readonly CutTrees trees = new CutTrees();
        readonly RockCuts rocks = new RockCuts();
        readonly Dictionary<int, Workshop> shops = new Dictionary<int, Workshop>();
        readonly ItemHops hops = new ItemHops();
        readonly StoreLooks stores = new StoreLooks();
        readonly Emerge emerge = new Emerge();
        BossFeel bosses;
        CreatureMotion creatures;
        ChimneySmoke chimneys;
        TowerRacks racks;
        SeasonLooks seasons;
        BowUsers bowUsers;
        SwingArc swings;
        RuinRebuild rebuilds;
        readonly TowerFlash flashes = new TowerFlash();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            CampLooks.Fill();
            var go = new GameObject("feel: work");
            DontDestroyOnLoad(go);
            me = go.AddComponent<WorkLayer>();
            me.bosses = new BossFeel(go.transform);
            me.creatures = new CreatureMotion(go.transform);
            me.chimneys = new ChimneySmoke(go.transform);
            me.racks = new TowerRacks(go.transform);
            me.seasons = new SeasonLooks(go.transform);
            me.bowUsers = new BowUsers();
            me.swings = new SwingArc(go.transform);
            me.rebuilds = new RuinRebuild(go.transform);
            FeelHooks.BakePose -= BakePose;
            FeelHooks.BakePose += BakePose;
            FeelHooks.ChargeStarted -= ChargeStarted;
            FeelHooks.ChargeStarted += ChargeStarted;
            FeelHooks.ChargeHit -= ChargeHit;
            FeelHooks.ChargeHit += ChargeHit;
            FeelHooks.GroundCrushed -= Crushed;
            FeelHooks.GroundCrushed += Crushed;
            FeelHooks.Destroyed -= Destroyed;
            FeelHooks.Destroyed += Destroyed;
            FeelHooks.TreeTrampled -= Trampled;
            FeelHooks.TreeTrampled += Trampled;
            FeelHooks.RuinRestored -= RuinRestored;
            FeelHooks.RuinRestored += RuinRestored;
            FeelHooks.EnemyLeapt -= Leapt;
            FeelHooks.EnemyLeapt += Leapt;
            FeelHooks.TowerShot -= TowerShot;
            FeelHooks.TowerShot += TowerShot;
            FeelHooks.BuildingProduced -= Produced;
            FeelHooks.BuildingProduced += Produced;
            FeelHooks.HeroGatherTick -= HeroSwing;
            FeelHooks.HeroGatherTick += HeroSwing;
            FeelHooks.NodeDry -= Dry;
            FeelHooks.NodeDry += Dry;
            FeelHooks.BuildingItemOut -= ItemOut;
            FeelHooks.BuildingItemOut += ItemOut;
            FeelHooks.BeltItemArrived -= Arrived;
            FeelHooks.BeltItemArrived += Arrived;
            FeelHooks.RunStarted -= NewRun;
            FeelHooks.RunStarted += NewRun;
            BuildingLights.Sway = BannerSway.Angle;
            FeelShots.StartIfAsked();
            if (FeelClips.On) me.StartCoroutine(ClipFrames());
            FeelClips.ListenForSounds();
            UnitVoice.Start(go);
        }

        // Test runs with -clips: a frame for the moment clips once each frame is drawn.
        static IEnumerator ClipFrames()
        {
            var drawn = new WaitForEndOfFrame();
            while (true)
            {
                yield return drawn;
                FeelClips.EndOfFrame();
            }
        }

        // A new world: ids can repeat, so nothing keyed by an old id stays.
        static void NewRun()
        {
            if (me == null) return;
            foreach (var w in me.workers.Values) w.Remove();
            foreach (var s in me.shops.Values) s.Remove();
            me.workers.Clear();
            me.shops.Clear();
            me.trees.Clear();
            me.rocks.Clear();
            me.hops.Clear();
            me.emerge.Clear();
            me.bosses.Clear();
            me.creatures.Clear();
            FeelClips.Clear();
            me.flashes.Clear();
            me.racks.Clear();
            me.seasons.Clear();
            me.bowUsers.Clear();
            me.swings.Clear();
            AimLegs.Clear();
        }

        // World's baked crowds: the crossbow push on each baked frame, so every baked archer shows the reload, aim, shot and fire draw.
        static void BakePose(string kind, string pose, float t01, Transform model) { if (LookTable.MotionOf(kind).Crossbow) CrossbowShot.PoseAt(model, pose, t01); }

        static void ChargeStarted(int enemy, Vector3 from, Vector3 to, float seconds) { if (me != null) me.bosses.ChargeStarted(enemy, from, to, seconds); }
        static void ChargeHit(int enemy, Vector3 at, bool broke) { if (me != null) me.bosses.ChargeHit(enemy, at, broke); }
        static void Crushed(int enemy, Vector3 at, float reach, Vector3[] units) { if (me != null) me.bosses.Crushed(enemy, at, reach, units); }
        static void Trampled(int node, Vector3 at) { if (me != null) me.bosses.Trampled(node, at); }
        static void RuinRestored(int id, string kind, Vector3 at) { if (me != null) me.rebuilds.Restored(id, kind, at); }
        static void Destroyed(int id, string kind, Vector3 at, bool burnt) { if (me != null) me.bosses.Destroyed(id, kind, at, burnt); }
        static void TowerShot(string kind, Vector3 muzzle, Vector3 direction) { if (me != null) me.flashes.Shot(kind, muzzle, direction); }
        static void Leapt(int enemy,string kind, Vector3 from, Vector3 to, float seconds) { if (me != null) me.bosses.Leapt(enemy, kind, from, to, seconds); }

        // An item reached a refiner or a storehouse by belt: it hops in. A storehouse's side is not
        // known, so it hops from the usual camera's side, where it can be seen.
        static void Arrived(int building, string item, Vector3 at)
        {
            if (me == null) return;
            if (me.stores.IsStorehouse(building))
            {
                var home = FeelHooks.Building(building);
                float half = FeelHooks.BuildingHalf(building);
                if (half <= 0f) half = 1f;
                if (home != null && home.gameObject.activeInHierarchy)
                    me.hops.Add(item, at + Vector3.back * half + Vector3.up * 0.3f, at + Vector3.up * 1.1f, 0.35f, 1f, 0.3f);
                return;
            }
            if (!me.shops.TryGetValue(building, out var shop) || !shop.Home) return;
            if (shop.Home.gameObject.activeInHierarchy) shop.TakeIn(me.hops, item, at);
        }

        // One item out of a camp or mine: the hit. The tree or rock it is working takes it.
        // Out of a refiner: it hops out of the giving side.
        static void Produced(int building, string item, Vector3 at)
        {
            if (me == null) return;
            if (FeelClips.On)   // the sound pages' work clips (-clipevent work.<kind>)
            {
                var all = FeelHooks.Worksites;
                for (int i = 0; i < all.Count; i++) if (all[i].BuildingId == building) { FeelClips.Event("work." + all[i].Kind); break; }
            }
            if (me.shops.TryGetValue(building, out var shop) && shop.Home)
            {
                // The hop out waits for the item to really leave (ItemOut) once this sim sends that; before, on Produced.
                if (!outSeen && shop.Home.gameObject.activeInHierarchy) shop.GiveOut(me.hops, item, at);
                return;
            }
            var sites = FeelHooks.Worksites;
            for (int i = 0; i < sites.Count; i++)
                if (sites[i].BuildingId == building && sites[i].Node != 0)
                {
                    me.trees.Hit(sites[i].Node, at);
                    me.rocks.Hit(sites[i].Node, at);
                    Chips(sites[i].Node);
                    return;
                }
        }

        // Three chips fly off the tree or rock, in sight only: pale off wood, grey off anything else.
        static void Chips(int node)
        {
            var marks = FeelHooks.Marks;
            var root = FeelHooks.Node(node);
            if (marks == null || root == null || !FeelHooks.InSight(root.position.x, root.position.z)) return;
            var kind = LookTable.NodeIs(FeelHooks.NodeKind(node), "trees") ? GroundMarks.Kind.Bone : GroundMarks.Kind.Chip;
            for (int k = 0; k < 3; k++)
            {
                float a = Random.Range(0f, Mathf.PI * 2f);
                marks.Spawn(kind, root.position + Vector3.up * 0.6f, 0.15f, 0.15f, 0.6f, 0f, 0.3f, new Vector3(Mathf.Cos(a), 1f, Mathf.Sin(a)) * 1.6f);
            }
        }

        // An item really left a refiner (sim ItemOut, 10 Nov): it hops out of the giving side now, not when it was made,
        // so a refiner whose out belt is full shows nothing leaving. The makers MakerPass draws handle their own.
        static bool outSeen;

        static void ItemOut(int building, string item, Vector3 at)
        {
            outSeen = true;
            if (me == null || !me.shops.TryGetValue(building, out var shop) || !shop.Home) return;
            // From the building's middle, as on Produced ("at" here is where the item went: the belt's start).
            if (shop.Home.gameObject.activeInHierarchy) shop.GiveOut(me.hops, item, shop.Home.position);
        }

        // The hero's own swing cuts a tree or a rock the same way.
        static void HeroSwing(int node, string item, Vector3 at)
        {
            if (me == null) return;
            var hero = FeelHooks.Hero;
            var from = hero != null ? hero.position : at;
            me.trees.Hit(node, from);
            me.rocks.Hit(node, from);
        }

        static void Dry(int node, string item, Vector3 at, int emptiedBy) { if (me != null) me.trees.Dried(node); }

        // Extractors (a "gather" word on their look row) have a worker, refiners do not. He comes once the frame has risen; a camp
        // coming down works on, so he stays. 21 Nov: the retired drill's name check is gone (no such building in content).
        static bool HasWorker(in FeelHooks.Worksite s) => !s.Wrecked && !s.Rising && FeelKinds.Has(s.Kind, "gather") && !LookTable.BuildingIs(s.Kind, "ownMotion");   // FTT-339: a machine that moves itself (row word ownMotion) has no walking worker

        static bool Mines(in FeelHooks.Worksite s) => FeelKinds.Is(s.Kind, "gather", "ore");

        void LateUpdate()
        {
            var view = WorldKit.GroundRect(Camera.main, 6f);
            seen.Clear();
            var sites = FeelHooks.Worksites;
            for (int i = 0; i < sites.Count; i++)
            {
                var site = sites[i];
                if (!HasWorker(site))
                {
                    if (!site.Wrecked && !FeelKinds.Has(site.Kind, "gather")) Shop(site);
                    else if (!site.Wrecked && !site.Rising && site.Node != 0 && site.Stall == "") trees.Worked(site.Node);
                    continue;
                }
                seen.Add(site.BuildingId);
                if (!workers.TryGetValue(site.BuildingId, out var worker))
                {
                    worker = new Worker(transform, Mines(site));
                    workers[site.BuildingId] = worker;
                }
                worker.Tick(site, view);
                if (site.Node != 0 && site.Stall == "") trees.Worked(site.Node);
            }
            gone.Clear();
            foreach (var id in workers.Keys) if (!seen.Contains(id)) gone.Add(id);
            foreach (var id in gone) { workers[id].Remove(); workers.Remove(id); }
            gone.Clear();
            foreach (var id in shops.Keys) if (!seen.Contains(id)) gone.Add(id);
            foreach (var id in gone) { shops[id].Remove(); shops.Remove(id); }
            trees.Show(view);
            rocks.Show(view);
            stores.Show(view);
            hops.Show();
            emerge.Show();
            bosses.Tick();
            creatures.Show();
            bowUsers.Tick();
            swings.Tick();
            chimneys.Show(Time.time);
            racks.Show(view);
            UnitVoice.Tick();
            seasons.Show(view, Time.deltaTime * FeelHooks.GameSpeed);
            flashes.Show();
            BannerSway.Tick();
            // Last: the stack on the hero's back, after the bow's twist and aim above turned his chest and arms (21 Nov: placed
            // before them, his aimed upper arm went 14 cm into a log).
            HeroLook.AfterPoses();
        }

        // One hammer per refiner, made once the building is in sight and at full height (its size can
        // only be measured then: a frame's root is squashed), and made again if it was rebuilt.
        void Shop(in FeelHooks.Worksite site)
        {
            var building = FeelHooks.Building(site.BuildingId);
            if (building == null) return;
            seen.Add(site.BuildingId);
            if (shops.TryGetValue(site.BuildingId, out var shop) && shop.Home != building) { shop.Remove(); shops.Remove(site.BuildingId); shop = null; }
            if (shop == null)
            {
                if (!building.gameObject.activeInHierarchy || building.localScale.y < 1f) return;
                shop = new Workshop(building, FeelHooks.BuildingHalf(site.BuildingId), site.Kind);
                shops[site.BuildingId] = shop;
            }
        }
    }
}
