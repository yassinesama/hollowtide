using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The performance numbers (14 Nov, Yassine): off by default, switched in the menu or with F4, remembered between games.
    // Top right under the resource strip, numbers changed twice a second, orange or red past the limits in PerfPlan, one
    // plain line on hover for each.
    public class PerfPanel
    {
        readonly RectTransform root;
        readonly Image back;
        readonly List<Text> lines = new List<Text>();
        readonly List<string> tips = new List<string>();
        readonly PerfPlan.Frames frames = new PerfPlan.Frames();
        float nextRefresh;

        int hovered = -1;
        public string HoverTip => On && hovered >= 0 && hovered < tips.Count ? tips[hovered] : null;
        public bool On { get; private set; }
        public string FirstLine => lines.Count > 0 ? lines[0].text : null;   // shots
        public List<string> Shown => lines.FindAll(l => l.gameObject.activeSelf).ConvertAll(l => l.text);   // shots

        public PerfPanel(RectTransform parent)
        {
            back = UiKit.Image("perf panel", parent, new Color(0.08f, 0.06f, 0.05f, 0.82f));
            root = back.rectTransform;
            root.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-8, -100), new Vector2(300, 40));
            back.raycastTarget = false;
            On = PlayerPrefs.GetInt(PerfPlan.PrefKey, 0) == 1;
            root.gameObject.SetActive(On);
        }

        public void Toggle() => Set(!On);

        public void Set(bool on)
        {
            On = on;
            PlayerPrefs.SetInt(PerfPlan.PrefKey, on ? 1 : 0);
            PlayerPrefs.Save();
            root.gameObject.SetActive(on);
            if (!on) hovered = -1;
            nextRefresh = 0f;
            Debug.Log("ui: performance numbers " + (on ? "on" : "off"));
        }

        public void Frame(UiState s)
        {
            frames.Add(Time.unscaledDeltaTime * 1000f);
            if (!On || Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + PerfPlan.Refresh;
            var perf = s.perf ?? new UiPerf();
            // Memory: the game's own numbers when sent, else measured here.
            float totalMb = perf.rssMb > 0f ? perf.rssMb : UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024f * 1024f);
            float heapMb = perf.monoHeapMb > 0f ? perf.monoHeapMb : System.GC.GetTotalMemory(false) / (1024f * 1024f);
            var shown = PerfPlan.Lines(frames, totalMb, heapMb, perf.Sent, perf.simStepMs, perf.simWorstMs, perf.behindTicks,
                perf.beltItems, perf.enemies, s.buildings.Count, perf.instances, perf.slowest);
            while (lines.Count < shown.Count) lines.Add(NewLine(lines.Count));
            for (int i = 0; i < lines.Count; i++)
            {
                bool used = i < shown.Count;
                lines[i].gameObject.SetActive(used);
                if (!used) continue;
                lines[i].text = shown[i].words;
                lines[i].color = shown[i].level == PerfPlan.Level.Red ? UiKit.Bad : shown[i].level == PerfPlan.Level.Orange ? UiKit.Flame : UiKit.Text;
                tips[i] = shown[i].words + ". " + shown[i].tip;
            }
            root.sizeDelta = new Vector2(300, shown.Count * 20 + 10);
        }

        Text NewLine(int i)
        {
            var t = UiKit.Label("perf line " + i, root, "", 14, UiKit.Text, TextAnchor.MiddleLeft);
            t.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(10, -5 - i * 20), new Vector2(-20, 20));
            t.raycastTarget = true;
            tips.Add("");
            int k = i;
            var trig = t.gameObject.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => hovered = k);
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ => { if (hovered == k) hovered = -1; });
            trig.triggers.Add(enter); trig.triggers.Add(exit);
            return t;
        }
    }
}
