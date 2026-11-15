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
            root.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-8, -100), new Vector2(Wide, 40));
            back.raycastTarget = false;
            On = PlayerPrefs.GetInt(PerfPlan.PrefKey, 0) == 1;
            BuildDrawing();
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
            float linesH = shown.Count * 20 + 10;
            drawRoot.anchoredPosition = new Vector2(0, -linesH);
            RefreshDrawing();
            root.sizeDelta = new Vector2(Wide, linesH + DrawingHeight);
        }

        // ----- the Drawing block (15 Nov): every drawing step on or off in any mix, or one hidden picture alone, the frame
        // time big beside them and one plain line on the step under the pointer (or the last one clicked). World owns the
        // steps and their labels (LookHooks); before it fills them, its lists show greyed. Nothing is saved between launches.
        // Three buttons a row and the plain line near the top (15 Nov, world's 12:58 pictures: the panel ran under the minimap).
        const float Wide = 420f, Gap = 4f, BtnW = (Wide - 20f - 2 * Gap) / 3f, BtnH = 24f, WordsH = 48f;
        static readonly Color OnBack = new Color(0.2f, 0.52f, 0.26f, 1f), OffBack = new Color(0.25f, 0.21f, 0.17f, 1f), NoBack = new Color(0.2f, 0.18f, 0.16f, 0.6f);
        RectTransform drawRoot;
        Text drawNumbers, drawWords, switchHeading, viewHeading;
        float DrawingHeight;
        sealed class Slot { public Button button; public Image back; public Text text; public string id, label; public bool on, can; public bool choice; public string value, choiceLabel; }
        sealed class ChoiceRow { public Text heading; public readonly List<Slot> slots = new List<Slot>(); }
        readonly List<ChoiceRow> choiceRows = new List<ChoiceRow>();
        static readonly List<(string id, string label, List<(string value, string label)> options, string current)> DefaultChoices = new List<(string, string, List<(string, string)>, string)>
        {
            (DrawPlan.ShadowReach, "How far shadows reach", new List<(string, string)> { ("30", "30 m (as today)"), ("50", "50 m"), ("70", "70 m") }, "30"),
        };
        readonly List<Slot> switchSlots = new List<Slot>(), viewSlots = new List<Slot>();
        Slot clicked, hover;
        bool clickedSwitch, hoverSwitch, hoverNumbers;
        public string DrawWords => drawWords != null ? drawWords.text : null;   // shots
        public string DrawNumbers => drawNumbers != null ? drawNumbers.text : null;   // shots
        public int GreyedButtons { get { int n = 0; foreach (var l in new[] { switchSlots, viewSlots }) foreach (var d in l) if (d.button.gameObject.activeSelf && !d.button.interactable) n++; return n; } }   // shots
        public int DrawButtons { get { int n = 0; foreach (var l in new[] { switchSlots, viewSlots }) foreach (var d in l) if (d.button.gameObject.activeSelf) n++; return n; } }   // shots

        void BuildDrawing()
        {
            var go = new GameObject("drawing block", typeof(RectTransform));
            drawRoot = (RectTransform)go.transform;
            drawRoot.SetParent(root, false);
            drawRoot.anchorMin = drawRoot.anchorMax = drawRoot.pivot = new Vector2(0, 1);
            var title = UiKit.Label("drawing title", drawRoot, "Drawing", 15, UiKit.Gold, TextAnchor.MiddleLeft, true);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(10, -4), new Vector2(Wide - 20, 20));
            drawNumbers = UiKit.Label("drawing numbers", drawRoot, "", 22, UiKit.Text, TextAnchor.MiddleLeft, true);
            drawNumbers.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(10, -26), new Vector2(Wide - 20, 28));
            drawNumbers.raycastTarget = true;
            drawNumbers.resizeTextForBestFit = true; drawNumbers.resizeTextMinSize = 14; drawNumbers.resizeTextMaxSize = 22;   // "1098 draw calls" clipped at 22
            Hover(drawNumbers.gameObject, () => { hoverNumbers = true; }, () => { hoverNumbers = false; });
            switchHeading = Heading("On or off, any mix");
            viewHeading = Heading("Show only");
            drawWords = UiKit.Label("drawing words", drawRoot, "", 13, UiKit.TextDim, TextAnchor.UpperLeft);
            drawWords.horizontalOverflow = HorizontalWrapMode.Wrap; drawWords.verticalOverflow = VerticalWrapMode.Truncate;
            drawWords.resizeTextForBestFit = true; drawWords.resizeTextMinSize = 10; drawWords.resizeTextMaxSize = 13;   // a long line shrinks, never spills on the buttons
            RefreshDrawing();
        }

        Text Heading(string words)
        {
            var h = UiKit.Label("drawing heading", drawRoot, words, 12, UiKit.TextDim, TextAnchor.MiddleLeft);
            return h;
        }

        void Hover(GameObject go, System.Action enter, System.Action exit)
        {
            var trig = go.GetComponent<EventTrigger>() ?? go.AddComponent<EventTrigger>();
            var e = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            e.callback.AddListener(_ => { enter(); RefreshDrawing(); });
            var x = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            x.callback.AddListener(_ => { exit(); RefreshDrawing(); });
            trig.triggers.Add(e); trig.triggers.Add(x);
        }

        Slot NewSlot(List<Slot> into, bool isSwitch)
        {
            var slot = new Slot();
            var b = UiKit.Button("drawing " + (isSwitch ? "switch " : "view ") + into.Count, drawRoot, "", 12, () => DrawClick(slot.id, isSwitch));
            slot.button = b; slot.back = b.GetComponent<Image>(); slot.text = b.GetComponentInChildren<Text>();
            slot.text.horizontalOverflow = HorizontalWrapMode.Wrap; slot.text.resizeTextForBestFit = true; slot.text.resizeTextMinSize = 9; slot.text.resizeTextMaxSize = 12;
            Hover(b.gameObject, () => { hover = slot; hoverSwitch = isSwitch; }, () => { if (hover == slot) hover = null; });
            into.Add(slot);
            return slot;
        }

        // A step with a few settings (shadow reach): one button a setting, the one in use in gold.
        float LayChoices(float y)
        {
            var list = LookHooks.Choices?.Invoke();
            bool fromWorld = list != null && LookHooks.Choose != null;
            var rows = list ?? DefaultChoices;
            while (choiceRows.Count < rows.Count) choiceRows.Add(new ChoiceRow { heading = Heading("") });
            for (int r = 0; r < choiceRows.Count; r++)
            {
                var row = choiceRows[r];
                bool used = r < rows.Count;
                row.heading.gameObject.SetActive(used);
                if (!used) { foreach (var d in row.slots) d.button.gameObject.SetActive(false); continue; }
                var (id, label, options, current) = rows[r];
                row.heading.text = label;
                row.heading.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(10, -y), new Vector2(Wide - 20, 16));
                y += 18f;
                int n = options != null ? options.Count : 0;
                while (row.slots.Count < n)
                {
                    var slot = new Slot { choice = true };
                    var b = UiKit.Button("drawing choice " + r + " " + row.slots.Count, drawRoot, "", 12, () => DrawChoose(slot.id, slot.value));
                    slot.button = b; slot.back = b.GetComponent<Image>(); slot.text = b.GetComponentInChildren<Text>();
                    Hover(b.gameObject, () => { hover = slot; }, () => { if (hover == slot) hover = null; });
                    row.slots.Add(slot);
                }
                float w = n > 0 ? (Wide - 20 - Gap * (n - 1)) / n : 0f;
                for (int i = 0; i < row.slots.Count; i++)
                {
                    var d = row.slots[i];
                    bool on = i < n;
                    d.button.gameObject.SetActive(on);
                    if (!on) continue;
                    d.id = id; d.choiceLabel = label; d.value = options[i].value; d.label = options[i].label;
                    d.can = fromWorld; d.on = d.can && options[i].value == current;
                    d.button.GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(10 + i * (w + Gap), -y), new Vector2(w, BtnH));
                    d.button.interactable = d.can;
                    d.text.text = d.label;
                    d.text.color = !d.can ? UiKit.TextDim : d.on ? Color.white : UiKit.Text;
                    d.back.color = !d.can ? NoBack : d.on ? OnBack : OffBack;
                }
                y += BtnH + Gap + 4f;
            }
            return y;
        }

        // A setting picked: world's Choose with the choice and the setting.
        public void DrawChoose(string id, string value)
        {
            Slot slot = null;
            foreach (var row in choiceRows) foreach (var d in row.slots) if (d.id == id && d.value == value && d.button.gameObject.activeSelf) slot = d;
            if (slot == null || !slot.can) return;
            clicked = slot;
            LookHooks.Choose?.Invoke(id, value);
            Debug.Log("ui: drawing, " + id + " " + value);
            RefreshDrawing();
        }

        // A click: a switch flips, a view replaces the game ("normal" puts the game back).
        public void DrawClick(string id, bool isSwitch)
        {
            var slot = (isSwitch ? switchSlots : viewSlots).Find(x => x.id == id && x.button.gameObject.activeSelf);
            if (slot == null || !slot.can) return;
            clicked = slot; clickedSwitch = isSwitch;
            if (isSwitch) { LookHooks.Set?.Invoke(id, !slot.on); Debug.Log("ui: drawing, " + id + (slot.on ? " off" : " on")); }
            else { LookHooks.Show?.Invoke(id); Debug.Log("ui: drawing, show only " + id); }
            RefreshDrawing();
        }

        // Lays the buttons out from world's lists (or the greyed defaults) and fills the numbers and the plain line.
        void RefreshDrawing()
        {
            if (drawRoot == null) return;
            float ms = LookHooks.FrameMs != null ? LookHooks.FrameMs() : frames.Average;
            drawNumbers.text = DrawPlan.Numbers(ms, LookHooks.DrawCalls != null ? LookHooks.DrawCalls() : 0);
            var lv = PerfPlan.Frame(ms);
            drawNumbers.color = lv == PerfPlan.Level.Red ? UiKit.Bad : lv == PerfPlan.Level.Orange ? UiKit.Flame : UiKit.Text;
            var switches = LookHooks.Switches?.Invoke();
            // The frame cap first (world, 15 Nov): under it the time sits at 16.7 ms whatever else is off.
            if (switches != null) { int cap = switches.FindIndex(x => x.id == DrawPlan.FrameCap); if (cap > 0) { var c = switches[cap]; switches.RemoveAt(cap); switches.Insert(0, c); } }
            var views = LookHooks.Views?.Invoke();
            string showing = LookHooks.Showing != null ? LookHooks.Showing() : DrawPlan.Normal;
            drawWords.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(10, -56), new Vector2(Wide - 20, WordsH));
            float y = 56f + WordsH + 4f;
            y = Lay(switchHeading, switchSlots, true, y, switches != null, i => switches != null ? (switches[i].id, switches[i].label, switches[i].on) : (DrawPlan.DefaultSwitches[i].id, DrawPlan.DefaultSwitches[i].label, false),
                switches != null ? switches.Count : DrawPlan.DefaultSwitches.Length, LookHooks.Set != null);
            y = LayChoices(y);
            y = Lay(viewHeading, viewSlots, false, y, views != null, i => views != null ? (views[i].id, views[i].label, views[i].id == showing) : (DrawPlan.DefaultViews[i].id, DrawPlan.DefaultViews[i].label, false),
                views != null ? views.Count : DrawPlan.DefaultViews.Length, LookHooks.Show != null);
            if (hover != null && !hover.button.gameObject.activeSelf) hover = null;
            if (clicked != null && !clicked.button.gameObject.activeSelf) clicked = null;
            var about = hover ?? clicked;
            bool aboutSwitch = hover != null ? hoverSwitch : clickedSwitch;
            drawWords.text = hoverNumbers ? DrawPlan.NumbersTip
                : about != null && about.choice ? DrawPlan.ChoiceLine(about.id, about.choiceLabel) + (about.can ? "" : DrawPlan.NotYet)
                : about != null ? DrawPlan.Words(about.id, about.label, aboutSwitch) + (about.can ? "" : DrawPlan.NotYet)
                : DrawPlan.Hint;
            DrawingHeight = y + 4f;
            drawRoot.sizeDelta = new Vector2(Wide, DrawingHeight);
        }

        float Lay(Text heading, List<Slot> slots, bool isSwitch, float y, bool fromWorld, System.Func<int, (string id, string label, bool on)> at, int count, bool canSend)
        {
            heading.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(10, -y), new Vector2(Wide - 20, 16));
            y += 18f;
            while (slots.Count < count) NewSlot(slots, isSwitch);
            for (int i = 0; i < slots.Count; i++)
            {
                var d = slots[i];
                bool used = i < count;
                d.button.gameObject.SetActive(used);
                if (!used) continue;
                var (id, label, on) = at(i);
                d.id = id; d.label = label; d.can = fromWorld && canSend; d.on = d.can && on;
                d.button.GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(10 + (i % 3) * (BtnW + Gap), -y - (i / 3) * (BtnH + Gap)), new Vector2(BtnW, BtnH));
                d.button.interactable = d.can;
                d.text.text = label;
                d.text.color = !d.can ? UiKit.TextDim : d.on ? Color.white : UiKit.Text;
                d.back.color = !d.can ? NoBack : d.on ? OnBack : OffBack;
            }
            return y + ((count + 2) / 3) * (BtnH + Gap) + 4f;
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
