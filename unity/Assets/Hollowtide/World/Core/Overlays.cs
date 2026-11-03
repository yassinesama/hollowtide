using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // Health bars over hurt movers: a dark back and a coloured fill, both instanced quads that face
    // the camera. Only movers below full health get one.
    public sealed class BarLayer : MonoBehaviour
    {
        public float Height = 2.4f, Width = 1.0f;
        public Color Fill = new Color(0.9f, 0.25f, 0.2f);
        InstancedBatch back, fill;

        public void Show(RenderSnapshot prev, RenderSnapshot cur, float alpha, Rect view, Camera cam)
        {
            if (back == null)
            {
                var quad = WorldKit.Primitive(PrimitiveType.Quad);
                back = new InstancedBatch(quad, WorldKit.Flat(new Color(0.05f, 0.04f, 0.06f, 0.85f)), false);
                fill = new InstancedBatch(quad, WorldKit.Flat(Fill), false);
            }
            back.Clear(); fill.Clear();
            var face = cam != null ? cam.transform.rotation : Quaternion.identity;
            var right = face * Vector3.right;
            var c = cur.Enemies;
            for (int slot = 0; slot < c.High; slot++)
            {
                if (!c.Alive[slot] || c.Hp01[slot] >= 0.999f) continue;
                float x = c.X[slot], y = c.Y[slot];
                var p = prev.Enemies;
                if (slot < p.High && p.Alive[slot] && p.Generation[slot] == c.Generation[slot]) { x = Mathf.Lerp(p.X[slot], x, alpha); y = Mathf.Lerp(p.Y[slot], y, alpha); }
                if (!view.Contains(new Vector2(x, y)) || !FogRenderer.Revealed(cur, x, y)) continue;
                var at = WorldKit.ToWorld(x, y, Height);
                back.Add(Matrix4x4.TRS(at, face, new Vector3(Width + 0.08f, 0.2f, 1)));
                float hp = Mathf.Clamp01(c.Hp01[slot]);
                fill.Add(Matrix4x4.TRS(at - right * (Width * (1 - hp) / 2f) - face * Vector3.forward * 0.01f, face, new Vector3(Width * hp, 0.13f, 1)));
            }
            back.Draw(); fill.Draw();
        }
    }

    // Pooled hit sparks: a fixed number of bursts reused round robin, each a few small balls flying
    // out and shrinking, all drawn in one instanced call. More hits than the pool in one moment just
    // reuse the oldest bursts; nobody can see hundreds of sparks at once anyway.
    public sealed class HitEffects : MonoBehaviour
    {
        const int Pool = 64, Balls = 6;
        public float Life = 0.35f;
        public Color Color = new Color(1f, 0.75f, 0.25f, 0.9f);
        public float Size = 0.16f, Reach = 1.4f, Fall;
        readonly Vector3[] at = new Vector3[Pool];
        readonly float[] born = new float[Pool];
        readonly Vector3[] dirs = new Vector3[Pool * Balls];
        int next;
        InstancedBatch batch;

        void Awake()
        {
            for (int i = 0; i < Pool; i++) born[i] = -10f;
            var r = new System.Random(7);
            for (int i = 0; i < dirs.Length; i++)
                dirs[i] = new Vector3((float)r.NextDouble() * 2 - 1, (float)r.NextDouble() * 1.2f - 0.2f, (float)r.NextDouble() * 2 - 1).normalized;
        }

        public void Spawn(Vector3 p) { at[next] = p; born[next] = Time.time; next = (next + 1) % Pool; }

        void LateUpdate()
        {
            if (batch == null) batch = new InstancedBatch(WorldKit.Primitive(PrimitiveType.Sphere), WorldKit.Flat(Color), false);
            batch.Clear();
            float now = Time.time;
            for (int i = 0; i < Pool; i++)
            {
                float k = (now - born[i]) / Life;
                if (k < 0 || k >= 1) continue;
                float dist = Reach * (1 - (1 - k) * (1 - k));
                float size = Size * (1 - k * 0.6f);
                var drop = Vector3.down * Fall * k * k;
                for (int b = 0; b < Balls; b++)
                    batch.Add(Matrix4x4.TRS(at[i] + dirs[i * Balls + b] * dist + drop, Quaternion.identity, Vector3.one * size));
            }
            batch.Draw();
        }
    }

    // A simple strategy camera (keys from CONTRACT.md section 7a): W A S D, the arrow keys or the
    // mouse at the screen edge pan, Q and E turn, the wheel zooms, F jumps to the hero, Home to the
    // Hearthfire (both positions set by the game layer through HeroFocus and HomeFocus). It tilts to
    // look more from the side when close.
    public sealed class CameraRig : MonoBehaviour
    {
        public Vector3 Focus;
        public float Distance = 40f, Yaw, MinDistance = 8f, MaxDistance = 110f, PanSpeed = 30f;
        public Rect Bounds = new Rect(-100, -70, 200, 140);
        public bool EdgePan = true;
        bool dragging;
        Vector3 dragAnchor;
        public System.Func<Vector3> HeroFocus, HomeFocus;
        Camera cam;
        float target;

        public Camera Cam => cam;

        void Awake()
        {
            cam = GetComponent<Camera>();
            target = Distance;
        }

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            var move = Vector3.zero;
            if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A)) move.x -= 1;
            if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D)) move.x += 1;
            if (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W)) move.z += 1;
            if (Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S)) move.z -= 1;
            // Edge pan only when the game has the whole screen: in a window the mouse leaves it.
            if (EdgePan && Application.isFocused && Screen.fullScreen)
            {
                var m = Input.mousePosition;
                if (m.x >= 0 && m.y >= 0 && m.x <= Screen.width && m.y <= Screen.height)
                {
                    if (m.x < 6) move.x -= 1; else if (m.x > Screen.width - 6) move.x += 1;
                    if (m.y < 6) move.z -= 1; else if (m.y > Screen.height - 6) move.z += 1;
                }
            }
            if (Input.GetKeyDown(KeyCode.F) && HeroFocus != null) Focus = HeroFocus();
            if (Input.GetKeyDown(KeyCode.Home) && HomeFocus != null) Focus = HomeFocus();
            if (Input.GetKey(KeyCode.Q)) Yaw -= 70f * dt;
            if (Input.GetKey(KeyCode.E)) Yaw += 70f * dt;
            // Drag with the middle mouse button slides the map under the cursor.
            var ground = new Plane(Vector3.up, Vector3.zero);
            if (Input.GetMouseButtonDown(2) && ground.Raycast(cam.ScreenPointToRay(Input.mousePosition), out var d0)) { dragging = true; dragAnchor = cam.ScreenPointToRay(Input.mousePosition).GetPoint(d0); }
            if (Input.GetMouseButtonUp(2)) dragging = false;
            if (dragging && ground.Raycast(cam.ScreenPointToRay(Input.mousePosition), out var d1)) Focus += dragAnchor - cam.ScreenPointToRay(Input.mousePosition).GetPoint(d1);

            // Scroll: the wheel, two fingers up and down on the trackpad, and a pinch all zoom. Two
            // fingers slide the map only while Shift is held (or drag with the middle button).
            var sc = Input.mouseScrollDelta;
            // The mouse over a UI panel (the admin column scrolls) never zooms or slides the map.
            if (UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject()) sc = Vector2.zero;
            bool slide = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (sc.sqrMagnitude > 0.0001f)
            {
                if (!slide)
                {
                    float before = target;
                    // About a third of the old speed, with near and far limits.
                    target = Mathf.Clamp(target * (1f - Mathf.Clamp(sc.y, -3f, 3f) * 0.035f), MinDistance, MaxDistance);
                    // Toward the mouse: move the focus a part of the way to the point under the cursor.
                    if (ground.Raycast(cam.ScreenPointToRay(Input.mousePosition), out var dm) && before > 0)
                        Focus = Vector3.Lerp(Focus, cam.ScreenPointToRay(Input.mousePosition).GetPoint(dm), 1f - target / before);
                }
                else
                    Focus += Quaternion.Euler(0, Yaw, 0) * new Vector3(-sc.x, 0, sc.y) * 0.04f * Distance;
            }
            Distance = Mathf.Lerp(Distance, target, 1f - Mathf.Exp(-8f * dt));
            Focus += Quaternion.Euler(0, Yaw, 0) * move * PanSpeed * (Distance / 40f) * dt;
            Focus.x = Mathf.Clamp(Focus.x, Bounds.xMin, Bounds.xMax);
            Focus.z = Mathf.Clamp(Focus.z, Bounds.yMin, Bounds.yMax);
            float close = Mathf.InverseLerp(MaxDistance, MinDistance, Distance);
            // Top down when far, more from the side when close.
            float pitch = Mathf.Lerp(68f, 34f, close);
            var rot = Quaternion.Euler(pitch, Yaw, 0);
            transform.SetPositionAndRotation(Focus - rot * Vector3.forward * Distance, rot);
        }

        public void Jump(Vector3 focus, float distance) { Focus = focus; target = distance; Distance = distance; }
    }
}
