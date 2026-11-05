using System;
using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // In its own file: Unity can only save a scene component whose class name matches its file name.
    // Inside Overlays.cs the player build lost it and wrote a broken level0 ("level0 is corrupted").
    // A simple strategy camera (keys from CONTRACT.md section 7a): W A S D, the arrow keys or the
    // mouse at the screen edge pan, Q and E turn, the wheel zooms, F jumps to the hero, Home to the
    // Hearthfire (both positions set by the game layer through HeroFocus and HomeFocus). It tilts to
    // look more from the side when close.
    public sealed class CameraRig : MonoBehaviour
    {
        // Set by MainBoot: true while the UI uses E for Edit (a building selected, no tool in hand).
        public static System.Func<bool> EditKeyTaken;
        public Vector3 Focus;
        public float Distance = 40f, Yaw, MinDistance = 8f, MaxDistance = 110f, PanSpeed = 30f;
        public Rect Bounds = new Rect(-100, -70, 200, 140);
        // Set by the game layer: no corner of the screen looks past Bounds. Off for prebuilt worlds.
        public bool HoldEdges;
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
            // Pan on W A S D (Yassine), the arrow keys and the screen edge as extras.
            if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A)) move.x -= 1;
            if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D)) move.x += 1;
            if (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W)) move.z += 1;
            if (Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S)) move.z -= 1;
            // Edge pan only when the game has the whole screen: in a window the mouse leaves it.
            // Never on a phone: with no mouse Unity puts the mouse at the bottom left corner, and the
            // map slid there on its own (seen on the phone build in full screen, 2026-11-03).
            if (EdgePan && !NoEdgePan && Input.mousePresent && Input.touchCount == 0 && Application.isFocused && Screen.fullScreen)
            {
                var m = Input.mousePosition;
                if (m.x >= 0 && m.y >= 0 && m.x <= Screen.width && m.y <= Screen.height)
                {
                    if (m.x < 6) move.x -= 1; else if (m.x > Screen.width - 6) move.x += 1;
                    if (m.y < 6) move.z -= 1; else if (m.y > Screen.height - 6) move.z += 1;
                }
            }
            if (move != Vector3.zero) Unlock();
            if (Input.GetKeyDown(KeyCode.H)) Relock();
            if (Input.GetKeyDown(KeyCode.Home) && HomeFocus != null) Focus = HomeFocus();
            // Turn on Q and E (Yassine vetoed moving them; the bar letters moved instead).
            if (Input.GetKey(KeyCode.Q)) Yaw -= 70f * dt;
            // E is Edit while a building is selected and no tool is in hand: then it does not turn.
            if (Input.GetKey(KeyCode.E) && (EditKeyTaken == null || !EditKeyTaken())) Yaw += 70f * dt;
            // Drag with the middle mouse button slides the map under the cursor.
            var ground = new Plane(Vector3.up, Vector3.zero);
            if (Input.GetMouseButtonDown(2) && ground.Raycast(cam.ScreenPointToRay(Input.mousePosition), out var d0)) { dragging = true; dragAnchor = cam.ScreenPointToRay(Input.mousePosition).GetPoint(d0); }
            if (Input.GetMouseButtonUp(2)) dragging = false;
            if (dragging && ground.Raycast(cam.ScreenPointToRay(Input.mousePosition), out var d1)) { Unlock(); Focus += dragAnchor - cam.ScreenPointToRay(Input.mousePosition).GetPoint(d1); }

            // Scroll: the wheel, two fingers up and down on the trackpad, and a pinch all zoom. Two
            // fingers slide the map only while Shift is held (or drag with the middle button).
            Touches();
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
                {
                    Unlock();
                    Focus += Quaternion.Euler(0, Yaw, 0) * new Vector3(-sc.x, 0, sc.y) * 0.04f * Distance;
                }
            }
            FollowHero(dt);
            Distance = Mathf.Lerp(Distance, target, 1f - Mathf.Exp(-8f * dt));
            Focus += Quaternion.Euler(0, Yaw, 0) * move * PanSpeed * (Distance / 40f) * dt;
            Focus.x = Mathf.Clamp(Focus.x, Bounds.xMin, Bounds.xMax);
            Focus.z = Mathf.Clamp(Focus.z, Bounds.yMin, Bounds.yMax);
            Place();
            HoldInside();
            // A short shake (a catapult rock landing): a small random nudge that fades out.
            if (shake > 0f)
            {
                shake = Mathf.Max(0f, shake - dt * 2.5f);
                transform.position += new Vector3(UnityEngine.Random.Range(-1f, 1f), UnityEngine.Random.Range(-0.5f, 0.5f), UnityEngine.Random.Range(-1f, 1f)) * shake * 0.6f;
            }
        }

        // Puts the camera where Focus, Distance and Yaw say.
        void Place()
        {
            float close = Mathf.InverseLerp(MaxDistance, MinDistance, Distance);
            // Top down when far, more from the side when close.
            float pitch = Mathf.Lerp(68f, 34f, close);
            var rot = Quaternion.Euler(pitch, Yaw, 0);
            transform.SetPositionAndRotation(Focus - rot * Vector3.forward * Distance, rot);
        }

        // The rectangle that holds the four screen corners, on the ground and on the fog sheet above it.
        // The sheet is black outside the map, so its own height counts: looking at the ground right at
        // the edge would look through the sheet past the edge. False if a corner misses the ground.
        static readonly float[] Sheets = { 0f, FogRenderer.Height };
        bool Seen(out Rect seen)
        {
            float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
            seen = default;
            foreach (var height in Sheets)
            {
                var plane = new Plane(Vector3.up, new Vector3(0f, height, 0f));
                for (int i = 0; i < 4; i++)
                {
                    var ray = cam.ViewportPointToRay(new Vector3(i % 2, i / 2, 0f));
                    if (!plane.Raycast(ray, out var d)) return false;
                    var p = ray.GetPoint(d);
                    minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                    minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z);
                }
            }
            seen = Rect.MinMaxRect(minX, minZ, maxX, maxZ);
            return true;
        }

        // The map's edges are the end of the world: no corner of the screen looks past them, at any zoom
        // or turn. Too wide a view zooms in until it fits, then the camera slides back inside, so near
        // an edge the hero sits off centre. The pitch changes with the zoom, hence a few tries.
        void HoldInside()
        {
            if (!HoldEdges) return;
            Rect seen = default;
            for (int i = 0; i < 4; i++)
            {
                if (!Seen(out seen)) return;
                float fit = Mathf.Min(Bounds.width / seen.width, Bounds.height / seen.height);
                if (fit >= 1f || Distance <= MinDistance) break;
                Distance = Mathf.Max(MinDistance, Distance * fit * 0.995f);
                target = Distance;
                Place();
            }
            if (!Seen(out seen)) return;
            if (seen.xMin < Bounds.xMin) Focus.x += Bounds.xMin - seen.xMin;
            else if (seen.xMax > Bounds.xMax) Focus.x -= seen.xMax - Bounds.xMax;
            if (seen.yMin < Bounds.yMin) Focus.z += Bounds.yMin - seen.yMin;
            else if (seen.yMax > Bounds.yMax) Focus.z -= seen.yMax - Bounds.yMax;
            Place();
        }

        float shake;
        public void Shake(float amount) { shake = Mathf.Min(0.6f, Mathf.Max(shake, amount)); }

        // Phone: one finger belongs to the UI. Two fingers on the world: pinch zooms toward their
        // middle, sliding them pans. A finger on a UI element (the stick, a button, the drawer) is ignored.
        float lastPinch;
        Vector3 pinchAnchor;
        bool pinching;
        // One finger dragged on the empty ground slides the map, once it has moved 12 px (a tap
        // stays a tap). Off while the UI is placing something: the finger then moves the ghost.
        // Panning is true for the whole drag, so the UI can skip its "walk here" when the finger lifts.
        public static Func<bool> OneFingerPanAllowed;
        // Set on touch screens (the UI's touch mode): edge pan off for good.
        public static bool NoEdgePan;
        public static bool Panning { get; private set; }
        Vector2 dragStart;
        Vector3 dragGround;
        bool dragCandidate;

        void OneFinger()
        {
            if (Input.touchCount != 1) { dragCandidate = false; if (Input.touchCount == 0) Panning = false; return; }
            var t = Input.GetTouch(0);
            var ground = new Plane(Vector3.up, Vector3.zero);
            if (t.phase == TouchPhase.Began)
            {
                Panning = false;
                var es = UnityEngine.EventSystems.EventSystem.current;
                dragCandidate = (OneFingerPanAllowed == null || OneFingerPanAllowed()) && !(es != null && es.IsPointerOverGameObject(t.fingerId))
                    && ground.Raycast(cam.ScreenPointToRay(t.position), out var d0);
                if (dragCandidate && ground.Raycast(cam.ScreenPointToRay(t.position), out var d)) dragGround = cam.ScreenPointToRay(t.position).GetPoint(d);
                dragStart = t.position;
                return;
            }
            if (!dragCandidate) return;
            // The UI may take this finger at any moment (a belt, wall or Take down in hand): then let go.
            if (OneFingerPanAllowed != null && !OneFingerPanAllowed()) { dragCandidate = false; Panning = false; return; }
            if (!Panning && (t.position - dragStart).magnitude < 12f * Mathf.Max(1f, Screen.dpi / 160f)) return;
            Panning = true;
            EdgePan = false;
            Unlock();
            // Keep the ground point first touched under the finger.
            if (ground.Raycast(cam.ScreenPointToRay(t.position), out var dn)) Focus += dragGround - cam.ScreenPointToRay(t.position).GetPoint(dn);
            float pitchNow = Mathf.Lerp(68f, 34f, Mathf.InverseLerp(MaxDistance, MinDistance, Distance));
            var rotNow = Quaternion.Euler(pitchNow, Yaw, 0);
            transform.SetPositionAndRotation(Focus - rotNow * Vector3.forward * Distance, rotNow);
        }

        void Touches()
        {
            OneFinger();
            if (Input.touchCount != 2) { pinching = false; return; }
            var ground = new Plane(Vector3.up, Vector3.zero);
            var es = UnityEngine.EventSystems.EventSystem.current;
            Touch a = Input.GetTouch(0), b = Input.GetTouch(1);
            if (es != null && (es.IsPointerOverGameObject(a.fingerId) || es.IsPointerOverGameObject(b.fingerId))) { pinching = false; return; }
            EdgePan = false;
            var mid = (a.position + b.position) / 2f;
            Unlock();
            float gap = Vector2.Distance(a.position, b.position);
            if (!ground.Raycast(cam.ScreenPointToRay(mid), out var dm)) return;
            var under = cam.ScreenPointToRay(mid).GetPoint(dm);
            if (!pinching) { pinching = true; lastPinch = gap; pinchAnchor = under; return; }
            if (lastPinch > 1f && gap > 1f)
            {
                target = Mathf.Clamp(target * lastPinch / gap, MinDistance, MaxDistance);
                Distance = target;
            }
            lastPinch = gap;
            // Keep the ground point that was under the fingers under them: that is the slide.
            float pitchNow = Mathf.Lerp(68f, 34f, Mathf.InverseLerp(MaxDistance, MinDistance, Distance));
            var rotNow = Quaternion.Euler(pitchNow, Yaw, 0);
            transform.SetPositionAndRotation(Focus - rotNow * Vector3.forward * Distance, rotNow);
            if (ground.Raycast(cam.ScreenPointToRay(mid), out var d2)) Focus += pinchAnchor - cam.ScreenPointToRay(mid).GetPoint(d2);
        }

        // Hero mode: the camera stays on the hero and follows him smoothly. Build mode (the UI's flag,
        // InBuildMode) lets go so the map can be panned; leaving build mode glides back to him. F,
        // or the UI's "find the hero" button (Relock), locks it again at any time; a pan in hero mode
        // lets go until the next lock. ExternalControl (the playtest camera) switches all of it off.
        public static Func<bool> InBuildMode;
        public static bool ExternalControl;
        public bool Locked = true;
        bool wasBuild;
        public void Relock() { Locked = true; }
        void Unlock() { Locked = false; }

        void FollowHero(float dt)
        {
            if (ExternalControl || HeroFocus == null) return;
            bool build = InBuildMode != null && InBuildMode();
            if (wasBuild && !build) Locked = true;   // out of build mode: back to the hero
            wasBuild = build;
            if (!Locked || build) return;
            Focus = Vector3.Lerp(Focus, HeroFocus(), 1f - Mathf.Exp(-5f * dt));
        }

        public void Jump(Vector3 focus, float distance) { Focus = focus; target = distance; Distance = distance; }
    }
}
