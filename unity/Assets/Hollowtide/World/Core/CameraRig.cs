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
        // Set only by proof scenes (Parade.PhotoAround): the camera's angle down, in degrees, instead of the one its distance gives.
        public float? PitchOverride;
        // The middle of the screen stops at Bounds, so past a map edge the player sees half a screen of
        // black at most, at every zoom and turn (Yassine, 2026-11-05: the top strip and the bottom bar
        // cover the picture, so a camera stopped sooner hides the edge).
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
            if (gliding && GlideStep(dt)) return;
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
            // H finds the hero: back to following him, and a jump there at once, even with a build tool in hand (11 Nov).
            // H belongs to the UI since 14 Nov (H selects the hero, H twice finds him through OnFindHero, Shift+H is Recall).
            if (Input.GetKeyDown(KeyCode.Home) && HomeFocus != null) Focus = HomeFocus();
            // Turn on Q and E (Yassine vetoed moving them; the bar letters moved instead).
            if (Input.GetKey(KeyCode.Q)) Yaw -= 70f * dt;
            // E is Edit while a building is selected and no tool is in hand: then it does not turn.
            if (Input.GetKey(KeyCode.E) && (EditKeyTaken == null || !EditKeyTaken())) Yaw += 70f * dt;
            // Drag with the middle mouse button slides the map under the cursor.
            var ground = new Plane(Vector3.up, Vector3.zero);
            if (!NoInput && Input.GetMouseButtonDown(2) && ground.Raycast(cam.ScreenPointToRay(Input.mousePosition), out var d0)) { dragging = true; dragAnchor = cam.ScreenPointToRay(Input.mousePosition).GetPoint(d0); }
            if (Input.GetMouseButtonUp(2)) dragging = false;
            if (dragging && ground.Raycast(cam.ScreenPointToRay(Input.mousePosition), out var d1)) { Unlock(); Focus += dragAnchor - cam.ScreenPointToRay(Input.mousePosition).GetPoint(d1); }

            // Scroll: the wheel, two fingers up and down on the trackpad, and a pinch all zoom. Two
            // fingers slide the map only while Shift is held (or drag with the middle button).
            Touches();
            CamLog();
            var sc = NoInput ? Vector2.zero : Input.mouseScrollDelta;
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
            // A short shake (a catapult rock landing): a small random nudge that fades out.
            if (shake > 0f)
            {
                shake = Mathf.Max(0f, shake - dt * shakeFade);
                transform.position += new Vector3(UnityEngine.Random.Range(-1f, 1f), UnityEngine.Random.Range(-0.5f, 0.5f), UnityEngine.Random.Range(-1f, 1f)) * shake * 0.6f;
            }
        }

        // The opening glide (26 Nov, FTT-270): rests on `from` for `hold` seconds, then slides to what `to` says now over `seconds`,
        // easing in and out, ending at `endDistance`. Any key, click or touch skips it to the end. Nothing else moves the camera
        // meanwhile. `startDistance` is how far the camera stands at the start.
        // A glide is one or more legs played in turn; a skip lands where the last leg ends.
        struct GlideLeg { public Vector3? From; public System.Func<Vector3> To; public float Seconds, Hold; public float? StartDistance, EndDistance; }
        readonly Queue<GlideLeg> nextLegs = new Queue<GlideLeg>();
        bool gliding; float glideT, glideSeconds, glideHold, glideStartDistance, glideEndDistance; Vector3 glideFrom; System.Func<Vector3> glideTo;
        public bool Gliding => gliding;
        public void SkipGlide()   // what any key or click does; the proof scene asks for it too
        {
            if (!gliding) return;
            GlideLeg last = default; bool more = false;
            while (nextLegs.Count > 0) { last = nextLegs.Dequeue(); more = true; }
            if (more) { glideTo = last.To; if (last.EndDistance.HasValue) glideEndDistance = last.EndDistance.Value; }
            glideT = glideHold + glideSeconds;
        }
        public void Glide(Vector3 from, System.Func<Vector3> to, float seconds, float hold, float startDistance, float endDistance)
            => StartLeg(new GlideLeg { From = from, To = to, Seconds = seconds, Hold = hold, StartDistance = startDistance, EndDistance = endDistance });

        // Shows the player a place (28 Nov, FTT-474, the tutorial's step target): glides from where the camera is to `place` over
        // `seconds`, rests there `hold` seconds, glides back to the hero (or to where it was, with no hero). The zoom stays the
        // player's. Waits its turn behind a glide already playing (the opening). Any key, click or touch skips to the hero.
        public void ShowPlace(Vector3 place, float seconds, float hold)
        {
            var before = Focus;
            System.Func<Vector3> back = () => HeroFocus != null ? HeroFocus() : before;
            var out_ = new GlideLeg { To = () => place, Seconds = seconds };
            var home = new GlideLeg { From = place, To = back, Seconds = seconds, Hold = hold };
            if (gliding) { nextLegs.Enqueue(out_); nextLegs.Enqueue(home); return; }
            nextLegs.Enqueue(home);
            StartLeg(out_);
        }

        // A leg with no From starts where the camera is; with no distances it keeps the zoom the player had.
        void StartLeg(GlideLeg leg)
        {
            gliding = true; glideT = 0f; glideSeconds = Mathf.Max(0.1f, leg.Seconds); glideHold = Mathf.Max(0f, leg.Hold);
            glideFrom = leg.From ?? Focus; glideTo = leg.To;
            glideStartDistance = leg.StartDistance ?? target; glideEndDistance = leg.EndDistance ?? glideStartDistance;
            startJumped = true; Focus = glideFrom; Distance = target = glideStartDistance;
            Place();
        }
        // True while it holds the camera this frame.
        bool GlideStep(float dt)
        {
            if (ExternalControl || (glideT > 0.2f && (Input.anyKeyDown || Input.touchCount > 0))) SkipGlide();
            glideT += dt;
            float k = Mathf.Clamp01((glideT - glideHold) / glideSeconds);
            float e = k * k * (3f - 2f * k);
            var end = glideTo();
            Focus = Vector3.Lerp(glideFrom, end, e);
            Distance = target = Mathf.Lerp(glideStartDistance, glideEndDistance, e);
            Place();
            if (k >= 1f)
            {
                gliding = false; Focus = end; Place();
                if (nextLegs.Count > 0) StartLeg(nextLegs.Dequeue());
            }
            return true;
        }

        // Puts the camera where Focus, Distance and Yaw say.
        void Place()
        {
            float close = Mathf.InverseLerp(MaxDistance, MinDistance, Distance);
            // Top down when far, more from the side when close. A proof picture may ask for its own (PitchOverride, never in his game).
            float pitch = PitchOverride ?? Mathf.Lerp(68f, 34f, close);
            var rot = Quaternion.Euler(pitch, Yaw, 0);
            transform.SetPositionAndRotation(Focus - rot * Vector3.forward * Distance, rot);
        }

        float shake, shakeFade = 2.5f;
        public void Shake(float amount) { if (amount >= shake) shakeFade = 2.5f; shake = Mathf.Min(0.6f, Mathf.Max(shake, amount)); }
        // A shake that lasts (feel, 10 Nov: bosses): strength 0 to 0.6, fading to nothing over seconds.
        public void Shake(float strength, float seconds)
        {
            strength = Mathf.Min(0.6f, strength);
            if (strength < shake) return;
            shake = strength; shakeFade = strength / Mathf.Max(0.05f, seconds);
        }

        // 19 Nov (Yassine: "When it explodes, could it make the camera tremble"): shakes that add up (two blasts shake more than one),
        // capped so the view stays readable, each fading over its own seconds.
        public const float ShakeCap = 0.6f;
        public void AddShake(float strength, float seconds)
        {
            shake = Mathf.Min(ShakeCap, shake + Mathf.Max(0f, strength));
            shakeFade = shake / Mathf.Max(0.05f, seconds);   // the whole shake fades out over this hit's seconds
        }

        // Phone: one finger on the world slides the map, in build mode too, where the tools aim at the middle of
        // the screen. Two fingers: pinch zooms toward their middle, sliding them pans. A finger that landed on a UI
        // element (the stick, a button, the drawer) never counts, so a thumb held on Place leaves the other hand free to slide the map.
        float lastPinch;
        Vector3 pinchAnchor;
        bool pinching;
        // One finger dragged on the empty ground slides the map, once it has moved 12 px (a tap stays a tap).
        // Panning is true for the whole drag, so the UI can skip its "walk here" when the finger lifts.
        public static Func<bool> OneFingerPanAllowed;
        // Set on touch screens (the UI's touch mode): edge pan off for good.
        public static bool NoEdgePan;
        // A look check's fixed camera (camera=): the mouse wheel and middle drag are ignored, so a scroll over the test
        // window cannot move a picture (9 Nov: two runs zoomed out from 12 m to 27 m).
        public static bool NoInput;
        public static bool Panning { get; private set; }
        Vector2 dragStart;
        Vector3 dragGround;
        bool dragCandidate;
        int panFinger = -1;
        // Each finger is sorted once, where it lands: a thumb sliding off a button stays a UI finger until it lifts.
        readonly HashSet<int> uiFingers = new HashSet<int>();
        // The fingers on the map this frame. One lifting this frame still counts, so Panning lasts until after its last frame.
        readonly List<Touch> mapFingers = new List<Touch>();

        void SortFingers()
        {
            mapFingers.Clear();
            var es = UnityEngine.EventSystems.EventSystem.current;
            for (int i = 0; i < Input.touchCount; i++)
            {
                var t = Input.GetTouch(i);
                if (t.phase == TouchPhase.Began)
                {
                    if (es != null && es.IsPointerOverGameObject(t.fingerId)) uiFingers.Add(t.fingerId);
                    else uiFingers.Remove(t.fingerId);
                }
                if (!uiFingers.Contains(t.fingerId)) mapFingers.Add(t);
                if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) uiFingers.Remove(t.fingerId);
            }
        }

        void OneFinger()
        {
            if (mapFingers.Count != 1) { dragCandidate = false; panFinger = -1; if (mapFingers.Count == 0) Panning = false; return; }
            var t = mapFingers[0];
            var ground = new Plane(Vector3.up, Vector3.zero);
            // Newly alone on the map: just landed, or left over from a pinch. A fresh anchor, so the map does not jump.
            if (t.fingerId != panFinger)
            {
                panFinger = t.fingerId;
                dragCandidate = (OneFingerPanAllowed == null || OneFingerPanAllowed()) && ground.Raycast(cam.ScreenPointToRay(t.position), out var d0);
                if (dragCandidate && ground.Raycast(cam.ScreenPointToRay(t.position), out var d)) dragGround = cam.ScreenPointToRay(t.position).GetPoint(d);
                dragStart = t.position;
                return;
            }
            if (!dragCandidate) return;
            // The gate can close during a drag: then let go.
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

        // &camlog=1 on the page address, -camlog on the Mac (24 Nov, shift-audit's phone check of a replay): one console line when the
        // camera settles after a touch gesture, "camera: at X Y zoom Z" (the ground point it looks at, and its distance in metres).
        static readonly bool camLog = Array.IndexOf(TestRun.Args, "-camlog") >= 0;
        bool gestured; float stillFor; Vector3 lastFocus; float lastDistance;
        void CamLog()
        {
            if (!camLog) return;
            if (Panning || pinching || Input.touchCount > 0) { gestured = true; stillFor = 0f; }
            else if (gestured)
            {
                bool still = (Focus - lastFocus).sqrMagnitude < 0.0001f && Mathf.Abs(Distance - lastDistance) < 0.01f;
                stillFor = still ? stillFor + Time.unscaledDeltaTime : 0f;
                if (stillFor >= 0.3f) { gestured = false; Debug.Log($"camera: at {Focus.x:0.00} {Focus.z:0.00} zoom {Distance:0.00}"); }
            }
            lastFocus = Focus; lastDistance = Distance;
        }

        void Touches()
        {
            SortFingers();
            OneFinger();
            if (mapFingers.Count != 2) { pinching = false; return; }
            var ground = new Plane(Vector3.up, Vector3.zero);
            Touch a = mapFingers[0], b = mapFingers[1];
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
        // 14 Nov evening (Yassine: "something annoying which always brings me back to the hero while I play or place things. Stop that"):
        // the camera moves only when he moves it or asks. It starts unlocked after one jump to him; FindHero (the UI's find-the-hero)
        // jumps there and follows him until he moves the camera himself. Leaving a tool no longer glides back to him.
        public bool Locked;
        bool startJumped;
        public void Relock() { Locked = true; }
        public void FindHero() { Locked = true; if (HeroFocus != null) Focus = HeroFocus(); }
        void Unlock() { Locked = false; }

        void FollowHero(float dt)
        {
            if (ExternalControl || HeroFocus == null) return;
            bool build = InBuildMode != null && InBuildMode();
            if (!startJumped) { startJumped = true; Focus = HeroFocus(); }
            if (!Locked || build) return;
            Focus = Vector3.Lerp(Focus, HeroFocus(), 1f - Mathf.Exp(-5f * dt));
        }

        public void Jump(Vector3 focus, float distance) { Focus = focus; target = distance; Distance = distance; }
    }
}
