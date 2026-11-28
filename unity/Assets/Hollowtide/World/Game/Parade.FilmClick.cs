using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "filmclick" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_filmclick = Scene("filmclick", "maps/test-flat-arena", "-", "-", "-", p => p.FilmClickScene());

        // ---------- clicks in a film (23 Nov, card replay-click; screens 4868b4c7) ----------
        // A film read like the game: a click on a tower and on a lumber camp opens each one's card, a box dragged over a few
        // buildings opens the group panel with no action buttons (nobody gives orders in a film). Then a shield giant found by
        // jumping through the film (so its DomeUp was never seen) stands under its dome (him: "In the replay I can't see the shield
        // from the giant"). Pictures in Logs/filmclick.
        IEnumerator FilmClickScene()
        {
            // parade limit: 240
            var hud = Object.FindFirstObjectByType<HollowtideUI>();
            var films = ReplayStore.Films();
            // 23 Nov (f179fa3f changed the film's shape; round 60 is refused now): round 72's full game first.
            var pick = films.Find(f => System.IO.Path.GetFileName(f.path) == "brain-round-72-full-game-all-nights-normal-waves-abbey-1.film" && ReplayStore.FilmNotPlayable(f) == null) ?? films.Find(f => ReplayStore.FilmNotPlayable(f) == null);
            Check("film found", pick != null && hud != null, $"{films.Count} films, {(pick != null ? "playing " + pick.id : "none playable")}");
            if (pick == null || hud == null) yield break;
            bool started = false;
            ui.StartReplay("film:" + pick.id, () => started = true);
            yield return WaitFor(() => started && ui.ReplayOn && Cur != null, 20f);
            if (!(runner.Sim is FilmSource fs)) { Check("film start", false, "source " + runner.Sim?.GetType().Name); yield break; }
            var rp = ui.Replay;
            string dir = ShotDir("filmclick");
            var rig = WorldGame.Current.Rig; var cam = Camera.main;
            IEnumerator Seek(int t)
            {
                ui.ReplayControl(new UiReplayCommand { play = false, seekTick = t });
                yield return null;
                yield return WaitFor(() => !ui.Replay.seeking, 10f);
                yield return WaitFor(() => !UiGameBridge.WorldLoading, 30f);
                for (int f = 0; f < 10; f++) yield return null;
            }
            Vector2 Scr(float x, float y) { var sp = cam.WorldToScreenPoint(WorldKit.ToWorld(x, y, 0.5f)); return new Vector2(sp.x, sp.y); }
            IEnumerator Click(Vector2 at)
            {
                hud.ScriptedInput = new UiInput { mouse = at }; yield return null;
                hud.ScriptedInput = new UiInput { mouse = at, leftDown = true, leftHeld = true }; yield return null;
                hud.ScriptedInput = new UiInput { mouse = at, leftUp = true }; yield return null;
                hud.ScriptedInput = new UiInput { mouse = at }; 
                for (int f = 0; f < 10; f++) yield return null;
            }
            IEnumerator Escape() { hud.ScriptedInput = new UiInput { cancel = true }; yield return null; hud.ScriptedInput = null; for (int f = 0; f < 5; f++) yield return null; }
            var names = fs.BuildingNames;
            string KindOf(int i) { int k = Cur.BuildingKind[i]; return k >= 0 && k < names.Count ? names[k] : "?"; }
            int Find(System.Func<string, bool> want) { for (int i = 0; i < Cur.BuildingCount; i++) if (!Cur.BuildingWrecked[i] && want(KindOf(i))) return i; return -1; }

            // The words on the open card (test only: ui's own card read through its fields, never written), "label: value" per line.
            string CardWords()
            {
                var f = typeof(HollowtideUI).GetField("statsCard", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var sc = f?.GetValue(hud); var card = sc?.GetType().GetProperty("Card")?.GetValue(sc); var root = card?.GetType().GetProperty("Root")?.GetValue(card) as Transform;
                if (root == null) return "";
                var sb = new System.Text.StringBuilder();
                foreach (var t in root.GetComponentsInChildren<UnityEngine.UI.Text>(false)) if (!string.IsNullOrEmpty(t.text)) sb.Append(t.gameObject.name).Append(": ").Append(t.text.Replace("\n", " ")).Append(" | ");
                return sb.ToString();
            }
            string ValueOf(string words, string name) { int a = words.IndexOf(name + " value: "); if (a < 0) return null; a += name.Length + 8; int b = words.IndexOf(" | ", a); return b < 0 ? words.Substring(a) : words.Substring(a, b - a); }
            bool HasNumber(string w) => w != null && System.Text.RegularExpressions.Regex.IsMatch(w, "[0-9]");

            // Late in the game, when the base is built; a tower that is firing (its card then shows its shots a minute, not why it
            // holds fire), found by jumps when none fires at the first one.
            int firing = -1;
            for (int step = 0; step < 12 && firing < 0; step++)
            {
                yield return Seek(rp.ticks * (85 - step * 6) / 100);
                firing = -1; for (int i = 0; i < Cur.BuildingCount; i++) if (!Cur.BuildingWrecked[i] && KindOf(i).EndsWith("_tower") && Cur.BuildingIdle[i] == 0) { firing = i; break; }
            }
            foreach (var (label, want) in new (string, System.Func<string, bool>)[] { ("tower", k => k.EndsWith("_tower")), ("lumber camp", k => k == "lumber_camp") })
            {
                int i = label == "tower" && firing >= 0 ? firing : Find(want);
                if (i < 0) { Check($"a {label} in the film", false, $"none at tick {Cur.Tick}"); continue; }
                int id = Cur.BuildingId[i]; float x = Cur.BuildingX[i], y = Cur.BuildingY[i]; string kind = KindOf(i);
                rig.Locked = false; rig.Jump(WorldKit.ToWorld(x, y), 16f);
                for (int f = 0; f < 20; f++) yield return null;
                yield return Click(Scr(x, y));
                Check($"a click on a {label} opens its card in a film", hud.CardOpen && hud.CardShownId == id, $"{kind} {id} at ({x:0}, {y:0}): card {(hud.CardOpen ? "open" : "shut")} on {hud.CardShownId}");
                for (int f = 0; f < 10; f++) yield return null;
                string words = CardWords();
                Debug.Log($"parade {scene}: {kind} card at tick {Cur.Tick}: {words}");
                if (label == "tower")
                {
                    string rate = ValueOf(words, "Shots a minute"), range = ValueOf(words, "Range");
                    Check("a film's tower card shows its shots a minute and range", HasNumber(rate) && HasNumber(range), $"{kind} idle {Cur.BuildingIdle[i]}: shots a minute \"{rate ?? "none"}\", range \"{range ?? "none"}\"");
                }
                else
                {
                    bool made = false; foreach (var part in words.Split('|')) if ((part.Contains("minute") || part.Contains("/min")) && HasNumber(part)) made = true;   // the card writes "46/min"
                    Check("a film's lumber camp card shows what it makes a minute", made, $"{kind}: {words}");
                }
                Photo(System.IO.Path.Combine(dir, $"{(label == "tower" ? "1" : "2")}-card-{kind}.png"));
                yield return new WaitForEndOfFrame();
                hud.ScriptedInput = null;
                yield return Escape();
            }

            // A box over a few buildings: the densest spot of buildings, a box round those within 7 m of it on screen.
            int best = -1, most = 0;
            for (int i = 0; i < Cur.BuildingCount; i++)
            {
                if (Cur.BuildingWrecked[i]) continue;
                int near = 0;
                for (int j = 0; j < Cur.BuildingCount; j++) if (!Cur.BuildingWrecked[j] && new Vector2(Cur.BuildingX[j] - Cur.BuildingX[i], Cur.BuildingY[j] - Cur.BuildingY[i]).sqrMagnitude < 49f) near++;
                if (near > most) { most = near; best = i; }
            }
            if (best >= 0)
            {
                float cx = Cur.BuildingX[best], cy = Cur.BuildingY[best];
                rig.Locked = false; rig.Jump(WorldKit.ToWorld(cx, cy), 24f);
                for (int f = 0; f < 20; f++) yield return null;
                var min = new Vector2(float.MaxValue, float.MaxValue); var max = new Vector2(float.MinValue, float.MinValue); int inBox = 0;
                for (int j = 0; j < Cur.BuildingCount; j++)
                {
                    if (Cur.BuildingWrecked[j] || new Vector2(Cur.BuildingX[j] - cx, Cur.BuildingY[j] - cy).sqrMagnitude >= 49f) continue;
                    var sp = Scr(Cur.BuildingX[j], Cur.BuildingY[j]); min = Vector2.Min(min, sp); max = Vector2.Max(max, sp); inBox++;
                }
                min -= new Vector2(30f, 30f); max += new Vector2(30f, 30f);
                hud.ScriptedInput = new UiInput { mouse = min }; yield return null;
                hud.ScriptedInput = new UiInput { mouse = min, leftDown = true, leftHeld = true }; yield return null;
                for (int k = 1; k <= 8; k++) { hud.ScriptedInput = new UiInput { mouse = Vector2.Lerp(min, max, k / 8f), leftHeld = true }; yield return null; }
                hud.ScriptedInput = new UiInput { mouse = max, leftUp = true }; yield return null;
                hud.ScriptedInput = new UiInput { mouse = max };
                for (int f = 0; f < 10; f++) yield return null;
                Check("a box in a film opens the group panel", hud.GroupCount >= 2, $"{inBox} buildings within 7 m of ({cx:0}, {cy:0}), group of {hud.GroupCount}");
                Check("the group panel has no actions in a film", hud.Group.ActionsShown == 0, $"{hud.Group.ActionsShown} action buttons shown");
                Photo(System.IO.Path.Combine(dir, "3-group-box.png"));
                yield return new WaitForEndOfFrame();
                hud.ScriptedInput = null;
                yield return Escape();
            }
            else Check("buildings to box", false, "none standing");

            // A shield giant: jump through the film until one stands alive with its shield, then look at it.
            var kinds = fs.ContentSim.Content.Tables.Enemies;
            int Holder() { var en = Cur.Enemies; for (int s = 0; s < en.High; s++) if (en.Alive[s] && !en.ShieldGone[s] && en.Kind[s] < kinds.Count && kinds[en.Kind[s]] is Hollowtide.Game.GameEnemyKind g && g.DomeRadius > 0f) return s; return -1; }
            int slot = -1;
            for (int step = 1; step < 60 && slot < 0; step++)
            {
                yield return Seek(rp.ticks * step / 60);
                slot = Holder();
            }
            if (slot < 0) Check("a shield giant in the film", false, $"none found in 60 jumps through {rp.ticks} ticks of {pick.id}");
            else
            {
                int raisedBefore = WorldGame.DomesFromPictureRaised;
                float hx = Cur.Enemies.X[slot], hy = Cur.Enemies.Y[slot];
                yield return new WaitForSecondsRealtime(0.8f);   // the dome rises in 0.45 s
                slot = Holder() >= 0 ? Holder() : slot;
                Check("a shield giant reached by a jump stands under its dome", WorldGame.Current.DomesShown > 0, $"{fs.EnemyNames[Cur.Enemies.Kind[slot]]} at ({hx:0}, {hy:0}) tick {Cur.Tick}: {WorldGame.Current.DomesShown} domes shown, {WorldGame.DomesFromPictureRaised} raised from the picture (no DomeUp seen)");
                yield return PhotoAround(dir, "4-shield-giant-dome", WorldKit.ToWorld(Cur.Enemies.X[slot], Cur.Enemies.Y[slot]), 12f);
            }
            bool left = false; ui.LeaveReplay(() => left = true); yield return WaitFor(() => left, 5f);
        }
    }
}
