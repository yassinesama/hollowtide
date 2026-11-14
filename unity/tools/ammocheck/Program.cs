// Ammo line check (13 Nov, Yassine's shot: the crystal kiln's card said "nothing to fire"). The card shows an ammo line when the
// bridge says showsAmmo, and the bridge now asks AmmoRule (towers only, by role). For every building kind of the game, at every
// ring from 0 to 3 on mountain-hold: a kind shows ammo exactly when it is a tower; no building that is not a tower has anything in
// its feed table; every tower has at least one item it fires. It also names the kinds the old rule (a feed table exists) got
// wrong, so the reason for the fix stays visible. Prints ok or FAIL per check.
// Usage: dotnet run --project unity/tools/ammocheck
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.Core;
using Hollowtide.Game;

static class Program
{
    static int bad;
    static void Check(bool ok, string what) { if (!ok) bad++; Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {what}"); }

    static int Main()
    {
        string repo = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../"));
        if (!Directory.Exists(Path.Combine(repo, "content"))) repo = Directory.GetCurrentDirectory();
        string content = Path.Combine(repo, "content"), mapKey = "maps/mountain-hold";
        var files = new Dictionary<string, string>();
        foreach (var name in ContentSet.FileNames)
        {
            var f = Path.Combine(content, name + ".json");
            if (File.Exists(f)) files[name] = File.ReadAllText(f);
        }
        string mapText = File.ReadAllText(Path.Combine(content, mapKey + ".json"));
        bool sawKiln = false;
        for (int ring = 0; ring <= 3; ring++)
        {
            var sim = Sim.Create(MapData.FromJson(mapText, mapKey), ContentSet.FromJson(files), 1, new SimOptions { MaxRing = ring, Profile = "desktop", Tutorial = false, GuidedId = null, CrowdSpacingScale = 1f });
            var t = sim.Content.Tables;
            var wrongShows = new List<string>(); var feedsNotTower = new List<string>(); var towersNoFeed = new List<string>(); var oldWrong = new List<string>();
            int towers = 0;
            foreach (var b in t.Buildings)
            {
                bool tower = b.Role == BuildingRole.Tower, shows = AmmoRule.ShowsAmmo(b);
                bool anyFeed = b.FeedByItem != null && b.FeedByItem.Any(x => x != null);
                if (tower) towers++;
                if (shows != tower) wrongShows.Add(b.Name);
                if (!tower && anyFeed) feedsNotTower.Add(b.Name);
                if (tower && !anyFeed) towersNoFeed.Add(b.Name);
                if ((b.FeedByItem != null) != tower) oldWrong.Add(b.Name);
                if (b.Name == "kiln") { sawKiln = true; Check(!shows, $"ring {ring}: the kiln (crystal kiln) shows no ammo (role {b.Role})"); }
            }
            Check(wrongShows.Count == 0, $"ring {ring}: {t.Buildings.Count} kinds, {towers} towers; ammo shown on towers only{(wrongShows.Count > 0 ? ": wrong on " + string.Join(", ", wrongShows) : "")}");
            Check(feedsNotTower.Count == 0, $"ring {ring}: nothing that is not a tower has a feed{(feedsNotTower.Count > 0 ? ": " + string.Join(", ", feedsNotTower) : "")}");
            Check(towersNoFeed.Count == 0, $"ring {ring}: every tower fires something{(towersNoFeed.Count > 0 ? ": none for " + string.Join(", ", towersNoFeed) : "")}");
            Console.WriteLine($"     the old rule (a feed table exists) was wrong on {oldWrong.Count} kinds: {string.Join(", ", oldWrong.Take(12))}{(oldWrong.Count > 12 ? ", ..." : "")}");
        }
        Check(sawKiln, "the kiln is among the kinds checked");
        Console.WriteLine($"ammocheck: {(bad == 0 ? "all ok" : bad + " failed")}");
        return bad == 0 ? 0 : 1;
    }
}
