#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Headless
{
    /// <summary>
    /// The bot tests of need:upgrade: a step up for what stands.
    /// </summary>
    public static partial class BotTests
    {
        static readonly (string Name, Func<ContentSet, string?> Run)[] NeedUpgradeTests =
        {
            // Design, 24 Nov (upgrades are the brain's, through need:upgrade): paid only from what tonight's towers and the fire's next level leave, the
            // step with the most damage an item first, and the fact says what it adds. The fire at its top level, so only the towers claim.
            ("need:upgrade only-from-what-is-left", set =>
            {
                (int spots, float adds, int steps, string log) Of(int planks)
                {
                    var scene = FullLine(600); scene.Pile["plank"] = planks; scene.Night1.Add(("runner", 60));   // 600: the towers' wood doubled (FTT-185), was 300
                    var sim = scene.Make(set); PlanBot? bot = null;
                    bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Allow = new HashSet<string> { "arrow_tower", "volley_tower" }, Scorer = (b, c) => c == "need:upgrade" && Acts(bot!, "upgrade") < 1 ? 1 : 0 });
                    for (int t = 0; t < 20 * 20; t++) sim.Tick();
                    var f = bot.Facts().ToDictionary(x => x.Name, x => x.Value);
                    for (int t = 0; t < 30 * 20; t++) { bot.Step(); sim.Tick(); }
                    return ((int)f["spots:upgrade"], f["upgrade:adds"], bot.Log.Count(l => l.Contains("up a step")), string.Join(" | ", bot.Skipped.Where(l => l.Contains("need:upgrade")).TakeLast(1)));
                }
                var few = Of(24); var many = Of(400);
                string got = $"24 planks: spots {few.spots} adds {few.adds:0.0} steps {few.steps} ({few.log}); 400 planks: spots {many.spots} adds {many.adds:0.0} steps {many.steps} ({many.log})"; Console.WriteLine("     " + got);
                return few.spots == 0 && few.steps == 0 && few.adds == 0 && many.spots > 0 && many.adds > 0 && many.steps == 1 ? null : got;
            }),
            // Design, 24 Nov (seed 9 of night 9: 8 to 19 stone steps payable at every look and none taken): a volley tower with no plank step left, blocks and planks
            // above what the night's towers and the fire ask, no fire monsters coming: before, upgrade reads 0 spots and nothing is spent; now it takes the stone
            // step, the damage it adds in the log, and with no blocks it says why. A stage with no stone walls takes none.
            ("need:upgrade stone-step-that-adds-damage", set =>
            {
                (int spots, int acts, string said, int tier, byte material) Play(int block, string[]? allow)
                {
                    var scene = FullLine(300); scene.Pile["plank"] = 400; scene.Pile["block"] = block; scene.Night1.Add(("runner", 60));
                    scene.Buildings.RemoveAll(b => b.kind == "arrow_tower"); scene.Buildings.Add(("volley_tower", new Vec2(-3, -13), 0)); scene.Buildings.Add(("arrow_tower", new Vec2(-4, -17), 0));
                    var sim = scene.Make(set); PlanBot? bot = null;
                    bot = new PlanBot(sim, new PlanBot.Plan { Name = "test", Hero = "extra", Allow = allow == null ? null : new HashSet<string>(allow), Scorer = (b, c) => c == "need:upgrade" ? 1 : 0 });
                    int volley = -1; for (int t = 0; t < 400; t++) { bot.Step(); sim.Tick(); }
                    for (int b = 0; b < sim.State.Buildings.High; b++) if (sim.State.Buildings.IsAlive(b) && sim.Content.Tables.Buildings[sim.State.Buildings.Items[b].Kind].Name == "volley_tower") volley = b;
                    int spots = bot.SpotsLeft("need:upgrade");
                    for (int t = 0; t < 40 * 20; t++) { bot.Step(); sim.Tick(); }
                    var v = sim.State.Buildings.Items[volley];
                    return (spots, bot.Log.Count(l => l.StartsWith("[upgrade]")), string.Join(" | ", bot.Log.Where(l => l.StartsWith("[upgrade]")).Take(2)) + " / " + string.Join(" | ", bot.Skipped.Where(l => l.Contains("need:upgrade")).TakeLast(1)), sim.World.TierCount(v.Id), v.Material);
                }
                var rich = Play(400, null); var poor = Play(0, null); var barred = Play(400, new[] { "lumber_camp", "arrow_tower", "volley_tower" });
                string got = $"400 blocks: spots {rich.spots}, {rich.acts} acts, volley at step {rich.tier}; {rich.said}; no blocks: spots {poor.spots}, step {poor.tier}, {poor.said}; no stone in the stage: step {barred.tier}"; Console.WriteLine("     upgrade: " + got);
                // 26 Nov (FTT-168): since the upgrade ladders a tower's first step is plank (planks only), so with no blocks or no stone in the stage the
                // volley may take it; what must not happen is a stone step. Rich: a stone step reached; poor and barred: still wood.
                return rich.spots > 0 && rich.acts > 0 && rich.material != Materials.Wood && poor.material == Materials.Wood && barred.material == Materials.Wood ? null : got + $"; materials {rich.material} {poor.material} {barred.material}";
            }),
            // Concept learner, round 40: need:upgrade was the top need on 27 of 39 ticks with spots 6 to 8, nothing upgraded, nothing said.
            ("need:upgrade unpayable-says-why", set =>
            {
                var (sim, bot) = PlayNeeds(set, Scene.Start(0), (b, c) => c == "need:upgrade" ? 1 : 0, 40);
                int n = bot.SpotsLeft("need:upgrade");
                if (n != 0) return $"spots {n} with an empty pile";
                return bot.Skipped.Any(l => l.Contains("need:upgrade: not_enough")) ? null : "nothing said: " + string.Join("; ", bot.Skipped);
            }),
            ("need:upgrade payable-acts", set =>
            {
                var scene = Scene.Start(400); foreach (var i in new[] { "plank", "block", "stone" }) scene.Pile[i] = 200;
                var (sim, bot) = PlayNeeds(set, scene, (b, c) => c == "need:upgrade" ? 1 : 0, 40);
                return bot.Log.Any(l => l.StartsWith("[upgrade]")) ? null : "nothing upgraded: " + string.Join("; ", bot.Skipped);
            }),
        };
    }
}
