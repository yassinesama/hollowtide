using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hollowtide.World
{
    // Small shared helpers for every renderer: materials, positions, models, primitive meshes, and the
    // camera's patch of ground for culling.
    public static class WorldKit
    {
        // 18 Nov (Yassine: paused with Space, the belts still moved): the clock of things drawn by the game's state. GameDt is this
        // frame's real seconds times the game's speed, 0 while paused; GameTime adds them up. Set once a frame by WorldGame.
        public static float GameDt, GameTime;

        // A kind's name from its number in this run's list of names; null when the list does not hold it.
        public static string KindName(IReadOnlyList<string> names, int kind) => kind >= 0 && kind < names.Count ? names[kind] : null;

        // Where a mover is drawn between two ticks: its place and facing eased from the last snapshot to this one while the slot
        // holds the same body, else as this snapshot says (a new body does not slide in from the last one's place).
        public static void Between(Hollowtide.Bridge.Movers p, Hollowtide.Bridge.Movers c, int slot, float alpha, out float x, out float y, out float face)
        {
            x = c.X[slot]; y = c.Y[slot]; face = c.Facing[slot];
            if (slot < p.High && p.Alive[slot] && p.Generation[slot] == c.Generation[slot])
            {
                x = Mathf.Lerp(p.X[slot], x, alpha);
                y = Mathf.Lerp(p.Y[slot], y, alpha);
                face = Mathf.LerpAngle(p.Facing[slot], face, alpha);
            }
        }

        static Shader toon, flat;
        static readonly Dictionary<PrimitiveType, Mesh> prims = new Dictionary<PrimitiveType, Mesh>();

        // Sim metres (x east, y north) to Unity (x, height, z).
        // Map point to world point, standing on the ground there (a plateau's top is 2 m up).
        public static Vector3 ToWorld(float x, float y, float h = 0f) => new Vector3(x, h + Ground.At(x, y), y);

        // 19 Nov (Yassine: "the ghost of belt in the slopes are wrong and look at the build"): one placement for a tile-sized piece on the
        // ground, shared by the placed belt pieces and ui's ghost (Ghost.GroundTile): at the ground under its middle, tilted to the ground's
        // slope across the tile (measured from its own edges), so on a ramp each piece lies on the slope and the next one joins it end to end.
        public static Quaternion GroundTilt(float x, float y, float half)
        {
            float e = half * 0.98f;
            float gx = (Ground.At(x + e, y) - Ground.At(x - e, y)) / (2f * e), gz = (Ground.At(x, y + e) - Ground.At(x, y - e)) / (2f * e);
            if (Mathf.Abs(gx) < 1e-4f && Mathf.Abs(gz) < 1e-4f) return Quaternion.identity;
            return Quaternion.FromToRotation(Vector3.up, new Vector3(-gx, 1f, -gz).normalized);
        }
        public static Matrix4x4 GroundTile(Vector2 at, float yawDegrees, Vector3 scale, float lift = 0f) => GroundTile(Ground.At, at, yawDegrees, scale, lift);

        // 19 Nov (beltramp: pieces jumped 15 cm where a ramp meets flat ground, the middle's height not the ends'): the piece is set by the
        // ground at its own two ends along its way (and across it), its middle halfway between, so two pieces that meet share the same
        // end point and height.
        // 20 Nov (Yassine: "fix so it works in whatever slopes"; up the long abbey ramp each join stepped 18 cm): the piece was TURNED
        // onto the slope but kept its length, so it covered a tile along the slope, short of a tile on the ground, and its ends rose by
        // the sine of the slope where the ground rises by the tangent: a step of a tile times (tan - sin) at every join, worse the steeper.
        // Now its axes ARE the ground's two chords: along its way, one tile on the ground and the ground's rise over it; across, the same.
        // A point a tile ahead on the ground lands on the ground there, at any grade, so neighbours share their ends exactly.
        // heightAt is the ground (Ground.At, the rules' MapView.HeightAt); the beltramp scene passes a made up slope to test any grade.
        // 20 Nov (Yassine: the selection square on a slope "doesn't fit the building"): the slope is measured at the piece's OWN ends,
        // halfAlong and halfAcross metres from its middle (a belt piece: half a tile, the default; ui's bars and outlines: half their
        // size), so a 3 m side of a square has its corners on the ground, not a chord measured over the one tile round its middle.
        // 22 Nov (belt-edge, his shot: a belt beside raised ground hung tipped and dark over the step): the ground is measured just inside
        // the piece's own edges (Inside of the way to each), then the slope carried out to the edges. A point exactly on a cell's edge is
        // the NEXT cell's ground, so a piece at the foot of a step on its north or east side took the step's height for one edge; on a
        // ramp the ground is straight inside a cell, so the ends land where they did and neighbours still meet.
        const float Inside = 0.98f;
        public static Matrix4x4 GroundTile(System.Func<float, float, float> heightAt, Vector2 at, float yawDegrees, Vector3 scale, float lift = 0f, float halfAlong = 0f, float halfAcross = 0f)
        {
            float tileHalf = Hollowtide.Bridge.RenderSnapshot.TileSize * 0.5f;
            float h = (halfAlong > 0.01f ? halfAlong : tileHalf) * Inside, w = (halfAcross > 0.01f ? halfAcross : tileHalf) * Inside;
            var yaw = Quaternion.Euler(0f, yawDegrees, 0f);
            var f = yaw * Vector3.forward; var r = yaw * Vector3.right;
            float f0 = heightAt(at.x - f.x * h, at.y - f.z * h), f1 = heightAt(at.x + f.x * h, at.y + f.z * h);
            float r0 = heightAt(at.x - r.x * w, at.y - r.z * w), r1 = heightAt(at.x + r.x * w, at.y + r.z * w);
            var along = new Vector3(f.x, (f1 - f0) / (2f * h), f.z);    // one metre on the ground ahead, with the ground's rise over it
            var across = new Vector3(r.x, (r1 - r0) / (2f * w), r.z);
            var up = Vector3.Cross(along, across).normalized;
            // The middle halfway between the ends of the LONGER way, so those ends lie on the ground exactly (a belt piece is square: its
            // way along, so neighbours meet). 20 Nov (ghostslope, a 3.4 m side up a 1 in 1 slope: a corner 85 cm off): the middle came from
            // the short way, the ground under the middle, not halfway between the long way's two ends.
            var mid = new Vector3(at.x, h >= w ? (f0 + f1) * 0.5f : (r0 + r1) * 0.5f, at.y);
            var m = Matrix4x4.identity;
            m.SetColumn(0, across * scale.x); m.SetColumn(1, up * scale.y); m.SetColumn(2, along * scale.z);
            m.SetColumn(3, new Vector4(mid.x + up.x * lift, mid.y + up.y * lift, mid.z + up.z * lift, 1f));
            return m;
        }

        // ui's ghost pieces (Ghost.GroundTile): a unit cube of this size lying on the ground. A long thin piece is ui's line from one point
        // to another with its width added past each end to close a corner (Ghost.Bar), so along its length the slope is measured at the
        // line's ends (its length less its width), across it at its own half; a square piece at its own half both ways. 20 Nov
        // (ghostslope: a corner 4.6 cm off on a 1 in 1 slope, measured at the bar's tips past the corner).
        public static Matrix4x4 GhostTile(System.Func<float, float, float> heightAt, Vector2 at, float yawDegrees, Vector3 size, float lift)
        {
            float Half(float way, float other) => way > other ? Mathf.Max(way - other, other) * 0.5f : way * 0.5f;
            return GroundTile(heightAt, at, yawDegrees, size, lift, Half(size.z, size.x), Half(size.x, size.z));
        }

        // Sim facing in degrees (0 east, counter clockwise) to a Unity rotation for a model facing +Z.
        public static Quaternion Facing(float degrees) => Quaternion.Euler(0f, 90f - degrees, 0f);

        public static Material Toon(Color c, Texture tex = null, float outline = 4f, Color glow = default)
        {
            if (toon == null) toon = Resources.Load<Shader>("World/WorldToon");
            var m = new Material(toon) { enableInstancing = true };
            if (tex != null) m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_OutlineWidth", outline);
            m.SetColor("_EmissionColor", glow);
            return m;
        }

        // One toon material per look, shared by every model that asks for the same colour, picture and outline (14 Nov, batching
        // step 2: each building made its own copies, 350 toon materials on his day 5, so no two buildings could be drawn together).
        // Never change a shared material's settings: take Toon for a material of your own.
        static readonly Dictionary<(Color, Texture, float, Color), Material> sharedToons = new Dictionary<(Color, Texture, float, Color), Material>();
        public static Material SharedToon(Color c, Texture tex = null, float outline = 4f, Color glow = default)
        {
            var key = (c, tex, outline, glow);
            if (sharedToons.TryGetValue(key, out var m) && m != null) return m;
            m = Toon(c, tex, outline, glow);
            sharedToons[key] = m;
            return m;
        }

        // Terrain (ground, plateaus, cliffs, ramps) marks the screen where it is drawn, so a body it hides is drawn again as a
        // flat silhouette (11 Nov, the hero lost at the foot of a 6 m rim).
        public static Material Terrain(Material m) { if (m != null && m.HasProperty("_StencilRef")) m.SetFloat("_StencilRef", 1f); return m; }

        // A flat mark drawn over everything, so a cliff never hides it (the hero's ring, 11 Nov).
        public static Material OverTerrain(Material m) { if (m != null && m.HasProperty("_ZTest")) m.SetFloat("_ZTest", 8f); return m; }

        static Shader silhouette;
        // A flat colour drawn only where terrain hides the body (hero gold, units blue, enemies red).
        public static Material Silhouette(Color c)
        {
            if (silhouette == null) silhouette = Resources.Load<Shader>("World/WorldSilhouette");
            var m = new Material(silhouette) { enableInstancing = true };
            m.SetColor("_BaseColor", c);
            return m;
        }
        // The hero's and our units' silhouette (11 Nov evening): drawn right after the ground (queue 2001) and before their bodies
        // (BodyQueue), so only terrain can light it. Drawn after the body, it also lit where the body hid its own parts (thin
        // gold lines on the hero's face). Enemies keep the shader's own queue.
        public const int BodyQueue = 2002;
        public static Material SilhouetteFirst(Color c) { var m = Silhouette(c); m.renderQueue = 2001; return m; }
        public static readonly Color HeroSeen = new Color(1f, 0.78f, 0.2f, 0.8f), UnitSeen = new Color(0.3f, 0.55f, 1f, 0.75f), EnemySeen = new Color(1f, 0.22f, 0.18f, 0.75f);

        // A body that moves (enemies, units, the hero, bosses) keeps its colours in winter: no snow on its top faces.
        // The same bodies wear a cool rim light, stronger at night, so they pop against the ground (11 Nov).
        // A body in winter (13 Nov, Yassine: "snow residuals" on units too): snow as patches on its up faces (shoulders, head),
        // placed in its own space so they ride with it, plus the cool rim light. Glows, shots and weapons keep NoSnow.
        public static Material BodySnow(Material m)
        {
            if (m != null && m.HasProperty("_NoSnow")) m.SetFloat("_NoSnow", 0f);
            if (m != null && m.HasProperty("_SnowPatch")) m.SetFloat("_SnowPatch", 2f);
            if (m != null && m.HasProperty("_Rim")) m.SetFloat("_Rim", 1f);
            return m;
        }

        // A built thing in winter (buildings, walls): its materials copied once with snow as patches placed in world space, so
        // the ground, trees and rocks that share a material keep their full snow. Copies are kept by the original.
        static readonly System.Collections.Generic.Dictionary<Material, Material> patched = new System.Collections.Generic.Dictionary<Material, Material>();
        static readonly System.Collections.Generic.HashSet<Material> patchCopies = new System.Collections.Generic.HashSet<Material>();
        public static void SnowPatches(GameObject go)
        {
            if (go == null) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null || patchCopies.Contains(m) || !m.HasProperty("_SnowPatch") || m.GetFloat("_NoSnow") >= 1f) continue;
                    if (!patched.TryGetValue(m, out var copy))
                    {
                        copy = new Material(m) { name = m.name + " (snow patches)" };
                        copy.SetFloat("_SnowPatch", 1f);
                        patched[m] = copy; patchCopies.Add(copy);
                    }
                    mats[i] = copy; changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        public static Material NoSnow(Material m)
        {
            if (m != null && m.HasProperty("_NoSnow")) m.SetFloat("_NoSnow", 1f);
            if (m != null && m.HasProperty("_Rim")) m.SetFloat("_Rim", 1f);
            return m;
        }

        public static Material Flat(Color c)
        {
            if (flat == null) flat = Resources.Load<Shader>("World/WorldFlat");
            var m = new Material(flat) { enableInstancing = true };
            m.SetColor("_BaseColor", c);
            return m;
        }

        public static Mesh Primitive(PrimitiveType t)
        {
            if (prims.TryGetValue(t, out var m)) return m;
            // Unity's built in meshes, without making a primitive object (that would add a physics
            // collider, and the physics module is not in the build: the sim does all collision).
            m = Resources.GetBuiltinResource<Mesh>(t + ".fbx");
            prims[t] = m;
            return m;
        }

        public static GameObject Box(Transform parent, Vector3 pos, Quaternion rot, Vector3 size, Material m, PrimitiveType shape = PrimitiveType.Cube)
        {
            var go = new GameObject(shape.ToString());
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = Primitive(shape);
            go.AddComponent<MeshRenderer>().sharedMaterial = m;
            return go;
        }

        // Instantiates a model from Resources, retextured with the toon look, scaled so its ground
        // footprint is "footprint" metres (or its height when byHeight), sitting on the parent's origin.
        // shared: the material is SharedToon's (buildings and walls, batched); never on a model whose material is changed later (season tints, queues).
        // skipUnder: renderers below a node whose name starts with it are left out of the measure and the grounding (21 Nov,
        // the hero's bigger weapons in "handslot" nodes would otherwise make the box taller and draw his body smaller).
        public static GameObject Model(Transform parent, string path, Texture tex, Color tint, float size, bool byHeight = false, float outline = 3f, bool shared = false, string skipUnder = null)
        {
            // shift-content's picked art first (by file name), then anything in a Resources folder.
            // Last, the proof scene's full hexagon set (Resources/HexFull), where the proof's tower lives.
            string file = path.Substring(path.LastIndexOf('/') + 1);
            var prefab = ArtTable.Model(file) ?? Resources.Load<GameObject>(path) ?? Resources.Load<GameObject>("HexFull/" + file);
            if (prefab == null) { Debug.LogWarning("missing model " + path); return new GameObject("missing " + path); }
            var go = Object.Instantiate(prefab, parent, false);
            var mat = shared ? SharedToon(tint, tex, outline) : Toon(tint, tex, outline);
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
            }
            var b = Bounds(go.transform, skipUnder);
            float measure = byHeight ? b.size.y : Mathf.Max(b.size.x, b.size.z);
            if (measure > 0.0001f) go.transform.localScale *= size / measure;
            b = Bounds(go.transform, skipUnder);
            var p = parent != null ? parent.position : Vector3.zero;
            go.transform.position += new Vector3(p.x - b.center.x, p.y - b.min.y, p.z - b.center.z);
            return go;
        }

        // Rules 101 (night repair): the one mending hammer, for buildings and walls alike. It turns on a pivot at the end of its handle,
        // head along +Z; MendTap lifts and drops it about twice a second, things side by side out of step.
        static Material hammerHead, hammerHandle;
        public static Transform MendHammer(Transform parent)
        {
            hammerHead ??= Toon(new Color(0.3f, 0.3f, 0.33f), null, 0f);
            hammerHandle ??= Toon(new Color(0.55f, 0.38f, 0.2f), null, 0f);
            var pivot = new GameObject("mend-hammer").transform;
            pivot.SetParent(parent, false);
            Box(pivot, pivot.position + new Vector3(0f, 0f, 0.2f), Quaternion.identity, new Vector3(0.06f, 0.06f, 0.4f), hammerHandle);
            Box(pivot, pivot.position + new Vector3(0f, 0f, 0.4f), Quaternion.identity, new Vector3(0.12f, 0.22f, 0.12f), hammerHead);
            return pivot;
        }

        public static void MendTap(Transform hammer, int id, float rest = 0f)
        {
            if (hammer == null) return;
            float t = Mathf.Repeat(Time.time * 2.2f + (id & 7) * 0.13f, 1f);
            float lift = t < 0.7f ? t / 0.7f : 1f - (t - 0.7f) / 0.3f;
            hammer.rotation = Quaternion.Euler(rest - 55f * lift, 0f, 0f);
        }

        public static Bounds Bounds(Transform t, string skipUnder = null)
        {
            Bounds? b = null;
            foreach (var r in t.GetComponentsInChildren<Renderer>())
            {
                if (skipUnder != null && Under(r.transform, t, skipUnder)) continue;
                if (b == null) b = r.bounds; else { var e = b.Value; e.Encapsulate(r.bounds); b = e; }
            }
            return b ?? new Bounds(t.position, Vector3.zero);
        }

        // True when "from" or a node above it, up to "top" (not included), has a name starting with "prefix".
        static bool Under(Transform from, Transform top, string prefix)
        {
            for (var p = from; p != null && p != top; p = p.parent) if (p.name.StartsWith(prefix)) return true;
            return false;
        }

        // The ground point under a screen ray, plateaus and ramps included (11 Nov: on the valley's high ground every
        // click hit the flat plane at height 0 instead, metres past what the player pointed at, so "No trees in reach").
        // Walks the ray from where it crosses the plateau height down to where it crosses 0, in 0.25 m steps, and stops
        // at the first point under the ground (Ground.At), then halves the last step a few times. Null when the ray
        // never comes down.
        const float SteepestRise = 2f, FaceMargin = 0.05f;   // the steepest ramp the rules allow (2 up for 1 along), and the slack for a rounded height
        public static Vector2? PickGround(Ray ray)
        {
            if (ray.direction.y > -1e-4f) return null;
            float top = Ground.PlateauHeight + 0.5f;
            float t0 = Mathf.Max(0f, (ray.origin.y - top) / -ray.direction.y), t1 = ray.origin.y / -ray.direction.y;
            if (t1 <= 0f) return null;
            float step = 0.25f / Mathf.Max(0.05f, new Vector2(ray.direction.x, ray.direction.z).magnitude + -ray.direction.y);
            float prev = t0;
            for (float t = t0; t <= t1 + step; t += step)
            {
                var p = ray.GetPoint(Mathf.Min(t, t1));
                if (p.y <= Ground.At(p.x, p.z))
                {
                    float lo = prev, hi = Mathf.Min(t, t1);
                    for (int k = 0; k < 8; k++)
                    {
                        float mid = (lo + hi) * 0.5f; var q = ray.GetPoint(mid);
                        if (q.y <= Ground.At(q.x, q.z)) hi = mid; else lo = mid;
                    }
                    var hit = ray.GetPoint(hi);
                    // 26 Nov (shot-gate-drag, his wall left a hole from some camera angles): a ray that comes down onto a cliff FACE
                    // first goes under the ground on the raised side, so the pick landed on the top tile or, from another angle,
                    // on the tile at the foot. Now the face always gives the foot: when the ground just beyond the pick is a step
                    // above the ground just before it (no ramp rises more than SteepestRise metres per metre), the point just
                    // before is returned, the low cell next to the rock, the same from every angle.
                    var before = ray.GetPoint(lo);
                    float rise = Ground.At(hit.x, hit.z) - Ground.At(before.x, before.z);
                    float apart = new Vector2(hit.x - before.x, hit.z - before.z).magnitude;
                    if (rise > apart * SteepestRise + FaceMargin) return new Vector2(before.x, before.z);
                    return new Vector2(hit.x, hit.z);
                }
                prev = t;
            }
            var flat = ray.GetPoint(t1);
            return new Vector2(flat.x, flat.z);
        }

        // The rectangle of ground (x and z) the camera sees, a little enlarged, for culling.
        // Proof pictures (20 Nov, his rampcheck picture had a tree in front of the hero): while a proof scene runs, trees and props
        // standing between the camera and what it looks at are left out of the frame. Set by Parade; never in his game.
        public static bool ClearView;
        public static Vector3 ViewTarget;
        // Does something standing at (x, z), about `radius` wide and `height` tall, stand between the camera and ViewTarget?
        public static bool BlocksView(Camera cam, float x, float z, float radius, float height)
        {
            if (!ClearView || cam == null) return false;
            var eye = cam.transform.position; var to = ViewTarget - eye;
            float len = to.magnitude; if (len < 0.01f) return false;
            var dir = to / len;
            var p = new Vector3(x, Ground.At(x, z) + height * 0.5f, z);
            float along = Vector3.Dot(p - eye, dir);
            if (along <= 0f || along >= len - 1.5f) return false;   // behind the camera, or at or beyond the subject
            return Vector3.Distance(eye + dir * along, p) < radius + height * 0.5f;
        }

        public static Rect GroundRect(Camera cam, float margin = 4f)
        {
            if (cam == null) return new Rect(-1e6f, -1e6f, 2e6f, 2e6f);
            float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
            var ground = new Plane(Vector3.up, Vector3.zero);
            for (int i = 0; i < 4; i++)
            {
                var ray = cam.ViewportPointToRay(new Vector3(i % 2, i / 2, 0));
                Vector3 p = ground.Raycast(ray, out var d) && d < 400f ? ray.GetPoint(d) : ray.GetPoint(400f);
                minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z);
            }
            return new Rect(minX - margin, minZ - margin, maxX - minX + 2 * margin, maxZ - minZ + 2 * margin);
        }
    }

    // Collects matrices for one mesh and material and draws them in batches of 1023, the most one
    // instanced call can take. Reused every frame, nothing allocated after the first frames.
    public sealed class InstancedBatch
    {
        public Mesh Mesh;
        public Material Material;
        // A body of several materials (a skeleton's glow eyes, 12 Nov): submesh i + 1 draws with Subs[i].
        public Material[] Subs;
        public bool Shadows;
        readonly List<Matrix4x4[]> chunks = new List<Matrix4x4[]>();
        int count;

        public InstancedBatch(Mesh mesh, Material material, bool shadows) { Mesh = mesh; Material = material; Shadows = shadows; }

        public void Clear() => count = 0;

        public void Add(in Matrix4x4 m)
        {
            int c = count / 1023, i = count % 1023;
            if (c == chunks.Count) chunks.Add(new Matrix4x4[1023]);
            chunks[c][i] = m;
            count++;
        }

        public int Count => count;

        public static int DrawnLastFrame;
        static readonly bool Instancing = SystemInfo.supportsInstancing;
        static readonly HashSet<Material> saidNoInstancing = new HashSet<Material>();

        // The same bodies again with another material and no shadows (the silhouette behind terrain).
        public void DrawWith(Material other)
        {
            if (count == 0 || Mesh == null || other == null || !Instancing || !other.enableInstancing) return;
            var rp = new RenderParams(other) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, worldBounds = new Bounds(Vector3.zero, new Vector3(2000, 200, 2000)) };
            for (int sub = 0; sub < Mesh.subMeshCount; sub++)
                for (int c = 0; c * 1023 < count; c++)
                    Graphics.RenderMeshInstanced(rp, Mesh, sub, chunks[c], Mathf.Min(1023, count - c * 1023));
        }

        public void Draw()
        {
            if (count == 0 || Mesh == null) return;
            // No instancing (the hidden launch check has no graphics device): skip, never throw every frame.
            if (!Instancing) return;
            if (Material == null || !Material.enableInstancing) { if (Material != null && saidNoInstancing.Add(Material)) Debug.LogError($"crowd: material {Material.name} is not instanced, these bodies are not drawn"); return; }
            DrawnLastFrame += count;
            // Bounds that cover the whole map: without them Unity may treat the batch as off screen.
            var rp = new RenderParams(Material) { shadowCastingMode = Shadows ? ShadowCastingMode.On : ShadowCastingMode.Off, receiveShadows = true, worldBounds = new Bounds(Vector3.zero, new Vector3(2000, 200, 2000)) };
            for (int c = 0; c * 1023 < count; c++)
                Graphics.RenderMeshInstanced(rp, Mesh, 0, chunks[c], Mathf.Min(1023, count - c * 1023));
            if (Subs == null) return;
            for (int sub = 1; sub < Mesh.subMeshCount && sub - 1 < Subs.Length; sub++)
            {
                if (Subs[sub - 1] == null) continue;
                // A part whose material cannot draw instanced is skipped with one error, never a throw that stops the whole frame's
                // drawing (12 Nov: the crossbow's model material blanked every crowd, the hero and the units).
                if (!Subs[sub - 1].enableInstancing) { if (saidNoInstancing.Add(Subs[sub - 1])) Debug.LogError($"crowd: material {Subs[sub - 1].name} is not instanced, that part is not drawn"); continue; }
                var sp = new RenderParams(Subs[sub - 1]) { shadowCastingMode = Shadows ? ShadowCastingMode.On : ShadowCastingMode.Off, receiveShadows = true, worldBounds = rp.worldBounds };
                for (int c = 0; c * 1023 < count; c++)
                    Graphics.RenderMeshInstanced(sp, Mesh, sub, chunks[c], Mathf.Min(1023, count - c * 1023));
            }
        }
    }
}
