using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "sinking" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_sinking = Scene("sinking", "maps/abbey", "-", "-", "-", p => p.SinkingScene());

        IEnumerator SinkingScene()
        {
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugHeroGodMode { on = true }, "hero immortal");
            Send(new DebugRevealAll { on = true }, "reveal");
            Send(new DebugSetCoreLevel { level = 3 }, "core");
            Send(new SetSpeed { speed = 2 }, "speed");
            yield return new WaitForSeconds(1f);
            var wg = WorldGame.Current; var hero = wg.Hero; string dir = ShotDir("sinking");
            var home = new Vector2(Cur.HeroX, Cur.HeroY);
            Vector2 ridge = home; float best = 0f;
            for (float dx = -40f; dx <= 40f; dx += 2f) for (float dy = -40f; dy <= 40f; dy += 2f) { float top = WorldGame.RockTopAt(home.x + dx, home.y + dy); if (top > best) { best = top; ridge = home + new Vector2(dx, dy); } }
            Debug.Log($"parade {scene}: ridge {best:0.0} m at ({ridge.x:0}, {ridge.y:0})");
            {
                var chests = new List<string>();
                foreach (var t in hero.Model.GetComponentsInChildren<Transform>(true)) if (t.name.ToLowerInvariant() == "chest") chests.Add(PathOf(t, hero.Model));
                Debug.Log($"parade {scene}: {chests.Count} transforms named chest under his model: {string.Join("; ", chests)} (the check uses the last, as HeroLook does)");
            }
            sinkWatch = true;
            host.StartCoroutine(SinkWatch(dir));

            // The hero's day: walk, chop and carry, mine, shoot, swing.
            Send(new HeroMove { pos = home + new Vector2(6f, 0f) }, "walk");
            yield return new WaitForSeconds(2f);
            if (Nearest("woods", out var wood))
            {
                Send(new HeroGather { nodeId = wood }, "gather wood");
                yield return WaitFor(() => hero.Playing == Clips.Chop2H, 30f);
                yield return WaitFor(() => Cur.HeroStackCountA + Cur.HeroStackCountB > 0 && Cur.HeroState == RenderSnapshot.HeroWalking, 30f);
                yield return new WaitForSeconds(3f);
            }
            string rock = null;
            foreach (var n in ui.State.nodes) if (n.kind != "woods") { rock = n.kind; break; }
            if (rock != null && Nearest(rock, out var stone))
            {
                Send(new HeroGather { nodeId = stone }, "gather " + rock);
                yield return WaitFor(() => hero.Playing == Clips.Chop1H, 60f);
                yield return new WaitForSeconds(2f);
            }
            var at = ui.State.hero.pos;
            Send(new HeroMove { pos = at }, "stop");
            Spawn("runner", at.x + 4f, at.y, 2, 1f);
            yield return WaitFor(() => Cur.HeroState == 5, 15f);
            yield return new WaitForSeconds(2f);
            Send(new HeroToggleWeapon(), "sword");
            Spawn("runner", at.x - 2f, at.y, 2, 1f);
            yield return new WaitForSeconds(3f);
            Send(new HeroToggleWeapon(), "bow");

            var names = runner.Sim.EnemyNames; var flying = runner.Sim.EnemyFlying; int flyers = 0;

            // Every flying kind over the ridge, two at a time, 4 s each.
            for (int k = 0; k < names.Count; k++)
            {
                if (flying == null || k >= flying.Count || !flying[k] || best <= 1f) continue;
                flyers++;
                Spawn(names[k], ridge.x, ridge.y, 2, 1f);
                yield return new WaitForSeconds(4f);
            }
            if (best <= 1f) Debug.Log($"parade {scene}: no ridge within 40 m of the hero, flyers not sent over one");

            // A night of the map's own monsters, 25 s at double speed.
            Send(new DebugSetPhase { phase = "Night" }, "night");
            yield return new WaitForSeconds(25f);
            sinkWatch = false;
            yield return null;

            var heroIn = new List<string>(); var walkIn = new List<string>(); var flyIn = new List<string>(); var deadIn = new List<string>();
            foreach (var kv in sinks)
            {
                var s = kv.Value;
                string line = $"{s.What} {s.Deep:0.00} m into the {s.Under} at ({s.X:0.0}, {s.Y:0.0}){(s.Clip != null ? ", clip " + s.Clip : "")}, {s.Frames} frames ({s.Unrendered} of them not rendered){(s.Picture != null ? $", pictured the first time ({s.FirstDeep:0.00} m{(s.FirstClip != null ? ", clip " + s.FirstClip : "")}): " + s.Picture : "")}";
                Debug.Log($"parade {scene} in: {line}");
                (s.What.StartsWith("hero") ? heroIn : kv.Key.StartsWith("dead ") ? deadIn : s.Under == "rock" || kv.Key.StartsWith("fly ") ? flyIn : walkIn).Add(line);
            }
            Check("dead bodies stay out of the ground and the rock as they fall and lie", sinkFrames > 200 && deadIn.Count == 0, deadIn.Count == 0 ? $"{sinkFrames} frames measured" : string.Join("; ", deadIn));
            bool measured = sinkFrames > 200;
            { var cl = new List<string>(); foreach (var kv in crossbowUnder) cl.Add($"{kv.Key} {kv.Value * 100f:+0;-0} cm"); Debug.Log($"parade {scene}: REPORT, not a check (parked 23 Nov): deepest crossbow under the ground per archer kind (+ is under): {(cl.Count > 0 ? string.Join("; ", cl) : "none seen")}"); }
            Debug.Log($"parade {scene}: {sinkFrames} frames measured by mesh points; {cornersOnly} mesh reads fell back to their 8 corners (not readable); a crowd kind drawn by a texture is measured in its rest pose");
            Check("the hero stays out of the ground (body, tools, the stack touching his back)", measured && heroIn.Count == 0, heroIn.Count == 0 ? $"{sinkFrames} frames measured" : string.Join("; ", heroIn));
            Check("monsters and soldiers stay out of the ground", measured && walkIn.Count == 0, walkIn.Count == 0 ? $"{sinkFrames} frames measured" : string.Join("; ", walkIn));
            Check("flyers stay over the ground and out of the rock", measured && flyers > 0 && flyIn.Count == 0, flyIn.Count == 0 ? $"{flyers} flying kinds over a {best:0.0} m ridge" : string.Join("; ", flyIn));
            if (stackJumpItems != null) Debug.Log($"parade {scene} stack items around the largest move: {stackJumpItems}");
            Check("the stack moves smoothly on his back (no jump between two frames)", chestBone != null && shotLogged > 0 && stackJump <= 0.06f,
                chestBone == null ? "no chest bone found on him" : shotLogged == 0 ? "he never shot while carrying, nothing to follow" : $"largest move of one item between two frames {stackJump:0.000} m{(stackJumpClip != null ? ", clip " + stackJumpClip : "")} (6 cm allowed){(stackJumpWhere != null ? "; " + stackJumpWhere : "")}");
        }

        IEnumerator SinkWatch(string dir)
        {
            var wg = WorldGame.Current; var hero = wg.Hero;
            while (sinkWatch)
            {
                yield return new WaitForEndOfFrame();
                if (!sinkWatch || runner.Speed == 0) continue;   // a paused game draws the same frame (and pictures are being taken)
                sinkFrames++;
                Sink found = null; Vector3 where = default; float distance = 4f; bool isHero = false; foundSlot = -1;
                bodyPoints.Clear();
                // The hero, vertex by vertex: his skinned body as posed now, and each tool as placed now.
                foreach (var r in hero.Model.GetComponentsInChildren<Renderer>(false))
                {
                    if (!r.enabled) continue;
                    string part = PartName(r, hero.Model);
                    if (part == null) continue;
                    float deep = float.MinValue; Vector3 low = default;
                    if (r is SkinnedMeshRenderer skin)
                    {
                        if (skin.sharedMesh == null) continue;
                        baked ??= new Mesh();
                        // 22 Nov (art: the baked points are before the renderer's own scale; placed without it, his body read 1.348 too
                        // big about his feet): the one shared way to read a drawn skinned body back.
                        drawnPlace = EnemyPresence.BakeDrawn(skin, baked);
                        baked.GetVertices(bakedVerts);
                        foreach (var v in bakedVerts) { var w = drawnPlace.MultiplyPoint3x4(v); bodyPoints.Add(w); Deepest(w, ref deep, ref low); }
                    }
                    // 22 Nov (world asked: is his drawn body the size of his bones, or 1.348 times?): during his first chops, one body point
                    // skinned 100% to his chest, from the drawn mesh, read in his chest's own frame in metres. Still while he chops: the
                    // drawn body matches his bones; moving: it does not.
                    if (r is SkinnedMeshRenderer sk && sizeLogs < 12 && hero.Playing != null && hero.Playing.Contains("Chop"))
                    {
                        var chest = FindBone(hero.Model, "chest");
                        if (chestVert < 0 && chest != null)
                        {
                            var bw = sk.sharedMesh.boneWeights; var bones = sk.bones;
                            for (int i = 0; i < bw.Length && chestVert < 0; i++) if (bw[i].weight0 >= 0.999f && bones[bw[i].boneIndex0] == chest) chestVert = i;
                        }
                        if (chestVert >= 0 && chestVert < bakedVerts.Count)
                        {
                            var w = drawnPlace.MultiplyPoint3x4(bakedVerts[chestVert]);
                            var local = Quaternion.Inverse(chest.rotation) * (w - chest.position);
                            Debug.Log($"parade {scene} size check: frame {sinkFrames}, {hero.Playing}{ClipTime(hero.Model)}, body point {chestVert} (100% chest) in his chest's frame ({local.x:0.000}, {local.y:0.000}, {local.z:0.000}) m, chest lossy scale {chest.lossyScale.x:0.000}");
                            sizeLogs++;
                        }
                    }
                    else if (r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null)
                    {
                        if (!toolVerts.TryGetValue(mf.sharedMesh, out var vs)) toolVerts[mf.sharedMesh] = vs = mf.sharedMesh.isReadable ? mf.sharedMesh.vertices : null;
                        var m = r.localToWorldMatrix;
                        if (vs != null) foreach (var v in vs) Deepest(m.MultiplyPoint3x4(v), ref deep, ref low);
                        else { var b = mf.sharedMesh.bounds; for (int c = 0; c < 8; c++) Deepest(m.MultiplyPoint3x4(new Vector3((c & 1) == 0 ? b.min.x : b.max.x, (c & 2) == 0 ? b.min.y : b.max.y, (c & 4) == 0 ? b.min.z : b.max.z)), ref deep, ref low); }
                    }
                    if (deep > 0.05f) { var s = Note("hero " + part, "hero " + part, "ground", deep, low, hero.Playing); if (s != null) { found = s; where = low; isHero = true; } }
                }
                // 22 Nov (world: is a held tool drawn in his drawn hand?): during his first bow shots, the crossbow's hand holder against
                // the nearest drawn body point.
                if (handLogs < 6 && hero.Playing == "2H_Ranged_Shoot" && bodyPoints.Count > 0)
                    foreach (var r in hero.Model.GetComponentsInChildren<Renderer>(false))
                    {
                        string part = PartName(r, hero.Model);
                        if (part == null || part == "body" || !part.Contains("Crossbow")) continue;
                        Transform holder = r.transform.parent; while (holder != null && !holder.name.ToLowerInvariant().Contains("hand")) holder = holder.parent;
                        if (holder == null) break;
                        float near = float.MaxValue; foreach (var q in bodyPoints) near = Mathf.Min(near, (q - holder.position).magnitude);
                        Debug.Log($"parade {scene} hand check: frame {sinkFrames}, {part} held by {holder.name}, nearest drawn body point {near:0.000} m from it");
                        handLogs++; break;
                    }
                // The stack on his back (21 Nov, design: the logs touch his back, not sink into it or float), from each log's real mesh
                // points (HeroLook.StackParts, 61fef3da): its points against the ground, and his body as posed now against the log's
                // own shape (Solid): a body point inside it is the stack sinking into him (2 cm allowed), and the nearest body point
                // more than 3 cm from every log is the stack floating off him.
                hero.StackParts(stackMeshes);
                if (stackMeshes.Count > 0 && bodyPoints.Count > 0)
                {
                    float deep = float.MinValue; Vector3 low = default, nearAt = default; float inside = 0f, gap = float.MaxValue; string inItem = null; Vector3 inCenter = default;
                    foreach (var (place, mesh) in stackMeshes)
                    {
                        PointsOf(mesh, place, partPoints);
                        foreach (var q in partPoints) Deepest(q, ref deep, ref low);
                        var solid = Solid.Of(mesh, place, partPoints);
                        foreach (var p in bodyPoints)
                        {
                            float d = solid.Depth(p);   // above 0 inside, below 0 the gap outside
                            if (d > inside) { inside = d; nearAt = p; inItem = mesh.name + (mesh.isReadable ? " (read by its vertices)" : " (read by its box corners)"); inCenter = place.MultiplyPoint3x4(mesh.bounds.center); }
                            if (-d < gap) { gap = Mathf.Max(0f, -d); if (inside == 0f) nearAt = p; }
                        }
                    }
                    Sink n = null, m = null;
                    if (deep > 0.05f) n = Note("hero stack ground", "hero stack", "ground", deep, low, hero.Playing);
                    // Which part of him it is (the bone nearest the body point): an elbow drawn back through the logs is not his back.
                    string part = hero.Playing + ClipTime(hero.Model) + ", near his " + NearestBone(hero.Model, nearAt);
                    // For world (21 Nov): the contact and the item it is in, in his chest's frame, and the item's mesh (wood or stone).
                    var chestNow = chestBone ??= FindBone(hero.Model, "chest");
                    if (inItem != null && chestNow != null)
                        part += $", contact {chestNow.InverseTransformPoint(nearAt)} from his chest, in item {inItem} whose middle is {chestNow.InverseTransformPoint(inCenter)} from his chest";
                    if (inside > 0.02f) m = Note("hero stack in", "hero stack", "his back", inside, nearAt, part);
                    else if (gap > 0.03f) m = Note("hero stack off", "hero stack", "air off his back", gap, nearAt, part);
                    n ??= m;
                    if (n != null && found == null) { found = n; where = nearAt; isHero = true; }
                }
                // The stack moves smoothly on his back (21 Nov, art on f1d8db92: in the bow shot the stone column steps back and comes
                // back, with no jump or flicker): each item's middle is followed in his chest bone's frame, and a move of more than 6 cm
                // between two drawn frames with the same items on his back is a jump. During the first bow shot carried, each frame says
                // how far the farthest item stands behind his chest.
                if (stackMeshes.Count > 0 && (chestBone ??= FindBone(hero.Model, "chest")) != null)
                {
                    stackNow.Clear();
                    foreach (var (place, mesh) in stackMeshes) stackNow.Add(chestBone.InverseTransformPoint(place.MultiplyPoint3x4(mesh.bounds.center)));
                    // Each item against the nearest item of the frame before (the hook's order is not the same every frame: paired by
                    // position in the list, the first run read a 1.56 m "jump" that was two items trading places).
                    if (stackPrevFrame == sinkFrames - 1 && stackPrev.Count == stackNow.Count)
                        foreach (var a in stackNow)
                        {
                            float jump = float.MaxValue; Vector3 from = default;
                            foreach (var b in stackPrev) { float d = chestBone.TransformVector(a - b).magnitude; if (d < jump) { jump = d; from = b; } }
                            if (jump > stackJump)
                            {
                                stackJump = jump; stackJumpClip = hero.Playing;
                                // Where, in the world and from his chest, so the cause shows: an item drawn somewhere wrong for one frame,
                                // or his chest snapping (the item steady in the world while his chest turned).
                                stackJumpWhere = $"frame {sinkFrames} (rendered {UnityEngine.Rendering.OnDemandRendering.willCurrentFrameRender}), {stackNow.Count} items, the item now at {chestBone.TransformPoint(a)} (from his chest {a}), nearest the frame before at {chestBone.TransformPoint(from)} (from his chest {from}), his chest at {chestBone.position}";
                                // Every item of both frames, in the world, so the whole column's move shows (21 Nov: four fixes of its
                                // turn left the same 1.4 m move, so the cause is elsewhere).
                                var was = new List<string>(); foreach (var b in stackPrev) was.Add(Short(chestBone.TransformPoint(b)));
                                var now = new List<string>(); foreach (var b in stackNow) now.Add(Short(chestBone.TransformPoint(b)));
                                stackJumpItems = $"the frame before: {string.Join(" ", was)}; this frame: {string.Join(" ", now)}";
                            }
                        }
                    if (hero.Playing == "2H_Ranged_Shoot" && shotLogged < 2)
                    {
                        float behind = 0f; var face = hero.Root.forward;
                        foreach (var (place, mesh) in stackMeshes) behind = Mathf.Max(behind, Vector3.Dot(chestBone.position - place.MultiplyPoint3x4(mesh.bounds.center), face));
                        Debug.Log($"parade {scene} stack in the bow shot: frame {sinkFrames}, farthest item {behind:0.000} m behind his chest");
                        shotLogged = 1;
                    }
                    else if (shotLogged == 1) shotLogged = 2;   // one shot only
                    (stackPrev, stackNow) = (stackNow, stackPrev); stackPrevFrame = sinkFrames;
                }
                // Dead bodies as they fall and lie, every drawer, by their real mesh points (EnemyPresence.DeadBodies, 61fef3da): the
                // deepest point under the ground (8 cm allowed), and the lowest point out of the drawn rock.
                // A body going away sinks into the ground on purpose (the toon look cannot fade it): each drawer leaves those out (b3e46b11).
                // The baked meshes are reused by the next hook call, so each list is read before the next is asked for.
                EnemyPresence.DeadBodies(deadMeshes, leaveOutSinking: true);
                foreach (var (kind, mesh, place) in deadMeshes)
                {
                    PointsOf(mesh, place, partPoints);
                    var n = MeshFinding("dead " + kind, "dead " + kind, partPoints, 0.08f, true, out var at);
                    if (n != null && found == null) { found = n; where = at; }
                }
                // Live monsters by their real mesh points, every drawer (EnemyPresence.EnemyParts, 61fef3da): walkers 8 cm under the
                // ground allowed (a foot's sole on a slope), flyers 5 cm, and flyers out of the drawn rock. A crowd kind drawn by a
                // texture (VAT) gives its rest pose, not its animated one: said in the scene's log line.
                var c0 = Cur; var e = c0.Enemies; var names = runner.Sim.EnemyNames; var flying = runner.Sim.EnemyFlying;
                for (int s = 0; s < e.High; s++)
                {
                    if (!e.Alive[s] || e.Kind[s] < 0 || e.Kind[s] >= names.Count) continue;
                    string kind = names[e.Kind[s]];
                    bool flies = flying != null && e.Kind[s] < flying.Count && flying[e.Kind[s]];
                    EnemyPresence.EnemyParts(s, liveMeshes);
                    if (liveMeshes.Count == 0) continue;   // not drawn this frame (off view or in fog)
                    enemyPoints.Clear();
                    // 23 Nov, parked by him ("Forget about this because we're wasting a lot of time on that. Just park it for now."): an
                    // archer's crossbow under the ground is reported, not failed. Measured that day: only the crossbow goes under (red archer
                    // 13 cm live, blue 9 cm, the same share as their sizes, so it is sized with the body; legs at 0). The crossbow pose (its
                    // stand clip and the 40 degree reload tilt) puts it below the feet; the blue's readings came from the crowd's BAKED body
                    // (one unnamed mesh), which a live body fix does not reach. A tried fix is set aside in tmp/crossbow-baked-lift.patch;
                    // the scene archerground measures live and baked side by side. A crossbow holder drawn as one baked mesh cannot have its
                    // crossbow told apart, so its whole body is reported too.
                    bool holdsCrossbow = !flies && LookTable.MotionOf(kind).Crossbow;
                    bool oneBaked = holdsCrossbow && EnemyPresence.PartNames.Count == 0;
                    for (int pi = 0; pi < liveMeshes.Count; pi++)
                    {
                        var (mesh, place) = liveMeshes[pi];
                        PointsOf(mesh, place, partPoints);
                        bool crossbowPart = oneBaked || (holdsCrossbow && pi < EnemyPresence.PartNames.Count && EnemyPresence.PartNames[pi].ToLowerInvariant().Contains("crossbow"));
                        if (!crossbowPart) { enemyPoints.AddRange(partPoints); continue; }
                        foreach (var q in partPoints) { float d = Ground.At(q.x, q.z) - q.y; if (!crossbowUnder.TryGetValue(kind, out var was) || d > was) crossbowUnder[kind] = d; }
                    }
                    if (enemyPoints.Count == 0) continue;
                    var n = MeshFinding((flies ? "fly " : "walk ") + kind, kind, enemyPoints, flies ? 0.05f : 0.08f, flies, out var at);
                    if (n != null && found == null) { found = n; where = at; foundSlot = s; }
                }
                // Soldiers: the bottom of their drawn body box.
                var u = c0.Units; var unames = runner.Sim.UnitNames;
                for (int s = 0; s < u.High; s++)
                {
                    if (!u.Alive[s]) continue;
                    var box = BodyPicks.UnitBox(s);
                    if (!box.HasValue) continue;
                    var b = box.Value; string kind = u.Kind[s] >= 0 && u.Kind[s] < unames.Count ? unames[u.Kind[s]] : "soldier";
                    float under = UnderBox(b);
                    if (under <= 0.35f) continue;
                    var bottom = new Vector3(b.center.x, b.min.y, b.center.z);
                    var n = Note("unit " + kind, kind, "ground", under, bottom, null);
                    if (n != null && found == null) { found = n; where = bottom; distance = 6f; }
                }
                // The first time a thing goes in: pictured from four sides, the game paused and his pose held while they are taken.
                if (found != null && found.Picture == null && sinkPictures < 8)
                {
                    sinkPictures++;
                    string name = $"{sinkPictures}-{found.What.Replace(' ', '-')}";
                    found.Picture = name + "-*.png";
                    if (isHero) hero.Freeze();
                    // Close and level with the contact, so the sink itself shows (design, 21 Nov: from 8 m up nothing could be judged).
                    // The stack against his back: 1.2 m, level, around his facing (right and left are square to his back). Anything
                    // against the ground: 2.5 m from the deepest point, 3 degrees down, from the four compass sides (at least one of them
                    // is clear of the slope).
                    // 22 Nov (a bat 5 cm under for one frame, twice at one spot, and its pictures showed open ground): whether the monster
                    // is still alive and drawn when its pictures are taken (a monster dying in that frame is gone from them).
                    if (foundSlot >= 0)
                    {
                        EnemyPresence.EnemyParts(foundSlot, liveMeshes);
                        Debug.Log($"parade {scene} picture of {found.What}: slot {foundSlot} alive {Cur.Enemies.Alive[foundSlot]}, {liveMeshes.Count} parts drawn at the picture");
                        // 23 Nov (the blue archer 9 cm under, cause not found by reading): each part's lowest point against the ground under it.
                        var lows = new List<string>(); var vs = new List<Vector3>();
                        for (int i = 0; i < liveMeshes.Count; i++)
                        {
                            var (pm, pl) = liveMeshes[i];
                            if (pm == null || !pm.isReadable) continue;
                            pm.GetVertices(vs); float under = float.MinValue; Vector3 at = default;
                            foreach (var v in vs) { var w = pl.MultiplyPoint3x4(v); float d = Ground.At(w.x, w.z) - w.y; if (d > under) { under = d; at = w; } }
                            string pn = i < EnemyPresence.PartNames.Count ? EnemyPresence.PartNames[i] : "?";
                            lows.Add($"{pn} {under * 100f:+0;-0} cm at height {at.y:0.00}");
                        }
                        Debug.Log($"parade {scene} parts of {found.What}, how far each reaches under the ground (+ is under): {string.Join("; ", lows)}");
                        foundSlot = -1;
                    }
                    bool back = found.Under == "his back" || found.Under == "air off his back";
                    if (back) yield return PhotoAround(dir, name, where, 1.2f, 0f, hero.Yaw);
                    else yield return PhotoAround(dir, name, where + Vector3.up * 0.1f, 2.5f, 3f);
                    if (isHero) hero.Unfreeze();
                    // The frames on either side of a picture are not two frames of play (he was frozen and the game paused between
                    // them): the stack's frame to frame move starts again after it.
                    stackPrevFrame = -10;
                }
            }
        }

        static string PathOf(Transform t, Transform root) { var s = t.name; for (var p = t.parent; p != null && p != root; p = p.parent) s = p.name + "/" + s; return s; }
    }
}
