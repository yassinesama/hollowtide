using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // Small helpers that build uGUI pieces in code, plus the house colours.
    // Warcraft 3 feel: dark stone panels, a thin gold edge, warm parchment text.
    public static class UiKit
    {
        public static readonly Color Panel = new Color(0.11f, 0.09f, 0.07f, 0.92f);
        public static readonly Color PanelLight = new Color(0.2f, 0.16f, 0.12f, 0.95f);
        public static readonly Color Gold = new Color(0.8f, 0.63f, 0.28f, 1f);
        public static readonly Color Text = new Color(0.96f, 0.9f, 0.76f, 1f);
        public static readonly Color TextDim = new Color(0.66f, 0.6f, 0.5f, 1f);
        public static readonly Color Bad = new Color(0.95f, 0.3f, 0.25f, 1f);
        public static readonly Color Good = new Color(0.45f, 0.85f, 0.35f, 1f);
        // A count's colour (CountPlan, 11 Nov): red short, green enough, amber full, plain otherwise.
        public static Color ToneColor(CountPlan.Tone t) => t == CountPlan.Tone.Short ? Bad : t == CountPlan.Tone.Enough ? Good : t == CountPlan.Tone.Full ? new Color(1f, 0.72f, 0.25f, 1f) : Text;
        public static readonly Color Flame = new Color(1f, 0.55f, 0.15f, 1f);
        public static readonly Color Gem = new Color(0.25f, 0.85f, 0.95f, 1f);

        static Font font;
        public static Font Font => font != null ? font : (font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        static Sprite white;
        // A plain white square, tinted by each Image.
        public static Sprite White
        {
            get
            {
                if (white != null) return white;
                var tex = new Texture2D(4, 4) { filterMode = FilterMode.Point };
                var px = new Color[16];
                for (int i = 0; i < 16; i++) px[i] = Color.white;
                tex.SetPixels(px); tex.Apply();
                return white = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
            }
        }

        static Sprite circle;
        // A soft edged white disc, for flames, suns and alarm badges.
        public static Sprite Circle
        {
            get
            {
                if (circle != null) return circle;
                const int n = 64;
                var tex = Painted(n, (x, y) => Mathf.Clamp01((1f - Vector2.Distance(new Vector2(x, y), new Vector2(n / 2f, n / 2f)) / (n / 2f)) * 12f));
                return circle = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
            }
        }

        // A white square picture n pixels a side, drawn by its see through part: alpha gets each pixel's middle (x, y).
        public static Texture2D Painted(int n, System.Func<float, float, float> alpha)
        {
            var tex = new Texture2D(n, n) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++) px[y * n + x] = new Color(1, 1, 1, alpha(x + 0.5f, y + 0.5f));
            tex.SetPixels(px); tex.Apply();
            return tex;
        }

        // Tells when the pointer comes over a thing and when it leaves (exit may be left out).
        public static void OnHover(GameObject go, System.Action enter, System.Action exit = null)
        {
            var trig = go.AddComponent<UnityEngine.EventSystems.EventTrigger>();
            void On(UnityEngine.EventSystems.EventTriggerType type, System.Action act)
            {
                var e = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = type };
                e.callback.AddListener(_ => act());
                trig.triggers.Add(e);
            }
            On(UnityEngine.EventSystems.EventTriggerType.PointerEnter, enter);
            if (exit != null) On(UnityEngine.EventSystems.EventTriggerType.PointerExit, exit);
        }

        // A gold arrow pointing down with a dark edge, its tip at the middle of arrow: a shaft and two half length barbs.
        public static void GoldArrow(RectTransform arrow, float width, float length)
        {
            void Stroke(float h, float turn)
            {
                var bar = Image("stroke", arrow, Gold);
                bar.raycastTarget = false;
                bar.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(width, h));
                bar.rectTransform.localRotation = Quaternion.Euler(0, 0, turn);
                var edge = bar.gameObject.AddComponent<Outline>();
                edge.effectColor = new Color(0, 0, 0, 0.95f); edge.effectDistance = new Vector2(2, -2);
            }
            Stroke(length, 0); Stroke(length / 2f, 40); Stroke(length / 2f, -40);
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.layer = 5; // UI
            return (RectTransform)go.transform;
        }

        // Anchors: min and max in 0..1 of the parent, then a pixel offset box.
        public static RectTransform Place(this RectTransform r, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            r.anchorMin = anchorMin; r.anchorMax = anchorMax; r.pivot = pivot;
            r.anchoredPosition = pos; r.sizeDelta = size;
            return r;
        }

        public static RectTransform Fill(this RectTransform r, float inset = 0f)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.pivot = new Vector2(0.5f, 0.5f);
            r.offsetMin = new Vector2(inset, inset); r.offsetMax = new Vector2(-inset, -inset);
            return r;
        }

        public static Image Image(string name, Transform parent, Color color, Sprite sprite = null)
        {
            var r = Rect(name, parent);
            var img = r.gameObject.AddComponent<Image>();
            img.sprite = sprite != null ? sprite : White;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        // A dark panel with a gold edge. Returns the inner area.
        public static Image Framed(string name, Transform parent, Color fill)
        {
            var edge = Image(name, parent, Gold);
            var inner = Image("fill", edge.transform, fill);
            inner.rectTransform.Fill(2f);
            return edge;
        }

        public static Text Label(string name, Transform parent, string text, int size, Color color, TextAnchor align = TextAnchor.MiddleCenter, bool bold = false)
        {
            var r = Rect(name, parent);
            var t = r.gameObject.AddComponent<Text>();
            t.font = Font; t.fontSize = size; t.color = color; t.alignment = align; t.text = text;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var sh = r.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0, 0, 0, 0.85f); sh.effectDistance = new Vector2(1.5f, -1.5f);
            return t;
        }

        // Called on every button press made with UiKit.Button, for the click sound.
        public static System.Action OnAnyClick;

        // click false: no click sound, for a button whose own sound comes from the game (the pause menu
        // opens and closes on the pause toggle, which plays Paused and Unpaused).
        // Pictures, not text (16 Nov, Yassine: "Stop with the text, have it as backup / tooltip hover"): a button shows a
        // picture and its words go to the tip. Tip is the words of the picture under the mouse (or the one just tapped on a
        // phone, for TipSeconds), read by HollowtideUI to show beside the pointer.
        public static string Tip { get; private set; }
        static float tipUntil;
        public const float TipSeconds = 2.5f;
        public static string TipNow => Tip != null && (tipUntil <= 0f || Time.unscaledTime < tipUntil) ? Tip : null;
        // Proof scenes: as if the pointer rested on a picture with these words (null: none).
        public static void ShowTip(string words) { Tip = words; tipUntil = 0f; }
        public static void AddTip(GameObject g, System.Func<string> words)
        {
            var trig = g.GetComponent<UnityEngine.EventSystems.EventTrigger>() ?? g.AddComponent<UnityEngine.EventSystems.EventTrigger>();
            void On(UnityEngine.EventSystems.EventTriggerType type, System.Action act) { var e = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = type }; e.callback.AddListener(_ => act()); trig.triggers.Add(e); }
            string shown = null;
            On(UnityEngine.EventSystems.EventTriggerType.PointerEnter, () => { shown = words(); Tip = shown; tipUntil = 0f; });
            On(UnityEngine.EventSystems.EventTriggerType.PointerExit, () => { if (Tip == shown && tipUntil <= 0f) Tip = null; });
            // A tap (no hover on a phone): the words stay a moment.
            On(UnityEngine.EventSystems.EventTriggerType.PointerDown, () => { if (Input.touchCount > 0) { shown = words(); Tip = shown; tipUntil = Time.unscaledTime + TipSeconds; } });
        }

        // The button's words hidden and a picture in their place (the words stay as the tip). Returns the picture.
        public static Image Picture(Button b, UiIcons.Group group, string kind, float pad = 4f)
        {
            var t = b.GetComponentInChildren<Text>();
            if (t != null) t.enabled = false;
            var img = Image("picture", b.transform, Color.white);
            img.raycastTarget = false;
            img.rectTransform.Fill(pad);
            UiIcons.Apply(img, group, kind, Color.gray);
            img.preserveAspect = true;
            return img;
        }

        public static Button Button(string name, Transform parent, string text, int size, System.Action onClick, bool click = true)
        {
            var bg = Framed(name, parent, PanelLight);
            bg.raycastTarget = true;
            var b = bg.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            var colors = b.colors;
            colors.highlightedColor = new Color(1f, 0.95f, 0.7f);
            colors.pressedColor = new Color(0.7f, 0.6f, 0.4f);
            b.colors = colors;
            if (click) b.onClick.AddListener(() => OnAnyClick?.Invoke());
            if (onClick != null) b.onClick.AddListener(() => onClick());
            if (text != null) Label("text", bg.transform, text, size, Text, TextAnchor.MiddleCenter, true).rectTransform.Fill();
            return b;
        }

        // One enemy in a wave row: a coloured disc and a count. A boss gets a bigger disc, a red
        // ring and the word BOSS over it. Returns the width it took, so the next one follows.
        public static float WaveIcon(Image icon, Image ring, Text count, Text bossTag, Color color, int n, bool boss, float x, float y, string kind = null)
        {
            float d = boss ? 30f : 20f;
            UiIcons.Apply(icon, UiIcons.Group.Enemies, kind, color, Circle);
            icon.rectTransform.anchoredPosition = new Vector2(x, y);
            icon.rectTransform.sizeDelta = new Vector2(d, d);
            ring.enabled = boss; bossTag.enabled = boss;
            if (boss)
            {
                ring.rectTransform.anchoredPosition = new Vector2(x - 3, y - 3);
                ring.rectTransform.sizeDelta = new Vector2(d + 6, d + 6);
                bossTag.rectTransform.anchoredPosition = new Vector2(x + d / 2f, y + d + 1);
            }
            count.text = n.ToString();
            count.rectTransform.anchoredPosition = new Vector2(x + d + 4, y);
            count.rectTransform.sizeDelta = new Vector2(30, d);
            return d + 4 + Mathf.Max(18, count.preferredWidth) + 12;
        }

        // Makes the four pieces WaveIcon moves, all anchored bottom left of the parent.
        public static void MakeWaveIcon(Transform parent, out Image icon, out Image ring, out Text count, out Text bossTag)
        {
            ring = Image("boss ring", parent, new Color(0.85f, 0.1f, 0.1f), Circle);
            ring.rectTransform.Place(Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(36, 36));
            icon = Image("enemy", parent, Color.white, Circle);
            icon.rectTransform.Place(Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(20, 20));
            count = Label("count", parent, "", 15, Text, TextAnchor.MiddleLeft, true);
            count.rectTransform.Place(Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(30, 20));
            bossTag = Label("boss", parent, "BOSS", 11, new Color(1f, 0.35f, 0.3f), TextAnchor.LowerCenter, true);
            bossTag.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(0.5f, 0), Vector2.zero, new Vector2(40, 14));
        }

        // A plain horizontal slider in the house colours.
        public static Slider Slider(Transform parent, float min, float max, System.Action<float> onChange)
        {
            var back = Image("slider", parent, new Color(0, 0, 0, 0.6f));
            back.raycastTarget = true;
            var fillArea = Rect("fill area", back.transform).Fill(2f);
            var fill = Image("fill", fillArea, Flame);
            fill.rectTransform.anchorMin = Vector2.zero; fill.rectTransform.anchorMax = new Vector2(0, 1); fill.rectTransform.sizeDelta = Vector2.zero;
            var handleArea = Rect("handle area", back.transform).Fill(0f);
            handleArea.offsetMin = new Vector2(6, 0); handleArea.offsetMax = new Vector2(-6, 0);
            var handle = Image("handle", handleArea, Gold, Circle);
            handle.rectTransform.sizeDelta = new Vector2(14, 0);
            handle.raycastTarget = true;
            var s = back.gameObject.AddComponent<Slider>();
            s.fillRect = fill.rectTransform; s.handleRect = handle.rectTransform; s.targetGraphic = handle;
            s.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            s.minValue = min; s.maxValue = max; s.wholeNumbers = true;
            s.onValueChanged.AddListener(v => onChange(v));
            return s;
        }

        public static string Clock(float seconds)
        {
            int s = Mathf.Max(0, Mathf.CeilToInt(seconds));
            return (s / 60) + ":" + (s % 60).ToString("00");
        }
    }
}
