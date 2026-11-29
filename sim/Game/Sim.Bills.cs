#nullable enable
using System.Linq;
using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    // What a building costs and the order bills are paid in, for the build menu.
    public sealed partial class Sim
    {
        /// <summary>12 Nov (ui's ghost ring): a tower kind's reach now, its own range plus the ember tree's; 0 for an unknown kind or one that does not shoot.</summary>
        public float GhostRange(string kind)
        {
            int k = Content.Tables.FindBuilding(kind);
            return k < 0 || Content.Tables.Buildings[k].Role != BuildingRole.Tower ? 0 : Content.Tables.Buildings[k].Range + World.TowerRangeAdd;
        }

        /// <summary>12 Nov (ui's build bar): what a building kind costs now, whether the pile pays it and what it lacks. Null for an unknown kind.</summary>
        public BuildBill? Bill(string kind)
        {
            int k = Content.Tables.FindBuilding(kind);
            if (k < 0) return null;
            var cost = Content.Tables.Buildings[k].Cost;
            return new BuildBill { Short = World.MissingReason(cost), Pays = PaysFor(cost), Missing = World.MissingOf(cost) };
        }

        /// <summary>
        /// 12 Nov (ui's rows and stamps): for buildings placed one after another, which the pile still pays, in order: null where it pays, the
        /// short reason where it runs out (the later ones are judged on what is left). Only the pile: each spot is still for Check.
        /// </summary>
        public List<string> PaysInOrder(IReadOnlyList<string> kinds)
        {
            var owed = new int[Content.Tables.Items.Count];
            var answers = new List<string>();
            foreach (var kind in kinds)
            {
                int k = Content.Tables.FindBuilding(kind);
                answers.Add(k < 0 ? Reasons.UnknownKind : World.MissingReasonAfter(Content.Tables.Buildings[k].Cost, 1f, owed));
            }
            return answers;
        }

        /// <summary>The price itself, item name to count, whatever the pile holds and wherever the hero stands (15 Nov: a too_far answer still carries it).</summary>
        Dictionary<string, int> PriceOf(Cost c, float scale = 1f)
        {
            var d = new Dictionary<string, int>();
            for (int i = 0; i < c.Items.Length; i++)
            {
                int n = Cost.Charge(c.Counts[i], scale);
                if (n <= 0) continue;
                string name = Content.Tables.Items[c.Items[i]];
                d[name] = (d.TryGetValue(name, out int had) ? had : 0) + n;
            }
            return d;
        }

        /// <summary>What a cost takes from the pile now, item name to count: a raw line (wood, stone) split into the raw the pile has and the refined that stands in for the rest (11 Nov: one refined pays two raw).</summary>
        Dictionary<string, int> PaysFor(Cost c, float scale = 1f)
        {
            var d = new Dictionary<string, int>();
            void Add(int item, int n) { if (n <= 0) return; string name = Content.Tables.Items[item]; d[name] = (d.TryGetValue(name, out int had) ? had : 0) + n; }
            for (int i = 0; i < c.Items.Length; i++)
            {
                int item = c.Items[i], n = Cost.Charge(c.Counts[i], scale);
                int refined = World.RefinedOf(item), stand = refined >= 0 ? World.StandInFor(c, item, scale) : 0;
                if (stand > 0) { Add(item, Math.Min(n, World.PileOf(item))); Add(refined, stand); }
                else Add(item, n);
            }
            return d;
        }

        /// <summary>
        /// How many of this kind may stand now: its row's "maxPerMap" and, from rules 109, its "maxByLevel" at the fire's level (past the list's
        /// end its last), the smaller; -1 for no cap.
        /// </summary>
        internal int CapOf(int kind) => CapAt(kind, hearthfireLevel);

        /// <summary>The same at this fire level (the screens' "grow the fire for more" asks the next one).</summary>
        internal int CapAt(int kind, int level)
        {
            var k = Content.Tables.Buildings[kind];
            int cap = k.MaxPerMap > 0 ? k.MaxPerMap : -1;
            if (World.Rules >= World.RulesBuildCap && k.MaxByLevel is int[] byLevel && byLevel.Length > 0)
            {
                int atLevel = byLevel[Math.Min(Math.Max(1, level), byLevel.Length) - 1];
                cap = cap < 0 ? atLevel : Math.Min(cap, atLevel);
            }
            return cap;
        }

        /// <summary>Buildings of this kind on the map: standing, rising or a ruin.</summary>
        internal int CountOf(int kind)
        {
            int n = 0;
            var k = Content.Tables.Buildings[kind];
            for (int s = 0; s < World.Buildings.High; s++) if (World.Buildings.IsAlive(s) && World.Buildings.items[s].Kind == kind && CountsToCap(k, World.Rules >= World.RulesWorkedKind ? World.WorkedKind(World.Buildings.items[s]) : World.Buildings.items[s].NodeKind)) n++;   // rules 160: a gatherer beside its node works that node's kind
            return n;
        }

        /// <summary>
        /// 25 Nov, rules 121 (BRIEF-upgrades 1b, a stand in until the map limits the mines): a row's "maxByLevelOn" lists the node kinds whose
        /// buildings count toward its cap (the mine: stone only); one working another kind is neither counted nor refused.
        /// </summary>
        bool NodeCapped(BuildingKind k) => World.Rules >= World.RulesNodeCap && k.MaxByLevelOn != null;

        /// <summary>Whether a building of this kind working this node kind counts toward its kind's cap.</summary>
        bool CountsToCap(BuildingKind k, int nodeKind) => !NodeCapped(k) || Array.IndexOf(k.MaxByLevelOn!, nodeKind) >= 0;

        static int Rotation(int r) => ((r % 360) + 360) % 360 / 90 * 90;
    }
}
