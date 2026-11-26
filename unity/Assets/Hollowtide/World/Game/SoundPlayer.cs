using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // Plays the world's sounds from shift-content's table, content/sounds.json; no clip name is
    // written here. One shots: a pool of 16 sources, a few percent of pitch jitter, quieter the
    // farther from the middle of the screen, a cap per sound ("maxAtOnce") so a crowd dying is not a
    // wall of noise, and nothing for what happens in the fog. Loops: day music in the day only, the
    // crickets at dusk and night, wind in winter, the fire and the belts louder when the camera is near.
    // A distant howl now and then at night. The UI plays its own clicks.
    public sealed class SoundPlayer : MonoBehaviour
    {
        sealed class Shot { public AudioClip[] Clips; public float Volume, Jitter, Pitch = 1f, Delay, VolumeJitter, Cooldown, LastAt = -999f, Duck = 1f; public int Max; }   // Cooldown: at most once every that many seconds (row "cooldownSeconds", 14 Nov)   // VolumeJitter: each play quieter by up to this share (row "volumeJitter", 13 Nov)
        // Sounds waiting for their "delay" (the hound's landing, its air time after the leap).
        readonly List<(float at, string key, float volume, Vector2? where)> later = new List<(float, string, float, Vector2?)>();
        sealed class Loop { public string Name; public AudioSource Src; public float Volume, Fade, FadeOut; public HashSet<string> In = new HashSet<string>(); public string Season, Near; public AudioClip[] Clips; public List<int> Bag = new List<int>(); public int Last = -1, Played; }
        // Music rows with several clips (13 Nov, Yassine: more day music of the same kind) play them one after another: the next
        // track when one ends and each time the row starts again (a new day), never the same track twice running. The order is a
        // shuffle from the clock, not the sim's seed, so a replay or a seed never fixes the playlist.
        static readonly System.Random Shuffle = new System.Random(System.Environment.TickCount);
        AudioClip NextTrack(Loop l)
        {
            if (l.Bag.Count == 0)
            {
                for (int i = 0; i < l.Clips.Length; i++) l.Bag.Add(i);
                for (int i = l.Bag.Count - 1; i > 0; i--) { int j = Shuffle.Next(i + 1); (l.Bag[i], l.Bag[j]) = (l.Bag[j], l.Bag[i]); }
                // A new round never starts with the track that ended the last one.
                if (l.Bag.Count > 1 && l.Bag[0] == l.Last) { int j = 1 + Shuffle.Next(l.Bag.Count - 1); (l.Bag[0], l.Bag[j]) = (l.Bag[j], l.Bag[0]); }
            }
            l.Last = l.Bag[0]; l.Bag.RemoveAt(0); l.Played++;
            return l.Clips[l.Last];
        }
        // For the parade's music scene: the day music now, its clip, how many tracks it has played and how many it has.
        public string MusicNow(out string clip, out int played, out int tracks)
        {
            clip = null; played = 0; tracks = 0;
            foreach (var l in loops)
                if (l.Name.StartsWith("music.") && l.Src.isPlaying) { clip = l.Src.clip != null ? l.Src.clip.name : null; played = l.Played; tracks = l.Clips.Length; return l.Name; }
            return null;
        }
        // For the parade's music scene: ends the track playing now, as if it had run out.
        public void EndTrack() { foreach (var l in loops) if (l.Name.StartsWith("music.") && l.Src.isPlaying) l.Src.Stop(); }
        // A random sound: one of its clips per play, never the same twice running; only in its phases and, when it
        // names one, its season.
        sealed class RandomSound { public AudioClip[] Clips; public int Last = -1; public float Volume, Pitch, Min, Max, Next; public string Season, Near; public HashSet<string> In = new HashSet<string>(); }

        const int Voices = 16;
        const float Hearing = 70f;   // metres from the camera's focus where a sound fades to nothing
        readonly Dictionary<string, Shot> shots = new Dictionary<string, Shot>();
        readonly Dictionary<string, int> playingPerKey = new Dictionary<string, int>();
        readonly List<Loop> loops = new List<Loop>();
        public static readonly List<string> Audible = new List<string>();   // checks: the loops heard now (playing, above 5% volume)
        readonly List<RandomSound> randoms = new List<RandomSound>();
        readonly AudioSource[] voices = new AudioSource[Voices];
        readonly string[] voiceKey = new string[Voices];
        readonly float[] voiceEnds = new float[Voices];
        float defaultVolume = 0.8f, defaultJitter = 0.08f;
        int defaultMax = 4;
        // World units walked per step: sounds.json defaults.stepEveryTiles, 1.05 tiles when it is not
        // there. The tiles here are the old 2 m ones (StepTile), so halving the grid does not double the steps.
        const float StepTile = 2f;
        float stepEvery = 1.05f * StepTile;
        float stepLeft;
        Vector2 stepFrom;
        AudioClip lastStep;
        // Set by the world: what the ground is at a map point, "grass", "road" or "earth".
        public System.Func<Vector2, string> GroundAt;
        SimRunner runner;
        CameraRig rig;

        // Alerts (Yassine, 10 Nov), heard everywhere: rows Alert.EnemySpotted and Alert.UnderAttack. The bridge decides
        // when (UiGameBridge.FillAlerts: once per group, cooldowns per area) and gives the screen its pings.
        void Alert(string what) { if (this == null) return; string key = what == "spotted" ? "Alert.EnemySpotted" : what == "air" ? (shots.ContainsKey("Alert.AirSpotted") ? "Alert.AirSpotted" : "Alert.EnemySpotted") : what == "attack" ? "Alert.UnderAttack" : null; if (key != null) Play(key, 1f, null); }   // the boss alerts sound from sim's BossComing event, not here   // air: "Aerial attack spotted" (19 Nov), the spotted call until sound adds its row
        // 24 Nov (filmvideo, night 7): the static dome event kept the player of a world left behind, whose voices were gone, and threw
        // on the next pierced dome; every hook on a static event is taken off here with its owner.
        void OnDestroy() { UiGameBridge.Alerted -= Alert; WorldGame.DomePierced -= Pierced; }
        void Pierced(Vector2 at) { if (FogRenderer.Revealed(runner.Cur, at.x, at.y)) Play("DomePierced", Near(at.x, at.y), at); }

        public void Setup(SimRunner runner, CameraRig rig, IReadOnlyDictionary<string, string> content)
        {
            UiGameBridge.Alerted -= Alert; UiGameBridge.Alerted += Alert;
            this.runner = runner;
            this.rig = rig;
            for (int i = 0; i < Voices; i++) { voices[i] = gameObject.AddComponent<AudioSource>(); voices[i].playOnAwake = false; }
            if (!content.TryGetValue("sounds", out var text)) { Debug.LogWarning("sounds: content/sounds.json missing"); return; }
            // The typed reader of sounds.json (sim/Game/Catalog.Sounds.cs): this file parses nothing. A number the file does not write is null there.
            var t = Hollowtide.Game.SoundTable.From(text);
            defaultVolume = t.Volume ?? defaultVolume; defaultJitter = t.PitchJitter ?? defaultJitter; defaultMax = t.MaxAtOnce ?? defaultMax;
            stepEvery = (t.StepEveryTiles ?? 1.05f) * StepTile;
            stepLeft = stepEvery / 2f;
            foreach (var p in t.Events)
            {
                var clips = Clips(p.Clips);
                if (clips.Length == 0) continue;
                shots[p.Key] = new Shot { Clips = clips, Volume = p.Volume ?? defaultVolume, Jitter = p.PitchJitter ?? defaultJitter, Max = p.MaxAtOnce ?? defaultMax, Pitch = p.Pitch ?? 1f, Delay = p.DelaySeconds ?? 0f, Duck = Mathf.Clamp01(p.DuckMusic ?? 1f), VolumeJitter = Mathf.Clamp01(p.VolumeJitter ?? 0f), Cooldown = Mathf.Max(0f, p.CooldownSeconds ?? 0f) };
            }
            foreach (var p in t.Loops)
            {
                var found = Clips(p.Clips);
                if (found.Length == 0) continue;
                var src = gameObject.AddComponent<AudioSource>();
                // Not started here: a loop plays only while it is wanted (see Update), so no clip is
                // ever alive at volume 0 waiting, and two music clips can never sound together.
                // A row of several clips does not loop one: it plays its tracks in turn (NextTrack).
                src.clip = found[0]; src.loop = found.Length == 1; src.volume = 0f; src.playOnAwake = false;
                var l = new Loop { Name = p.Key, Src = src, Clips = found, Volume = p.Volume ?? defaultVolume, Fade = p.FadeSeconds ?? 3f, FadeOut = p.FadeOutSeconds ?? p.FadeSeconds ?? 3f, Season = p.Season, Near = p.Near };
                if (p.PlayIn != null) foreach (var s in p.PlayIn) l.In.Add(s); else { l.In.Add("Day"); l.In.Add("Dusk"); l.In.Add("Night"); }
                loops.Add(l);
            }
            foreach (var p in t.Random)
            {
                var found = Clips(p.Clips);
                if (found.Length == 0) continue;
                var r = new RandomSound { Clips = found, Season = p.Season, Volume = p.Volume ?? defaultVolume, Pitch = p.Pitch ?? 1f, Min = p.EveryMin ?? 30f, Max = p.EveryMax ?? 60f };
                if (p.PlayIn != null) foreach (var s in p.PlayIn) r.In.Add(s);
                r.Near = p.Near;
                r.Next = Time.time + Random.Range(r.Min, r.Max);
                randoms.Add(r);
            }
            Debug.Log($"sounds: {shots.Count} event sounds, {loops.Count} loops, {randoms.Count} random");
        }

        static readonly string[] Phases = { "Day", "Dusk", "Night" };

        bool piercedHooked;
        void Update()
        {
            if (!piercedHooked) { piercedHooked = true; WorldGame.DomePierced -= Pierced; WorldGame.DomePierced += Pierced; }
            if (runner == null || runner.Sim == null) return;
            var s = runner.Cur;
            var sim = runner.Sim;
            float now = Time.time;
            for (int i = 0; i < Voices; i++)
                if (voiceKey[i] != null && now >= voiceEnds[i]) { playingPerKey[voiceKey[i]]--; voiceKey[i] = null; }
            DelaysAndDuck();
            // 19 Nov (design and sound: the start menu is quiet): behind the menu no world one-shot plays and the delayed ones are dropped
            // (a BossComing sting 10.5 s late or the moon howl would land in the menu); the loops below fall to the "Menu" phase.
            bool menu = UiGameBridge.MenuUp;
            if (menu) later.Clear();

            var (heroDied, riftWoke) = ScanEvents();
            if (!menu) foreach (var e in runner.Events) EventSound(e, s, sim, now, heroDied, riftWoke);
            for (int i = later.Count - 1; i >= 0; i--)
                if (now >= later[i].at) { Play(later[i].key, later[i].volume, later[i].where); later.RemoveAt(i); }

            if (!menu) Banners(s, sim);
            // The pause toggle (menu or Space): the runner's pace going to 0 and back, not the first look at it.
            int speed = runner.Speed;
            if (!menu && lastSpeed >= 0 && (lastSpeed == 0) != (speed == 0)) Play(speed == 0 ? "Paused" : "Unpaused", 1f);
            lastSpeed = speed;

            if (!menu) Footsteps(s);

            // Loops: fade toward their target volume.
            string phase = menu ? "Menu" : s.Phase < 3 ? Phases[s.Phase] : "Day";   // sound 32e014d5: only music.menu plays in "Menu"
            string season = s.SeasonName;   // content's name; rows match it ignoring case
            bool musicOn = UiGameBridge.MusicOn, soundsOn = UiGameBridge.SoundsOn;
            LoopsFrame(s, sim, menu, phase, season, musicOn, soundsOn);
            RandomSounds(now, soundsOn, phase, season);
        }

        // What this frame's events say before any sound plays: the hero's death, a rift waking, who resisted a hit, who shot at what.
        (int heroDied, bool riftWoke) ScanEvents()
        {
            // The hero's death comes as HeroDied and as a unit's Died: play it once.
            int heroDied = 0;
            foreach (var e in runner.Events) if (e.Type == EventTypes.HeroDied) heroDied = e.Id;
            // A rift wakes this frame (one rift per night): its RiftWoke replaces the dusk horn, they would overlap (design, 10 Nov).
            bool riftWoke = false;
            foreach (var e in runner.Events) if (e.Type == EventTypes.RiftChosen) riftWoke = true;
            resisted.Clear();
            foreach (var e in runner.Events) if (e.Type == EventTypes.Resisted) resisted.Add(e.Id);   // its Hit plays EnemyHit.resisted (sim c7d278a)

            // Who shot this frame and at what (EnemyShot: Id the shooter, Other the target), so a blow on a wall from a shooter is an arrow.
            shotAt.Clear();
            foreach (var e in runner.Events) if (e.Type == EventTypes.EnemyShot) shotAt.Add(((long)e.Id << 32) | (uint)e.Other);
            return (heroDied, riftWoke);
        }

        // The sound of one event: the ones another sound covers are left out, its row is found from its kind and detail, and it plays where it happened (some are heard everywhere, some a little late).
        void EventSound(WorldEvent e, RenderSnapshot s, ISimSource sim, float now, int heroDied, bool riftWoke)
        {
            // 17 Nov (sound, Yassine: "I CAN'T HEAR the runner hitting the wall"): a blow on a wall, a building or a unit has its own
            // keys, is heard in fog and far off, and is panned to its side (HitOnThing).
            if (e.Type == EventTypes.Hit && e.Id != s.HearthId && !SimIds.IsEnemy(e.Id) && HitOnThing(e, s, sim, now)) return;
            // A rift wakes at dusk (design, 10 Nov): one call heard from anywhere, placed at that rift so it comes
            // from its side of the screen, fog or not. Sound's row "RiftWoke"; silent until it exists.
            if (e.Type == EventTypes.RiftChosen) { Play("RiftWoke", 1f, new Vector2(e.X, e.Y)); return; }
            if (riftWoke && e.Type == EventTypes.PhaseChanged && e.Kind == 1) return;   // 1: dusk
            if (e.Type == (int)Hollowtide.Game.EventType.BossArrived && e.Other != 0) return;   // BossArrived (sim efec262c): only a boss walking on by day roars here; with its wave WaveStarted roars, a called one is Summoned
            if (e.Type == EventTypes.Died && (e.Other == 3 || (e.Other == 2 && heroDied != 0 && e.Id == heroDied))) return;   // the hero's own death has its sound
            // The sound key for this event and its detail, worked out once and reused (no strings
            // built per event): ShotFired by projectile, Died by enemy (or "unit"), Hit by damage
            // kind (or the Hearthfire), PhaseChanged by phase, WaveStarted with a boss ("boss").
            // A building's stone (Material 1) is read from the last tick's rows: a broken one is gone from this one.
            int detail = DetailOf(e, s);
            long ck = ((long)e.Type << 32) | (uint)(detail + 16);
            if (!keyCache.TryGetValue(ck, out var key)) keyCache[ck] = key = KeyFor(sim, e.Type, detail);
            if (key != null) RowsAsked[key] = RowsAsked.TryGetValue(key, out var nAsked) ? nAsked + 1 : 1;   // checks: which rows events asked for
            bool everywhere = HeardEverywhere(e);
            if (!everywhere && !FogRenderer.Revealed(s, e.X, e.Y)) return;
            float vol = everywhere ? 1f : Near(e.X, e.Y);
            Vector2? where = everywhere ? (Vector2?)null : new Vector2(e.X, e.Y);
            if (e.Type == EventTypes.Hit && resisted.Contains(e.Id) && shots.ContainsKey("EnemyHit.resisted")) key = "EnemyHit.resisted";
            if (shots.TryGetValue(key, out var delayed) && delayed.Delay > 0f) later.Add((now + delayed.Delay, key, vol, where));
            // 18 Nov (sound): a waking rift is heard at full level but from its side, so the player knows where the threat is.
            else if (e.Type == (int)Hollowtide.Game.EventType.RiftWoke) PlayPanned(key, vol, new Vector2(e.X, e.Y));
            else Play(key, vol, where);
        }

        // The detail that picks an event's row: the projectile, the enemy, the damage kind, the phase, the boss, burnt or stone.
        int DetailOf(WorldEvent e, RenderSnapshot s)
        {
            int stone = (e.Type == EventTypes.BuildingDamaged || e.Type == EventTypes.BuildingDestroyed) && stoneIds.Contains(e.Id) ? 2 : 0;
            int detail = e.Type == EventTypes.ShotFired || e.Type == EventTypes.ProjectileLanded || e.Type == EventTypes.PhaseChanged || e.Type == EventTypes.HeroGathered
                || e.Type == EventTypes.FireArrow || e.Type == EventTypes.ShieldBurnt || e.Type == EventTypes.BossSpecial || e.Type == EventTypes.TowerDry || e.Type == (int)Hollowtide.Game.EventType.BossComing || e.Type == (int)Hollowtide.Game.EventType.BossArrived || e.Type == (int)Hollowtide.Game.EventType.TowerUpgraded || e.Type == (int)Hollowtide.Game.EventType.ShotZapped ? e.Kind
                : e.Type == EventTypes.Died ? (e.Other == 2 ? -2 : e.Kind)
                : e.Type == EventTypes.Hit ? HitDetail(e.Id, e.Kind, s.HearthId)
                : e.Type == EventTypes.WaveStarted ? (e.Kind >= 0 ? BossBase + e.Kind : -5)
                : e.Type == EventTypes.WallDestroyed ? e.Other   // 1 when it burnt down
                : e.Type == EventTypes.BuildingDestroyed ? e.Other + stone   // 1 burnt down, 2 stone
                : e.Type == EventTypes.BuildingDamaged ? stone
                : e.Type == EventTypes.BuildingUpgraded ? e.Other   // the new Material, 1 stone
                : e.Type == Hollowtide.Core.CoreEvents.TrapGone ? e.Kind   // 18 Nov (sound b06a6f4b): why it went, 0 used 1 burnt 2 smashed 3 removed
                : -1;
            return detail;
        }

        // The events heard from anywhere on the map, fog or not: a rift waking, the phase, the run's end, a level up, a wave, the full moon, a boss.
        static bool HeardEverywhere(WorldEvent e)
        {
            bool everywhere = e.Type == (int)Hollowtide.Game.EventType.RiftWoke || e.Type == EventTypes.PhaseChanged || e.Type == EventTypes.RunWon || e.Type == EventTypes.RunLost || e.Type == EventTypes.HearthfireLevel || e.Type == EventTypes.WaveStarted || e.Type == (int)Hollowtide.Game.EventType.FullMoonRose || e.Type == (int)Hollowtide.Game.EventType.BossComing || e.Type == (int)Hollowtide.Game.EventType.BossArrived;   // 146 FullMoonRose (rules 56): the howl; 149 BossComing (rules 75): the sting
            return everywhere;
        }

        // The loops: one music and one ambience bed picked for the phase and season, the near loops by what is near, each faded toward its volume.
        void LoopsFrame(RenderSnapshot s, ISimSource sim, bool menu, string phase, string season, bool musicOn, bool soundsOn)
        {
            // One music and one ambience at a time: of the music loops (names "music.") and of the
            // ambience beds (the others with no "near"), only the best match for now is wanted: a loop
            // for this season beats one for any season, the later one in the file wins a tie. The
            // others fade out and stop; the chosen one starts and fades in (a cross fade).
            Loop music = null, bed = null;
            foreach (var l in loops)
            {
                if (l.Near != null || !l.In.Contains(phase) || (l.Season != null && !string.Equals(l.Season, season, System.StringComparison.OrdinalIgnoreCase))) continue;
                if (l.Name.StartsWith("music.")) { if (music == null || l.Season != null || music.Season == null) music = l; }
                else if (bed == null || l.Season != null || bed.Season == null) bed = l;
            }
            foreach (var l in loops)
            {
                var (want, isMusic) = LoopWant(l, s, sim, music, bed, menu, musicOn, soundsOn);
                if (want > 0f && !l.Src.isPlaying)
                {
                    // Several clips: the next track, whether the last one ran out or the row starts again (a new day).
                    if (l.Clips.Length > 1)
                    {
                        bool ended = l.Src.volume > 0.001f;   // still faded in: the track ran out (a fresh start fades in from 0)
                        l.Src.clip = NextTrack(l);
                        Debug.Log($"playtest: sound track: {l.Name} plays {l.Src.clip.name} ({(ended ? "the last one ended" : "starting")}, track {l.Played}, {l.Clips.Length} in the row)");
                        if (!ended) l.Src.volume = 0f;
                    }
                    l.Src.Play();
                    Debug.Log($"playtest: sound loop start: {l.Name} ({phase}, {season})");
                    // The check on one music at a time: a second one starting while another still plays.
                    if (isMusic) foreach (var o in loops) if (o != l && o.Name.StartsWith("music.") && o.Src.isPlaying) Debug.Log($"playtest: sound loop overlap: {l.Name} over {o.Name}, volume {o.Src.volume:0.00}");
                }
                // The way in takes the row's fadeSeconds, the way out its fadeOutSeconds (the attacked loop: in 1 s, out 3 s); the world goes quiet over 0.3 s when the menu comes up.
                float fade = menu && want < l.Src.volume ? 0.3f : want < l.Src.volume ? l.FadeOut : l.Fade;
                l.Src.volume = Mathf.MoveTowards(l.Src.volume, want, Time.deltaTime * Mathf.Max(0.05f, l.Volume) / Mathf.Max(0.1f, fade));
                if (want <= 0f && l.Src.isPlaying && l.Src.volume <= 0.001f) { l.Src.Stop(); Debug.Log($"playtest: sound loop stop: {l.Name} ({phase}, {season})"); }
            }
            Audible.Clear();
            foreach (var l in loops) if (l.Src.isPlaying && l.Src.volume > 0.05f * Mathf.Max(0.05f, l.Volume)) Audible.Add(l.Name);
        }

        // How loud a loop wants to be now: near loops by what is near, the chosen music and bed at their volume, the toggles and sliders, the duck.
        (float want, bool isMusic) LoopWant(Loop l, RenderSnapshot s, ISimSource sim, Loop music, Loop bed, bool menu, bool musicOn, bool soundsOn)
        {
            float want;
            if (l.Near == Hollowtide.Game.SoundNear.Fire) want = l.Volume * NearLoop(s.HearthX, s.HearthY) * (0.7f + 0.15f * s.HearthLevel);
            else if (l.Near == Hollowtide.Game.SoundNear.Belts) want = l.Volume * (s.BeltItemCount > 0 ? NearestBelt(s) : 0f);
            else if (l.Near == "burning") want = l.Volume * (s.BurnCount > 0 ? NearestBurning(s) : 0f);
            else if (l.Near == "stunned") want = l.Volume * NearestShocked(s);   // 26 Nov (FTT-272): the buzz near a monster stunned by LIGHTNING (Effects.Shocked, never a stun arrow), silent when none
            else if (l.Near == "attacked") want = l.Volume * (AnyHittingStructure(s) ? 1f : 0f);   // 26 Nov (FTT-269): full while any monster hits a wall, gate, building or belt
            else if (l.Near == "junk_thrower") want = l.Volume * NearestJunkThrower(s, sim);   // the Bone Clogger's chatter (sound 19 Nov)
            else if (l.Near != null && l.Near.StartsWith("working:")) want = l.Volume * NearestWorking(s, sim, l.Near.Substring(8)) * WorkingSoft;
            else if (l.Near != null) want = 0f;   // tower loops wait for a tower look that says it is fed
            else want = l == music || l == bed ? l.Volume : 0f;
            if (menu && l.Near != null) want = 0f;   // no hearth, belt, fire or work near the menu
            // The top strip's toggles: music for the music loops, sounds for everything else.
            bool isMusic = l.Name.StartsWith("music.");
            if (!(isMusic ? musicOn : soundsOn)) want = 0f;
            want *= isMusic ? UiGameBridge.MusicLevel : UiGameBridge.EffectsLevel;   // the pause menu's sliders
            if (isMusic || l == bed) want *= duckNow;   // a ducking row playing (the full moon howl)
            return (want, isMusic);
        }

        // The random one shots (a bird, leaves): each on its own clock, in its phases and season, never the same clip twice in a row.
        void RandomSounds(float now, bool soundsOn, string phase, string season)
        {
            foreach (var r in randoms)
                if (now >= r.Next)
                {
                    r.Next = now + Random.Range(r.Min, r.Max);
                    if (!soundsOn || (r.In.Count > 0 && !r.In.Contains(phase)) || (r.Season != null && !string.Equals(r.Season, season, System.StringComparison.OrdinalIgnoreCase))) continue;
                    int pick = Random.Range(0, r.Clips.Length);
                    if (r.Clips.Length > 1 && pick == r.Last) pick = (pick + 1 + Random.Range(0, r.Clips.Length - 1)) % r.Clips.Length;
                    r.Last = pick;
                    // 18 Nov (sound c310a44c, autumn.leaves "near": "trees"): only with leafy trees on screen, louder with more of them,
                    // and fuller while leaves are falling.
                    float near = 1f;
                    if (r.Near == "trees")
                    {
                        var lf = WorldGame.Current != null ? WorldGame.Current.Leafy : null;
                        int n = lf != null ? lf.TreesAdded : 0;
                        if (n == 0) continue;
                        near = Mathf.Clamp01(0.35f + n / 20f) * (lf.ClumpsFallen > 0 || WorldGame.Current.LeavesFalling ? 1f : 0.7f);
                    }
                    PlayClip(null, r.Clips[pick], r.Volume * near, r.Pitch, 0f, 0f);
                }
        }

        // Per tick, each building's banner (its light, or grace) and its stone, by id. BannerChanged when a
        // banner seen last tick has another colour now; a building seen for the first time says nothing.
        int lastSpeed = -1, bannerTick = -1;
        ISimSource bannerSim;
        Dictionary<int, byte> banners = new Dictionary<int, byte>(), bannersNext = new Dictionary<int, byte>();
        readonly HashSet<int> stoneIds = new HashSet<int>();
        const byte GraceBanner = 255;

        void Banners(RenderSnapshot s, ISimSource sim)
        {
            if (sim != bannerSim) { bannerSim = sim; banners.Clear(); stoneIds.Clear(); bannerTick = -1; lastSpeed = -1; }
            if (s.Tick == bannerTick) return;
            bannerTick = s.Tick;
            bannersNext.Clear();
            stoneIds.Clear();
            for (int i = 0; i < s.BuildingCount; i++)
            {
                int id = s.BuildingId[i];
                if (s.BuildingStone[i]) stoneIds.Add(id);
                byte light = s.BuildingLight[i];
                if (light == RenderSnapshot.LightNone) { if (s.BuildingLightReason[i] != RenderSnapshot.LightGrace) continue; light = GraceBanner; }
                bannersNext[id] = light;
                if (banners.TryGetValue(id, out var was) && was != light && FogRenderer.Revealed(s, s.BuildingX[i], s.BuildingY[i]))
                    Play("BannerChanged", Near(s.BuildingX[i], s.BuildingY[i]), new Vector2(s.BuildingX[i], s.BuildingY[i]));
            }
            (banners, bannersNext) = (bannersNext, banners);
        }

        // One step per stretch walked, so the steps keep up with any speed and stop when he does.
        void Footsteps(RenderSnapshot s)
        {
            var at = new Vector2(s.HeroX, s.HeroY);
            float walked = (at - stepFrom).magnitude;
            stepFrom = at;
            if (s.HeroState != RenderSnapshot.HeroWalking || walked > 5f) return;   // more than that in a frame is a respawn
            stepLeft -= walked;
            if (stepLeft > 0f) return;
            stepLeft = Mathf.Max(stepLeft + stepEvery, 0.1f);
            string key = "HeroStep." + (GroundAt != null ? GroundAt(at) : "grass");
            if (!shots.ContainsKey(key)) key = "HeroStep";
            if (shots.ContainsKey(key)) FeelHooks.Sounded(key, WorldKit.ToWorld(at.x, at.y));
            if (TestRun.Muted || !UiGameBridge.SoundsOn) return;
            float near = Near(s.HeroX, s.HeroY);
            if (near <= 0.01f || !shots.TryGetValue(key, out var sh)) return;
            int n = sh.Clips.Length, pick = Random.Range(0, n);
            if (n > 1 && sh.Clips[pick] == lastStep) pick = (pick + 1 + Random.Range(0, n - 1)) % n;
            lastStep = sh.Clips[pick];
            PlayClip(key, lastStep, sh.Volume * near, sh.Pitch, sh.Jitter, 0f);
        }

        // The UI's own sounds: a click, a placement, a refusal, a dismantle, a tower's hopper empty at
        // night (at the tower). "place" stays quiet when the sim's BuildingPlaced just played.
        float lastPlaced;
        readonly HashSet<string> unknownUi = new HashSet<string>();
        readonly HashSet<int> resisted = new HashSet<int>();
        public void PlayUi(string name, Vector2? at)
        {
            float near = at.HasValue ? Near(at.Value.x, at.Value.y) : 1f;
            switch (name)
            {
                case "click": Play("UiClick", 1f, at); break;
                case "place":
                    // A wall line that changed weaker pieces' material says so instead of BuildingPlaced (until
                    // its clip lands, BuildingPlaced); a building spliced onto a belt adds one BeltsRefunded, not one a piece.
                    string up = UiGameBridge.PlacedUpgrade;
                    if (up != null) Play(shots.ContainsKey("BuildingUpgraded." + up) ? "BuildingUpgraded." + up : "BuildingPlaced", 1f, at);
                    else if (Time.time - lastPlaced > 0.3f) Play("BuildingPlaced", 1f, at);
                    if (UiGameBridge.PlacedOverBelts) Play("BeltsRefunded", 1f, at);
                    break;
                case "refused": Play(shots.ContainsKey("Refused") ? "Refused" : "UiClick", 1f, at); break;
                case "dismantle": Play("Dismantled", 1f, at); break;
                case "hopper_empty": Play("HopperEmptyAtNight", Mathf.Max(0.5f, near), at); break;
                // Any other ui event (14 Nov: ui raises its own, the refusal sound among them) plays sound's row "Ui.<name>", else a
                // row named as the event itself; silent until one of them exists, so ui can add events without a code change here.
                default:
                    // A row in its cooldown (the hero's voice, Ui.refused_far: once every 4 s) gives way to the plain refusal for a refused_
                    // event, so every click still answers.
                    if (name != null && Ready("Ui." + name)) Play("Ui." + name, 1f, at);
                    else if (name != null && !name.StartsWith("Ui.") && Ready(name)) Play(name, 1f, at);
                    else if (name != null && name.StartsWith("refused_")) Play(shots.ContainsKey("Refused") ? "Refused" : "UiClick", 1f, at);   // refused_far, refused_hero_down: the plain refusal
                    else if (name != null && !shots.ContainsKey("Ui." + name) && !shots.ContainsKey(name) && unknownUi.Add(name)) Debug.Log($"sounds: no row for ui event {name} (Ui.{name} or {name})");
                    break;
            }
        }

        // Whether a row can sound now: it exists and is out of its cooldown.
        bool Ready(string key) => shots.TryGetValue(key, out var sh) && Time.time - sh.LastAt >= sh.Cooldown;

        void Play(string key, float distanceVolume, Vector2? at = null)
        {
            if (key == "BuildingPlaced") lastPlaced = Time.time;
            if (distanceVolume <= 0.01f || !shots.TryGetValue(key, out var sh)) return;
            if (Time.time - sh.LastAt < sh.Cooldown) return;   // a row with a cooldown (the hero's voice) speaks at most that often
            sh.LastAt = Time.time;
            playingPerKey.TryGetValue(key, out var n);
            if (n >= sh.Max) return;   // a crowd: this sound is already playing enough times
            FeelHooks.Sounded(key, at.HasValue ? WorldKit.ToWorld(at.Value.x, at.Value.y) : (Vector3?)null);
            if (!UiGameBridge.SoundsOn) return;
            var clip = sh.Clips[Random.Range(0, sh.Clips.Length)];
            float vol = sh.Volume * distanceVolume * (1f - Random.Range(0f, sh.VolumeJitter));
            // 19 Nov (sound, the full moon howl): a row's "delaySeconds" starts it that long after its event, and "duckMusic" lowers
            // the music and the ambience beds to that share while it plays, back over about 1 s after.
            if (sh.Delay > 0f) { delayed.Add((Time.time + sh.Delay, key, clip, vol, sh)); return; }
            StartRow(key, clip, vol, sh);
        }

        readonly List<(float at, string key, AudioClip clip, float vol, Shot sh)> delayed = new List<(float, string, AudioClip, float, Shot)>();
        float duckTo = 1f, duckUntil, duckNow = 1f;
        void StartRow(string key, AudioClip clip, float vol, Shot sh)
        {
            PlayClip(key, clip, vol, sh.Pitch, sh.Jitter, 0f);
            if (sh.Duck < 1f) { duckTo = Mathf.Min(duckTo, sh.Duck); duckUntil = Mathf.Max(duckUntil, Time.time + clip.length / Mathf.Max(0.1f, sh.Pitch)); }
        }
        // Each frame: the delayed rows whose time came, and the duck easing (down in 0.3 s, back up over 1 s once the row ended).
        void DelaysAndDuck()
        {
            for (int i = delayed.Count - 1; i >= 0; i--)
                if (Time.time >= delayed[i].at) { var d = delayed[i]; delayed.RemoveAt(i); if (UiGameBridge.SoundsOn) StartRow(d.key, d.clip, d.vol, d.sh); }
            if (Time.time > duckUntil) duckTo = 1f;
            duckNow = Mathf.MoveTowards(duckNow, duckTo, Time.deltaTime * (duckTo < duckNow ? 3f : 1f));
        }

        void PlayClip(string key, AudioClip clip, float volume, float pitch, float jitter, float _)
        {
            int best = -1;
            float bestEnd = float.MaxValue;
            for (int i = 0; i < Voices; i++)
            {
                if (!voices[i].isPlaying) { best = i; break; }
                if (voiceEnds[i] < bestEnd) { bestEnd = voiceEnds[i]; best = i; }
            }
            if (best < 0) return;
            if (voiceKey[best] != null) { playingPerKey[voiceKey[best]]--; voiceKey[best] = null; }
            var v = voices[best];
            v.clip = clip;
            v.volume = volume * UiGameBridge.EffectsLevel;   // every one shot is an effect: the pause menu's slider
            v.pitch = pitch * (1f + Random.Range(-jitter, jitter));
            v.panStereo = nextPan;   // 0 for every sound but the panned blows
            v.Play();
            voiceEnds[best] = Time.time + clip.length / Mathf.Max(0.1f, v.pitch);
            if (key != null)
            {
                voiceKey[best] = key;
                playingPerKey.TryGetValue(key, out var n);
                playingPerKey[key] = n + 1;
            }
        }

        // 1 at the camera's focus, 0 at Hearing metres, so what is on screen is what you hear.
        float Near(float x, float y)
        {
            if (rig == null) return 1f;
            float d = Vector2.Distance(new Vector2(rig.Focus.x, rig.Focus.z), new Vector2(x, y));
            float zoom = Mathf.InverseLerp(110f, 8f, rig.Distance);   // a little louder close up
            return Mathf.Clamp01(1f - d / Hearing) * Mathf.Lerp(0.7f, 1f, zoom);
        }

        // A "near": "working:<building kind>" loop (design, 10 Nov: work.sawmill, work.forge, work.kiln): the nearest
        // building of that kind that is working now (FeelHooks.Working), the same falloff as everything else, kept soft.
        const float WorkingSoft = 0.6f;
        float NearestWorking(RenderSnapshot s, ISimSource sim, string kind)
        {
            float best = 0f;
            for (int i = 0; i < s.BuildingCount; i++)
            {
                int k = s.BuildingKind[i];
                if (k < 0 || k >= sim.BuildingNames.Count || sim.BuildingNames[k] != kind || !FeelHooks.Working(s.BuildingId[i])) continue;
                best = Mathf.Max(best, NearLoop(s.BuildingX[i], s.BuildingY[i]));
            }
            return best;
        }

        // The "near" loops (Yassine, 10 Nov: heard only when the camera is over the thing): full within LoopFull metres of
        // the camera's ground point, silent by LoopSilent, a smooth fade between.
        const float LoopFull = 6f, LoopSilent = 12f;
        float NearLoop(float x, float y)
        {
            if (rig == null) return 1f;
            float d = Vector2.Distance(new Vector2(rig.Focus.x, rig.Focus.z), new Vector2(x, y));
            float k = Mathf.Clamp01((LoopSilent - d) / (LoopSilent - LoopFull));
            return k * k * (3f - 2f * k);
        }

        float NearestBelt(RenderSnapshot s)
        {
            float best = 0f;
            for (int i = 0; i < s.BeltCount; i++)
                best = Mathf.Max(best, NearLoop((s.BeltFromX[i] + s.BeltToX[i]) / 2f, (s.BeltFromY[i] + s.BeltToY[i]) / 2f));
            return best * best;
        }

        // The nearest thing on fire (State.Burning), the same falloff as the belts.
        // The nearest live enemy whose kind throws junk (content's JunkItem), as near "burning" reads its fires.
        float NearestJunkThrower(RenderSnapshot s, ISimSource sim)
        {
            if (JunkKind == null) return 0f;
            float best = 0f; var en = s.Enemies;
            for (int i = 0; i < en.High; i++) if (en.Alive[i] && JunkKind(en.Kind[i])) best = Mathf.Max(best, NearLoop(en.X[i], en.Y[i]));
            return best * best;
        }
        public static System.Func<int, bool> JunkKind;   // RealSim.ThrowsJunk

        // How loud the buzz is: by the nearest monster whose stun comes from lightning (the rules' Shocked bit), squared like the fire's crackle.
        float NearestShocked(RenderSnapshot s)
        {
            var en = s.Enemies;
            float best = 0f;
            for (int i = 0; i < en.High; i++)
                if (en.Alive[i] && (en.Effects[i] & (byte)Hollowtide.Core.Effects.Shocked) != 0) best = Mathf.Max(best, NearLoop(en.X[i], en.Y[i]));
            return best * best;
        }

        // True while any monster is attacking a wall, a gate, a building or a belt (its target's id says which kind of thing it is).
        public static bool AnyHittingStructure(RenderSnapshot s)
        {
            var en = s.Enemies;
            for (int i = 0; i < en.High; i++)
            {
                if (!en.Alive[i] || en.State[i] != (byte)Hollowtide.Core.EnemyState.Attacking || en.Target[i] == 0) continue;
                int kind = Hollowtide.Core.Ids.Kind(en.Target[i]);
                if (kind == Hollowtide.Core.Ids.KindWall || kind == Hollowtide.Core.Ids.KindBuilding || kind == Hollowtide.Core.Ids.KindBelt) return true;
            }
            return false;
        }

        float NearestBurning(RenderSnapshot s)
        {
            float best = 0f;
            for (int i = 0; i < s.BurnCount; i++) best = Mathf.Max(best, NearLoop(s.BurnX[i], s.BurnY[i]));
            return best * best;
        }

        // "clip" is one file name or a list of them (one is picked at random per play).
        static AudioClip[] Clips(List<string> names)
        {
            var list = new List<AudioClip>();
            foreach (var x in names) Add(x);
            return list.ToArray();
            void Add(string name)
            {
                var c = ArtTable.Clip(name);
                if (c != null) list.Add(c); else Debug.LogWarning("sounds: missing clip " + name);
            }
        }

        readonly Dictionary<long, string> keyCache = new Dictionary<long, string>();
        static string[] materials;
        string ShotKey(string name, string projectile)
        {
            if (projectile != null)
            {
                if (shots.ContainsKey(name + "." + projectile)) return name + "." + projectile;
                string b = projectile;
                foreach (var m in materials ??= LookTable.List("projectileMaterials"))   // Looks.json (21 Nov: typed here)
                    if (b.StartsWith(m) && b.Length > m.Length && char.IsUpper(b[m.Length])) { b = char.ToLower(b[m.Length]) + b.Substring(m.Length + 1); break; }
                if (shots.ContainsKey(name + "." + b)) return name + "." + b;
            }
            if (shots.ContainsKey(name)) return name;
            return shots.ContainsKey(name + ".arrow") ? name + ".arrow" : name;
        }
        // The quick scene's check: the row a shot of this projectile plays, null when it would be silent.
        public string FiredRow(string projectile) { string k = ShotKey("ShotFired", projectile); return shots.ContainsKey(k) ? k : null; }
        public static readonly Dictionary<string, int> RowsAsked = new Dictionary<string, int>();
        string KeyFor(ISimSource sim, int type, int detail)
        {
            string name = sim.EventName(type);
            string extra = null;
            if (type == EventTypes.ShotFired || type == EventTypes.ProjectileLanded)
            {
                // 18 Nov (Yassine: "arrows land but are not fired"): the per ammo missiles (stoneArrow, stoneBolt, stoneVolley, flame...)
                // had no row and fell to a plain row that does not exist either: silent. Each tries its own row, then its base kind
                // without the material (stoneArrow to arrow, ironBolt to bolt), then the arrow's, so a shot is never silent.
                // 19 Nov night (sim rules 68, sound): a runner thrown by a catapult is ShotFired with Kind -2 (CoreEvents.ThrownBody),
                // no projectile name; it plays ShotFired.runner (the catapult's creak and release), never the arrow's twang.
                if (detail == -2) return name + ".runner";
                return ShotKey(name, Name(sim.ProjectileNames, detail));
            }
            else if (type == Hollowtide.Core.CoreEvents.TrapGone)
            {
                // TrapGone.<why>, plain TrapGone for an unknown why or a missing row.
                string why = detail == 0 ? "used" : detail == 1 ? "burnt" : detail == 2 ? "smashed" : detail == 3 ? "removed" : null;
                return why != null && shots.ContainsKey(name + "." + why) ? name + "." + why : name;
            }   // 17 Nov: ProjectileLanded.<projectile> (sound's volley)
            else if (type == EventTypes.Died)
            {
                extra = detail == -2 ? "unit" : Name(sim.EnemyNames, detail);
                // An enemy's own EnemyDied.<kind> first, then the older Died.<kind>, then plain EnemyDied.
                if (detail != -2)
                {
                    if (extra != null && shots.ContainsKey("EnemyDied." + extra)) return "EnemyDied." + extra;
                    if ((extra == null || !shots.ContainsKey("Died." + extra)) && shots.ContainsKey("EnemyDied")) return "EnemyDied";
                }
            }
            else if (type == EventTypes.Hit)
            {
                if (detail == -3) return "HearthfireHit";
                // 13 Nov (sound, for his hit sounds): a hit on an enemy tries EnemyHit.<damage kind> first (EnemyHit.pierce: an
                // arrow in an enemy, EnemyHit.physical: a blade), then the Hit.<damage kind> every hit had; walls, buildings and
                // units never take the EnemyHit rows.
                bool onEnemy = detail >= EnemyHitBase;
                if (onEnemy) detail -= EnemyHitBase;
                extra = detail >= 0 && detail < DamageKinds.Names.Length ? DamageKinds.Names[detail] : null;
                if (onEnemy && extra != null && shots.ContainsKey("EnemyHit." + extra)) return "EnemyHit." + extra;
            }
            else if (type == EventTypes.PhaseChanged) extra = detail >= 0 && detail < 3 ? Phases[detail] : null;
            else if (type == EventTypes.WaveStarted && detail >= BossBase)
            {
                // The boss's own roar, WaveStarted.boss.<kind>, else the plain boss roar.
                string boss = Name(sim.EnemyNames, detail - BossBase);
                if (boss != null && shots.ContainsKey("WaveStarted.boss." + boss)) return "WaveStarted.boss." + boss;
                extra = "boss";
            }
            else if (type == 149 || type == 150)
            {
                // 19 Nov (sound): BossComing.<boss> / BossArrived.<boss>, else the plain row.
                string boss = Name(sim.EnemyNames, detail);
                if (boss != null && shots.ContainsKey(name + "." + boss)) return name + "." + boss;
            }
            else if (type == (int)Hollowtide.Game.EventType.ShotZapped) extra = Name(sim.ProjectileNames, detail);   // 26 Nov (FTT-271): ShotZapped.skullRock / ShotZapped.meteor, else the plain row
            else if (type == EventTypes.HeroGathered) extra = Name(sim.ItemNames, detail);
            // 10 Nov: FireArrow.<enemy>, ShieldBurnt.<enemy>, BossSpecial.<boss>, TowerDry.<tower kind>, each falling back to the bare name.
            else if (type == EventTypes.FireArrow || type == EventTypes.ShieldBurnt || type == EventTypes.BossSpecial) extra = Name(sim.EnemyNames, detail);
            else if (type == EventTypes.TowerDry) extra = Name(sim.BuildingNames, detail);
            else if (type == 151) extra = Name(sim.BuildingNames, detail);   // TowerUpgraded.<building>, else the plain row (sound, 19 Nov)
            else if (type == EventTypes.WallDestroyed && detail == 1) extra = "burnt";
            else if (type == EventTypes.BuildingDestroyed)
            {
                // Burnt down first, then stone (wood and plank keep the plain sound).
                if ((detail & 1) != 0 && shots.ContainsKey(name + ".burnt")) return name + ".burnt";
                if ((detail & 2) != 0) extra = "stone";
            }
            else if (type == EventTypes.BuildingDamaged && detail == 2) extra = "stone";
            else if (type == EventTypes.BuildingUpgraded)
            {
                // The stone upgrade; BuildingPlaced until its clip lands, so it is never silent.
                string k = detail == 1 ? name + ".stone" : name;
                return shots.ContainsKey(k) ? k : "BuildingPlaced";
            }
            return extra != null && shots.ContainsKey(name + "." + extra) ? name + "." + extra : name;
        }

        const int BossBase = 1000;
        const int EnemyHitBase = 2000;   // a hit's detail: the damage kind plus this when the target is an enemy
        // ---------- blows on walls, buildings and units (17 Nov, shift-sound) ----------
        // Keys, the first row that exists wins (sound fills them; each falls back to the next, so nothing goes silent):
        //   a wall:     [ArrowOnWall.<wall kind>, ArrowOnWall] when the attacker shot it this frame, then WallHit.<wall kind>.<enemy kind>,
        //               WallHit.<wall kind>, WallHit, Hit.physical; under 30% of its life after the blow, "<key>.cracking" first.
        //   a building: BuildingHit.<stone|wood>, Hit.physical.    a unit: UnitHit, Hit.physical.
        // Wall blows are grouped by place: within 0.3 s and 8 m the first two play as themselves, from the third one "WallHit.crowd" voice
        // stands for them, louder with their number (0.4 + 0.12 a blow, at most 1), at most one every 0.35 s per place.
        // Heard in fog, at least 0.3 loud out to 140 m (Near reaches 0 at 70), and panned to the side of the camera it comes from.
        readonly HashSet<long> shotAt = new HashSet<long>();
        sealed class BlowSpot { public Vector2 at; public float last, lastCrowd = -9f; public int count; }
        readonly List<BlowSpot> blowSpots = new List<BlowSpot>();
        const float CrowdWindow = 0.3f, CrowdReach = 8f, CrowdEvery = 0.35f, FarFloor = 0.3f, FarReach = 140f, Cracking = 0.3f;

        string First(params string[] keys) { foreach (var k in keys) if (k != null && shots.ContainsKey(k)) return k; return null; }

        bool HitOnThing(WorldEvent e, RenderSnapshot s, ISimSource sim, float now)
        {
            string attacker = null;
            if (SimIds.IsEnemy(e.Other)) { int sl = SimIds.Slot(e.Other); if (sl < s.Enemies.High && s.Enemies.Alive[sl]) attacker = Name(sim.EnemyNames, s.Enemies.Kind[sl]); }
            string key = null; bool wall = false;
            if (SimIds.IsWall(e.Id))
            {
                wall = true;
                string kind = null; float hp = 1f;
                for (int w = 0; w < s.WallCount; w++) if (s.WallId[w] == e.Id) { kind = Name(sim.WallNames, s.WallKind[w]); hp = s.WallHp01[w]; break; }
                bool arrow = shotAt.Contains(((long)e.Other << 32) | (uint)e.Id);
                key = arrow ? First(kind != null ? "ArrowOnWall." + kind : null, "ArrowOnWall") : null;
                key ??= First(kind != null && attacker != null ? $"WallHit.{kind}.{attacker}" : null, kind != null ? "WallHit." + kind : null, "WallHit", "Hit.physical");
                if (key != null && hp < Cracking && shots.ContainsKey(key + ".cracking")) key += ".cracking";
            }
            else if (SimIds.IsUnit(e.Id)) key = First("UnitHit", "Hit.physical");
            else key = First(stoneIds.Contains(e.Id) ? "BuildingHit.stone" : "BuildingHit.wood", "Hit.physical");
            if (key == null) return true;   // no row at all: silent, as before
            var at = new Vector2(e.X, e.Y);
            float vol = Far(at);
            if (vol <= 0.01f) return true;
            if (wall)
            {
                BlowSpot spot = null;
                foreach (var b in blowSpots) if (Vector2.Distance(b.at, at) <= CrowdReach) { spot = b; break; }
                if (spot == null) { spot = new BlowSpot { at = at }; blowSpots.Add(spot); }
                if (now - spot.last > CrowdWindow) spot.count = 0;
                spot.count++; spot.last = now; spot.at = at;
                if (spot.count > 2)
                {
                    if (now - spot.lastCrowd >= CrowdEvery && shots.ContainsKey("WallHit.crowd"))
                    {
                        spot.lastCrowd = now;
                        PlayPanned("WallHit.crowd", vol * Mathf.Min(1f, 0.4f + 0.12f * spot.count), at);
                    }
                    return true;
                }
                for (int i = blowSpots.Count - 1; i >= 0; i--) if (now - blowSpots[i].last > 5f) blowSpots.RemoveAt(i);
            }
            PlayPanned(key, vol, at);
            return true;
        }

        // How loud a far blow is: the usual falloff near the camera, never under FarFloor out to FarReach metres.
        float Far(Vector2 at)
        {
            if (rig == null) return 1f;
            float d = Vector2.Distance(new Vector2(rig.Focus.x, rig.Focus.z), at);
            if (d > FarReach) return 0f;
            return Mathf.Max(Near(at.x, at.y), FarFloor);
        }

        // Play with the voice panned to the side of the camera the sound comes from (clamp(dx / 40, -0.8, 0.8)).
        void PlayPanned(string key, float volume, Vector2 at)
        {
            float pan = 0f;
            var cam = Camera.main;
            if (cam != null && rig != null)
            {
                var right = cam.transform.right; right.y = 0f;
                float dx = Vector3.Dot(new Vector3(at.x - rig.Focus.x, 0f, at.y - rig.Focus.z), right.normalized);
                pan = Mathf.Clamp(dx / 40f, -0.8f, 0.8f);
            }
            nextPan = pan;
            Play(key, volume, at);
            nextPan = 0f;
        }
        float nextPan;

        static int HitDetail(int targetId, int damageKind, int hearthId)
            => targetId == hearthId ? -3 : Hollowtide.Core.Ids.Kind(targetId) == Hollowtide.Core.Ids.KindEnemy ? EnemyHitBase + damageKind : damageKind;

        // For the parade (scene "hitsound"): the key a Hit on this target with this damage kind plays, by the very code a real
        // event takes. TestRow puts a row in under a key with another row's clips when sound's row is not in yet, so the routing
        // is checked before the clips land; it says whether it had to.
        public string HitKey(ISimSource sim, int targetId, string damageKind, int hearthId = 0)
        {
            int k = System.Array.IndexOf(DamageKinds.Names, damageKind);
            return k < 0 ? null : KeyFor(sim, EventTypes.Hit, HitDetail(targetId, k, hearthId));
        }
        public bool TestRow(string key)
        {
            if (shots.ContainsKey(key)) return false;
            foreach (var sh in shots.Values) { shots[key] = new Shot { Clips = sh.Clips, Volume = 0f, Max = 1 }; break; }
            keyCache.Clear();
            return true;
        }   // a wave's detail: the boss's enemy kind plus this
        static string Name(IReadOnlyList<string> list, int i) => i >= 0 && i < list.Count ? list[i] : null;
    }
}
