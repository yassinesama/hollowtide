#nullable enable
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 23 Nov (shift-audit, the white ball drawn since 8 Nov: a row with "shootsOverWalls" and no "projectile" got a shot named in code, which the
    /// things check never saw): an enemy's own shot comes only from its row's "projectile"; shooting over walls names none.
    /// </summary>
    public class EnemyShotRowTests
    {
        [Fact]
        public void An_enemy_shot_is_the_rows_projectile_and_nothing_else()
        {
            var c = G.Content();
            var row = (JObject)c.Enemies["bone_archer"];
            var t = GameContent.Build(c).Tables;
            var k = t.Enemies[t.FindEnemy("bone_archer")];
            Assert.NotNull(k.Shot);
            Assert.Equal((string)row["projectile"]!, t.Projectiles[k.Shot!.Projectile]);
            row.Remove("projectile");
            var bare = GameContent.Build(c).Tables;
            Assert.Null(bare.Enemies[bare.FindEnemy("bone_archer")].Shot);   // "shootsOverWalls" alone names no shot
        }
    }
}
