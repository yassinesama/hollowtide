using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Hollowtide.Bridge;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.View;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.View
{
    // 13 Nov, the film: a game recorded as what the screen reads (RenderSnapshot), played back with no simulation. The fill never changes the
    // game; every frame read back is the frame written; games recorded on several threads at once give the same bytes as one after the other.
    public class FilmTests
    {
        readonly ITestOutputHelper output;
        public FilmTests(ITestOutputHelper output) { this.output = output; }

        static Hollowtide.Game.Sim Game(ulong seed, out MapData map, out Dictionary<string, string> files)
        {
            string mapFile = Path.Combine(Fixtures.ContentDir, "maps", "valley.json");
            map = MapData.FromFile(mapFile);
            files = new Dictionary<string, string>();
            foreach (var f in Directory.GetFiles(Fixtures.ContentDir, "*.json")) files[Path.GetFileName(f)] = File.ReadAllText(f);
            files["maps/valley.json"] = File.ReadAllText(mapFile);
            return Hollowtide.Game.Sim.Create(map, ContentSet.FromDirectory(Fixtures.ContentDir), seed, TestGame.Options(so => so.CrowdSpacingScale = 1f));
        }

        /// <summary>Plays the newcomer bot for this many ticks, filming every second tick when a path is given; returns the final hash and the images written.</summary>
        static (ulong hash, Dictionary<int, byte[]> images) Play(ulong seed, int ticks, string film)
        {
            var sim = Game(seed, out var map, out var files);
            var bot = new Bot(sim, personality: Personality.Named("newcomer"), jitterSeed: seed);
            var images = new Dictionary<int, byte[]>();
            FilmWriter writer = null; SnapshotFiller filler = null; RenderSnapshot snap = null;
            if (film != null)
            {
                snap = new RenderSnapshot(Caps.FromLimits(files, false));
                filler = new SnapshotFiller(sim);
                var view = new MapView();
                MapFill.Fill(view, sim, map, files["maps/valley.json"]);
                writer = new FilmWriter(film, "{}", files.Select(kv => (kv.Key, kv.Value)), view);
            }
            for (int t = 0; t < ticks; t++)
            {
                bot.Step();
                var ev = sim.Tick();
                if (writer == null) continue;
                writer.Events(ev);
                if (sim.TickCount % 2 == 0) { filler.Fill(snap); writer.Frame(sim.TickCount, snap); images[sim.TickCount] = FilmImage.Bytes(snap); }
            }
            writer?.Dispose();
            return (sim.Hash(), images);
        }

        static string Temp(string name) => Path.Combine(Path.GetTempPath(), "hollowtide-film-" + name + "-" + System.Guid.NewGuid().ToString("N") + ".film");

        [Fact]
        public void Filming_a_game_never_changes_it()
        {
            string path = Temp("same");
            try
            {
                var plain = Play(4, 20 * 260, null);
                var filmed = Play(4, 20 * 260, path);                                             // day 1 and night 1
                output.WriteLine($"hash {plain.hash:x16} plain, {filmed.hash:x16} filmed; film {new FileInfo(path).Length / 1024} KB for {filmed.images.Count} frames");
                Assert.Equal(plain.hash, filmed.hash);
            }
            finally { File.Delete(path); }
        }

        [OffFact]
        public void Every_frame_read_back_is_the_frame_written_and_a_jump_back_lands_the_same()
        {
            string path = Temp("frames");
            try
            {
                var (_, images) = Play(5, 20 * 230, path);                                        // into the first night
                using var reader = new FilmReader(path);
                var snap = new RenderSnapshot(Caps.Default(false));
                var view = new MapView();
                reader.Map(view);
                Assert.True(view.GridWidth > 0);
                var ticks = images.Keys.OrderBy(t => t).ToList();
                foreach (int t in ticks.Where((t, i) => i % 97 == 0).Concat(new[] { ticks[ticks.Count - 1], ticks[3], ticks[ticks.Count / 2] }))   // forward, then jumps back
                {
                    int got = reader.Frame(t, snap, out _);
                    Assert.Equal(t, got);
                    Assert.Equal(images[t], FilmImage.Bytes(snap));
                }
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void Two_games_filmed_at_once_give_the_same_bytes_as_one_after_the_other()
        {
            string a1 = Temp("a1"), b1 = Temp("b1"), a2 = Temp("a2"), b2 = Temp("b2");
            try
            {
                Play(6, 20 * 120, a1); Play(7, 20 * 120, b1);
                Parallel.Invoke(() => Play(6, 20 * 120, a2), () => Play(7, 20 * 120, b2));
                Assert.Equal(File.ReadAllBytes(a1), File.ReadAllBytes(a2));
                Assert.Equal(File.ReadAllBytes(b1), File.ReadAllBytes(b2));
            }
            finally { foreach (var p in new[] { a1, b1, a2, b2 }) if (File.Exists(p)) File.Delete(p); }
        }
    }
}
