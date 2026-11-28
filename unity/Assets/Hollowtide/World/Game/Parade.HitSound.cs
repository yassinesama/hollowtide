using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "hitsound" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_hitsound = Scene("hitsound", "maps/test-flat-arena", "-", "-", "-", p => p.HitSoundScene());

        // Hit sounds by target (13 Nov, sound for his hit sounds): an arrow (pierce) on an enemy plays EnemyHit.pierce, a blade
        // (physical) on an enemy EnemyHit.physical, and the same blows on a wall or a building keep Hit.<kind>, never EnemyHit.
        // The keys come from SoundPlayer's own routing (HitKey); a row sound has not delivered yet is stood in (TestRow), said in the line.
        IEnumerator HitSoundScene()
        {
            var sounds = WorldGame.Sounds;
            var sim = runner.Sim;
            if (sounds == null || sim == null) { Check("hit sounds", false, "no sound player or sim"); yield break; }
            bool stoodIn = sounds.TestRow("EnemyHit.pierce") | sounds.TestRow("EnemyHit.physical");
            string note = stoodIn ? " (EnemyHit rows stood in: sound's rows not in the table yet)" : "";
            int enemy = Hollowtide.Core.Ids.Make(1, Hollowtide.Core.Ids.KindEnemy, 5);
            int wall = Hollowtide.Core.Ids.Make(1, Hollowtide.Core.Ids.KindWall, 5);
            int building = Hollowtide.Core.Ids.Make(1, Hollowtide.Core.Ids.KindBuilding, 5);
            string arrowOnEnemy = sounds.HitKey(sim, enemy, "pierce"), bladeOnEnemy = sounds.HitKey(sim, enemy, "physical");
            string bladeOnWall = sounds.HitKey(sim, wall, "physical"), arrowOnBuilding = sounds.HitKey(sim, building, "pierce");
            Check("arrow on an enemy", arrowOnEnemy == "EnemyHit.pierce", $"plays {arrowOnEnemy ?? "nothing"}{note}");
            Check("blade on an enemy", bladeOnEnemy == "EnemyHit.physical", $"plays {bladeOnEnemy ?? "nothing"}{note}");
            Check("blow on a wall", bladeOnWall != null && !bladeOnWall.StartsWith("EnemyHit"), $"plays {bladeOnWall ?? "nothing"}");
            Check("arrow on a building", arrowOnBuilding != null && !arrowOnBuilding.StartsWith("EnemyHit"), $"plays {arrowOnBuilding ?? "nothing"}");
            yield break;
        }
    }
}
