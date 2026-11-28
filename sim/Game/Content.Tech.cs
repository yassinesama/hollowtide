using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    // Reads content/tech.json (the ember tree and its pace) and content/tutorial.json (the guided games).
    public sealed partial class GameContent
    {
        /// <summary>The ember tree, in file order, and the core level the first ember comes at (one per level from there).</summary>
        public readonly List<TechKind> Techs = new List<TechKind>();
        public int EmbersFromLevel = 2;
        /// <summary>18 Nov, the ember pace (tech.json): embers per base level from EmbersFromLevel, at each dawn after a night survived, for the first boss killed.</summary>
        [SaveAdded(15)] public int EmbersPerLevel = 1, EmbersPerNight, EmbersFirstBoss;
        /// <summary>tutorial.json, or null.</summary>
        public TutorialPlan Tutorial;
        /// <summary>12 Nov: the guided games in order (tutorial.json "games"); Tutorial is the first. Empty without tutorial.json.</summary>
        public List<TutorialPlan> Guided = new List<TutorialPlan>();
        /// <summary>The "start" game's number in Guided (0 when the file names none).</summary>
        public int GuidedStart;

        /// <summary>The guided games, the ember numbers and the technologies.</summary>
        static void ReadTech(ContentSet c, GameContent g)
        {
            if (c.Tutorial.Count > 0) { g.Guided = TutorialPlan.ReadAll(c.Tutorial); g.GuidedStart = TutorialPlan.Resolve(c.Tutorial, -1, null); g.Tutorial = g.Guided[g.GuidedStart]; }
            g.EmbersFromLevel = J.I(c.Tech, "embersFromLevel", 2);
            g.EmbersPerLevel = J.I(c.Tech, "embersPerLevel", 1);
            g.EmbersPerNight = J.I(c.Tech, "embersPerNight", 0);
            g.EmbersFirstBoss = J.I(c.Tech, "embersFirstBoss", 0);
            if (c.Tech["techs"] is JArray techs)
                foreach (JObject tr in techs)
                {
                    var tk = new TechKind { Id = J.S(tr, "id"), Column = J.S(tr, "column"), Tier = J.I(tr, "tier", 1), Name = J.S(tr, "name"), Line = J.S(tr, "line"), Icon = J.S(tr, "icon"), Effect = J.S(tr, "effect"), Amount = J.F(tr, "amount", 0),
                        Branch = J.S(tr, "branch"), RequiresSideOf = J.S(tr, "requiresSideOf"), Fork = J.S(tr, "fork"), Side = J.S(tr, "side"), Family = J.S(tr, "family"), Material = J.S(tr, "material"), Cost = J.I(tr, "cost", 1),
                        Requires = tr["requires"] is JArray rq ? rq.ToObject<string[]>() : null };
                    if (tk.Id == null) throw new ContentException("tech.json: a technology with no id");
                    if (System.Array.IndexOf(TechEffects.All, tk.Effect) < 0) throw new ContentException($"tech.json {tk.Id}: unknown effect {tk.Effect} ({string.Join(", ", TechEffects.All)})");
                    g.Techs.Add(tk);
                }
        }
    }
}
