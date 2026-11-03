using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.Factory
{
    // The hero's emergency hand, arcade idle style. Click the ground to walk there. Next to the
    // storehouse, Space loads iron bars and L loads wood: items fly one by one onto his back into a
    // single column (up to 10), each with a small bounce. Next to the tower or the Hearthfire, Space
    // sends them off the top of the column one by one with a tick. He leans forward under a load and
    // the column sways with his steps. Left alone for a few seconds he runs a demo loop by himself.
    public class CarryHero : MonoBehaviour
    {
        CastMember body;
        FactoryArea area;
        Transform chest;
        readonly List<GameObject> stack = new List<GameObject>();
        Kind carrying;
        int inFlight;
        bool busy, demo = true;
        Vector3 target;
        float idle, phase, lean, swayAmp, demoWait;
        int demoStep;

        public int Count => stack.Count;

        public void Setup(CastMember b, FactoryArea a)
        {
            body = b;
            area = a;
            body.Wander = false;
            target = transform.position;
            foreach (var t in body.Model.GetComponentsInChildren<Transform>()) if (t.name == "chest") chest = t;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            idle += dt;
            if (Input.GetMouseButtonDown(0) && !OverButtons(Input.mousePosition) && Camera.main != null)
            {
                var ray = Camera.main.ScreenPointToRay(Input.mousePosition);
                if (new Plane(Vector3.up, Vector3.zero).Raycast(ray, out var d))
                {
                    var p = ray.GetPoint(d);
                    if (Mathf.Abs(p.x - FactoryArea.Centre.x) < 24f && Mathf.Abs(p.z - FactoryArea.Centre.z) < 22f) { target = p; TakeControl(); }
                }
            }
            if (Input.GetKeyDown(KeyCode.Space)) { TakeControl(); Act(Kind.IronBar); }
            if (Input.GetKeyDown(KeyCode.L)) { TakeControl(); Act(Kind.Wood); }
            if (!demo && idle > FactoryConfig.HeroIdleDemo) demo = true;
            if (demo) Demo(dt);
            Move(dt);
        }

        void TakeControl() { idle = 0f; demo = false; }

        static bool OverButtons(Vector3 m) => m.x > Screen.width - 100 && m.y < 180;

        // Space near the storehouse loads (bars, or wood with L); near the tower or the fire, unloads.
        void Act(Kind wanted)
        {
            if (busy) return;
            var p = transform.position;
            if (area.NearStore(p)) StartCoroutine(Load(wanted));
            else if (area.NearTower(p)) StartCoroutine(Unload(false));
            else if (area.NearHearth(p)) StartCoroutine(Unload(true));
        }

        // The demo loop: bars from the storehouse to the tower, then wood to the Hearthfire, forever.
        void Demo(float dt)
        {
            if (busy) return;
            if (demoWait > 0f) { demoWait -= dt; return; }
            Vector3[] stops = { area.StoreStand, area.TowerStand, area.StoreStand, area.HearthStand };
            var stop = stops[demoStep % 4];
            if (Vector3.Distance(Flat(transform.position), Flat(stop)) > 0.3f) { target = stop; return; }
            switch (demoStep % 4)
            {
                case 0: StartCoroutine(Load(Kind.IronBar)); break;
                case 1: StartCoroutine(Unload(false)); break;
                case 2: StartCoroutine(Load(Kind.Wood)); break;
                case 3: StartCoroutine(Unload(true)); break;
            }
            demoStep++;
            demoWait = 0.5f;
        }

        void Move(float dt)
        {
            var to = Flat(target) - Flat(transform.position);
            float dist = to.magnitude;
            bool loaded = stack.Count + inFlight > 0;
            bool moving = dist > 0.05f && !busy;
            if (moving)
            {
                float speed = loaded ? FactoryConfig.HeroLoadedSpeed : FactoryConfig.HeroSpeed;
                transform.position += to / dist * Mathf.Min(speed * dt, dist);
                body.Face(to, dt, 12f);
                body.Play(loaded ? "Walking_A" : "Running_A", 0.2f, loaded ? 1.35f : 1f);
                phase += dt * (loaded ? 8.5f : 11f);
            }
            else
            {
                body.Play("Idle", 0.25f);
                if (busy) FaceBuilding(dt);
            }
            // Lean forward under a load, more with a bigger stack.
            float wantLean = loaded ? 4f + stack.Count * 0.9f : 0f;
            lean = Mathf.Lerp(lean, wantLean, 1f - Mathf.Exp(-6f * dt));
            body.Model.localRotation = Quaternion.Euler(lean, 0, 0);
            swayAmp = Mathf.Lerp(swayAmp, moving ? 1f : 0.15f, 1f - Mathf.Exp(-5f * dt));
            if (!moving) phase += dt * 2f;
        }

        void FaceBuilding(float dt)
        {
            var p = transform.position;
            var look = area.NearStore(p) ? area.StoreTop : area.NearTower(p) ? area.TowerTop : area.HearthTop;
            body.Face(look - p, dt, 8f);
        }

        // Where item number i sits on his back: a column behind the chest, swaying more higher up.
        Vector3 SlotPos(int i)
        {
            var fwd = transform.forward;
            var right = transform.right;
            float baseY = (chest != null ? chest.position.y : transform.position.y + 1.1f) + 0.05f;
            var basePos = new Vector3(transform.position.x, baseY, transform.position.z) - fwd * 0.55f;
            float sway = Mathf.Sin(phase) * 0.028f * swayAmp * i;
            float lag = -0.012f * swayAmp * i;
            float bob = Mathf.Abs(Mathf.Sin(phase)) * 0.03f * swayAmp;
            return basePos + Vector3.up * (i * Items.StackStep + bob) + right * sway + fwd * lag - fwd * (lean * 0.004f * i);
        }

        void LateUpdate()
        {
            for (int i = 0; i < stack.Count; i++)
            {
                stack[i].transform.position = SlotPos(i);
                stack[i].transform.rotation = transform.rotation * Quaternion.Euler(0, 90, Mathf.Sin(phase) * 3f * swayAmp * i * 0.3f);
            }
        }

        IEnumerator Load(Kind k)
        {
            if (stack.Count > 0 && carrying != k) yield break;   // one kind at a time
            busy = true;
            carrying = k;
            area.Pile.TryGetValue(k, out var have);
            int n = Mathf.Min(FactoryConfig.StackMax - stack.Count - inFlight, have);
            for (int i = 0; i < n; i++)
            {
                area.Pile[k]--;
                area.PopStore();
                var go = Items.Make(k, area.StoreTop);
                int slot = stack.Count + inFlight;
                inFlight++;
                StartCoroutine(Fly(go, area.StoreTop, () => SlotPos(slot), () =>
                {
                    inFlight--;
                    stack.Add(go);
                    area.Tick();
                    StartCoroutine(Bounce(go.transform));
                }));
                yield return new WaitForSeconds(FactoryConfig.FlyGap);
            }
            while (inFlight > 0) yield return null;
            busy = false;
        }

        IEnumerator Unload(bool hearth)
        {
            busy = true;
            if (hearth && carrying != Kind.Wood) { busy = false; yield break; }   // the fire only takes wood
            while (stack.Count > 0)
            {
                if (!hearth && area.Hopper + area.HopperIncoming >= FactoryConfig.HopperMax) break;
                var go = stack[stack.Count - 1];
                stack.RemoveAt(stack.Count - 1);
                inFlight++;
                if (!hearth) area.HopperIncoming++;
                var to = hearth ? area.HearthTop : area.TowerTop;
                StartCoroutine(Fly(go, go.transform.position, () => to, () =>
                {
                    inFlight--;
                    Destroy(go);
                    area.Tick();
                    if (hearth) area.Feed();
                    else { area.HopperIncoming--; area.Hopper++; area.PopTower(); }
                }));
                yield return new WaitForSeconds(FactoryConfig.FlyGap + 0.03f);
            }
            while (inFlight > 0) yield return null;
            busy = false;
        }

        // An item flying in an arc, spinning a little, from a point to a target that may move.
        static IEnumerator Fly(GameObject go, Vector3 from, Func<Vector3> to, Action landed)
        {
            float t = 0f;
            var spin = UnityEngine.Random.Range(-1f, 1f) * 360f;
            var startRot = go.transform.rotation;
            while (t < FactoryConfig.FlyTime)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / FactoryConfig.FlyTime);
                go.transform.position = Vector3.Lerp(from, to(), k) + Vector3.up * 1.4f * 4f * k * (1f - k);
                go.transform.rotation = startRot * Quaternion.Euler(0, spin * k, 0);
                yield return null;
            }
            landed();
        }

        // A small squash and stretch when an item lands on the stack.
        static IEnumerator Bounce(Transform t)
        {
            float a = 0f;
            while (a < 0.18f && t != null)
            {
                a += Time.deltaTime;
                float k = a / 0.18f;
                float s = 1f + Mathf.Sin(k * Mathf.PI) * 0.35f;
                t.localScale = new Vector3(s, 2f - s, s);
                yield return null;
            }
            if (t != null) t.localScale = Vector3.one;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);
    }
}
