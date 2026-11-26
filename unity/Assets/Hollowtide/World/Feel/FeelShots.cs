using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // Proof pictures for the feel layer, taken on the sim's own moments so a shot lands on the hit, not
    // near it. Started with -feelshots <folder> on the Mac app, with a camp already working: the
    // switch -switch place=lumber_camp_-13_-23 plus a belt switch does it on the default map. Add
    // -feelkind mine to watch a mine instead of a lumber camp. It puts the camera on the first such
    // building's tree or rock, side on so nothing stands between it and the worker, saves five
    // pictures, then quits: 1 the wind up before the first hit, 2 the first hit, 3 a hit with under
    // half of it left, 4 dry, 5 the worker at his next one. A run that never gets that far quits by
    // itself after GiveUpAfter seconds with the pictures it has. With -feelkind combiner (or any
    // refiner) there is no tree: it saves 1-item-in, 2-pounding and 3-item-out, then quits. Whatever
    // it watches, a stall of a second or more saves one stall-<reason> picture per reason. With
    // -feelkind arrow_tower or storehouse it saves one store-<what it shows> picture each time what the
    // building shows changes, up to MostStoreShots, then quits. With -feelkind portal it looks at the
    // first portal and, from the moment the first enemies stand in view, saves one portal-<seconds>
    // picture at each of PortalFrames, then quits. With -feelrise <kind> it looks at the first such
    // building going up, saves rise-half at half height and rise-done WaitAfterRise seconds after it
    // stands, then quits: the hammer, the crates and the worker must only show in the second. With
    // world's -feelboss <kind> it saves a boss-<blow> picture just after each of the first MostBlows
    // fire breaths, burnt down collapses, charge hits, ground crushes or landings, then quits.
    public sealed class FeelShots : MonoBehaviour
    {
        const float CameraDistance = 14f, GiveUpAfter = 240f, WaitAfterDry = 2f, WaitAfterNext = 6f, WaitToQuit = 1.5f, WaitAfterRise = 6f;

        const string PortalMode = "portal";
        bool portal;
        string folder, kind;   // with no -feelkind: the kind that gathers wood (the look table), set in StartIfAsked
        int camp, tree, step;
        float dryAt = -1f, quitAt = -1f, started, stallSince = -1f;
        bool refiner, sawIn, sawPounding, sawOut;
        string stall = "";
        readonly HashSet<string> stallsSaved = new HashSet<string>();
        const int MostStoreShots = 6;
        int store, storeShots;
        string storeShows;
        static readonly float[] PortalFrames = { 0.3f, 0.8f, 1.3f, 1.8f, 2.4f, 3.2f };
        CrowdRenderer enemies;
        bool lookingAtPortal;
        float firstSeen = -1f;
        int portalShots;
        string riseKind;
        Transform rising;
        int riseStep;
        float roseAt;
        const float BlowLate = 0.12f;
        const int MostBlows = 4;
        bool boss;
        int blows;
        readonly List<(string Name, float At)> blowShots = new List<(string, float)>();

        // A boss blow: a picture just after it lands (the puff and the shake at their biggest). The
        // hound's landing is the air time later, in game seconds.
        void Blow(string name, float later = 0f)
        {
            if (!boss || blows >= MostBlows) return;
            blows++;
            float speed = Mathf.Max(1, FeelHooks.GameSpeed);
            blowShots.Add((name + "-" + blows, Time.realtimeSinceStartup + later / speed + BlowLate));
        }

        void WatchBoss(float now)
        {
            for (int i = blowShots.Count - 1; i >= 0; i--)
            {
                if (now < blowShots[i].At) continue;
                Save("boss-" + blowShots[i].Name);
                blowShots.RemoveAt(i);
            }
            if (blows >= MostBlows && blowShots.Count == 0) quitAt = now + WaitToQuit;
        }

        public static void StartIfAsked()
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] != "-feelshots") continue;
                var go = new GameObject("feel: shots");
                DontDestroyOnLoad(go);
                var shots = go.AddComponent<FeelShots>();
                shots.folder = args[i + 1];
                for (int k = 0; k + 1 < args.Length; k++)
                {
                    // "-feelkind portal" is a picture mode (the enemy portal), not a kind of the content.
                    if (args[k] == "-feelkind") { shots.kind = args[k + 1]; shots.portal = args[k + 1] == PortalMode; }
                    if (args[k] == "-feelrise") shots.riseKind = args[k + 1];
                    if (args[k] == "-feelboss") shots.boss = true;
                }
                shots.kind ??= LookTable.BuildingWith("gather", "wood");
                // The breath twice: puffs half way down the cone, then the flames licking on what caught.
                FeelHooks.FireBreath += (id, mouth, facing, half, reach) => { shots.Blow("breath", 0.25f); shots.Blow("burning", 1.5f); };
                FeelHooks.Destroyed += (id, what, at, burnt) => { if (burnt) shots.Blow("burnt"); };
                FeelHooks.ChargeHit += (id, at, broke) => shots.Blow(broke ? "charge-broke" : "charge");
                FeelHooks.GroundCrushed += (id, at, reach, units) => shots.Blow("crushed");
                FeelHooks.EnemyLeapt += (id, what, from, to, seconds) => shots.Blow("landed", seconds);
                shots.started = Time.realtimeSinceStartup;
                System.IO.Directory.CreateDirectory(shots.folder);
                FeelHooks.BuildingProduced += shots.Produced;
                FeelHooks.NodeDry += shots.Dried;
                FeelHooks.BeltItemArrived += shots.Arrived;
                return;
            }
        }

        void Save(string name)
        {
            Debug.Log("feelshots: " + name);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder, name + ".png"));
        }

        void Arrived(int building, string item, Vector3 at)
        {
            if (!refiner || building != camp || sawIn) return;
            sawIn = true;
            Save("1-item-in");
        }

        void Produced(int building, string item, Vector3 at)
        {
            if (refiner && building == camp && !sawOut) { sawOut = true; Save("3-item-out"); return; }
            if (building != camp || tree == 0) return;
            if (step == 1) { Save("2-first-hit"); step = 2; }
            else if (step == 2 && FeelHooks.NodeLeft(tree) < 0.5f) { Save("3-half-gone"); step = 3; }
        }

        void Dried(int node, string item, Vector3 at, int emptiedBy)
        {
            if (node == tree && step == 3) { dryAt = Time.realtimeSinceStartup; step = 4; }
        }

        void LateUpdate()
        {
            float now = Time.realtimeSinceStartup;
            if (now - started > GiveUpAfter && quitAt < 0f) { Debug.Log("feelshots: gave up at step " + step); Application.Quit(); }
            if (quitAt >= 0f) { if (now > quitAt) Application.Quit(); return; }
            if (boss) { WatchBoss(now); return; }
            if (riseKind != null) { WatchRise(now); return; }
            if (FeelKinds.Has(kind, "store")) { WatchStore(now); return; }
            if (portal) { WatchPortal(now); return; }
            if (step == 0 && !refiner) FindTree();
            if (camp == 0) FindRefiner();
            Watch(now);
            if (refiner && sawIn && sawPounding && sawOut) { quitAt = now + WaitToQuit; return; }
            if (step == 4 && now - dryAt > WaitAfterDry) { Save("4-dry"); step = 5; }
            if (step == 5 && now - dryAt > WaitAfterDry + WaitAfterNext) { Save("5-next-tree"); quitAt = now + WaitToQuit; }
        }

        // The first building of the asked kind seen under full height, at half height and after it stands.
        void WatchRise(float now)
        {
            if (rising == null)
            {
                rising = FindRising();
                if (rising == null) return;
                WorldGame.LookAt = new Vector2(rising.position.x, rising.position.z);
                WorldGame.LookDistance = CameraDistance;
                return;
            }
            float high = rising.localScale.y;
            if (riseStep == 0 && high >= 0.5f && high < 1f) { Save("rise-half"); riseStep = 1; }
            else if (riseStep <= 1 && high >= 1f) { roseAt = now; riseStep = 2; }
            else if (riseStep == 2 && now - roseAt > WaitAfterRise) { Save("rise-done"); quitAt = now + WaitToQuit; }
        }

        Transform FindRising()
        {
            var sites = FeelHooks.Worksites;
            for (int i = 0; i < sites.Count; i++)
                if (sites[i].Kind == riseKind && sites[i].Rising) return FeelHooks.Building(sites[i].BuildingId);
            var lines = FeelHooks.Stores;
            for (int i = 0; i < lines.Count; i++)
            {
                if (lines[i].Kind != riseKind) continue;
                var building = FeelHooks.Building(lines[i].BuildingId);
                if (building != null && building.localScale.y < 1f) return building;
            }
            return null;
        }

        // The camera on the first portal, then a row of pictures timed from the first enemy in view.
        void WatchPortal(float now)
        {
            var gates = FeelHooks.Portals;
            if (gates.Count == 0) return;
            if (!lookingAtPortal)
            {
                lookingAtPortal = true;
                var look = gates[0].Centre + gates[0].Out * 2f;
                WorldGame.LookAt = new Vector2(look.x, look.z);
                WorldGame.LookDistance = CameraDistance;
                return;
            }
            if (enemies == null)
                foreach (var c in FindObjectsByType<CrowdRenderer>(FindObjectsSortMode.None)) if (!c.UseUnits) enemies = c;
            if (enemies == null) return;
            if (firstSeen < 0f) { if (enemies.Drawn > 0) firstSeen = now; return; }
            if (portalShots < PortalFrames.Length && now - firstSeen >= PortalFrames[portalShots])
            {
                Save("portal-" + PortalFrames[portalShots].ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "s");
                if (++portalShots == PortalFrames.Length) quitAt = now + WaitToQuit;
            }
        }

        // The first tower or storehouse of the asked kind, a picture each time what it shows changes.
        void WatchStore(float now)
        {
            var lines = FeelHooks.Stores;
            for (int i = 0; i < lines.Count; i++)
            {
                var line = lines[i];
                if (line.Kind != kind || (store != 0 && line.BuildingId != store)) continue;
                var building = FeelHooks.Building(line.BuildingId);
                if (building == null) continue;
                if (store == 0)
                {
                    store = line.BuildingId;
                    WorldGame.LookAt = new Vector2(building.position.x, building.position.z);
                    WorldGame.LookDistance = CameraDistance;
                }
                // A storehouse has no ammo of its own: it shows the pile's arrows (StoreLooks.PileShows); a tower shows its ammo.
                string shows = FeelKinds.Is(kind, "store", "crates") ? StoreLooks.PileShows() : "";
                foreach (var ammo in line.Ammo) shows += ammo.Item + StoreLooks.ArrowsShown(ammo.Shots, ammo.MaxShots);
                if (shows == storeShows) return;
                storeShows = shows;
                Save("store-" + (shows == "" ? "empty" : shows));
                if (++storeShots >= MostStoreShots) quitAt = now + WaitToQuit;
                return;
            }
        }

        // The first building of the asked kind that works no node: camera on it.
        void FindRefiner()
        {
            var sites = FeelHooks.Worksites;
            for (int i = 0; i < sites.Count; i++)
            {
                var s = sites[i];
                if (s.Kind != kind || FeelKinds.Has(s.Kind, "gather")) continue;
                var building = FeelHooks.Building(s.BuildingId);
                if (building == null) continue;
                refiner = true;
                camp = s.BuildingId;
                WorldGame.LookAt = new Vector2(building.position.x, building.position.z);
                WorldGame.LookDistance = CameraDistance;
                return;
            }
        }

        // The watched building's state: the pounding shot, and one picture per stall reason.
        void Watch(float now)
        {
            if (camp == 0) return;
            var sites = FeelHooks.Worksites;
            for (int i = 0; i < sites.Count; i++)
            {
                var s = sites[i];
                if (s.BuildingId != camp) continue;
                if (refiner && !sawPounding && s.Stall == "" && s.Progress > 0.3f) { sawPounding = true; Save("2-pounding"); }
                if (s.Stall != stall) { stall = s.Stall; stallSince = now; }
                if (stall != "" && now - stallSince > 1f && stallsSaved.Add(stall)) Save("stall-" + stall);
                return;
            }
        }

        // The first camp with a tree: camera on it, and the wind up shot when its first wood is nearly done.
        void FindTree()
        {
            var sites = FeelHooks.Worksites;
            for (int i = 0; i < sites.Count; i++)
            {
                var s = sites[i];
                if (s.Kind != kind || s.Node == 0) continue;
                var root = FeelHooks.Node(s.Node);
                if (root == null) continue;
                if (tree == 0)
                {
                    camp = s.BuildingId;
                    tree = s.Node;
                    // Looking across the line from the building to the tree, the worker in plain sight.
                    var building = FeelHooks.Building(camp);
                    if (building != null)
                    {
                        var line = building.position - root.position;
                        WorldGame.LookYaw = Mathf.Atan2(line.x, line.z) * Mathf.Rad2Deg + 90f;
                    }
                    WorldGame.LookAt = new Vector2(root.position.x, root.position.z);
                    WorldGame.LookDistance = CameraDistance;
                }
                if (s.BuildingId == camp && s.Progress > 0.8f && FeelHooks.NodeLeft(tree) >= 0.999f) { Save("1-wind-up"); step = 1; }
                return;
            }
        }
    }
}
