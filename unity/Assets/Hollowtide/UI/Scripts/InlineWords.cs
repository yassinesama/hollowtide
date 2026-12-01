using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // A line of words and icons that wraps at its width (19 Nov, Yassine: item and building names as their icons): "{wood}" in a
    // line is the wood picture on the card's icon tile, which names itself under the pointer. Every panel's line uses it.
    public sealed class InlineWords
    {
        readonly int Size;
        readonly float IconS, LineH;
        public readonly RectTransform Root;
        readonly UiCatalog catalog;
        readonly List<Text> words = new List<Text>();
        readonly List<UiLook.Tile> icons = new List<UiLook.Tile>();
        readonly List<string> iconNames = new List<string>();
        readonly List<(Image back, Text label)> keycaps = new List<(Image, Text)>();
        // 30 Nov: a building named in the line shows its keys after its icon (the step card and the advice); off for a line too small for them.
        public bool KeysBeside = true;
        string laidFor; float laidWidth, height; bool laidDone;
        public string Plain { get; private set; } = "";

        public Color Colour = UiKit.Text;
        public TextAnchor Align = TextAnchor.UpperLeft;   // MiddleCenter: each line centred in the width
        // FTT-475 (his rule 28 Nov): the icon beside its word, "[wood] wood", not in its place. The step card sets it; other lines keep the icon alone.
        public bool NameBeside;

        public InlineWords(RectTransform parent, UiCatalog catalog, int size)
        {
            this.catalog = catalog;
            Size = size; IconS = Mathf.Round(size * 1.65f); LineH = Mathf.Round(size * 1.9f);
            Root = UiKit.Rect("line", parent);
        }

        // Forget the last layout (a colour or alignment change).
        public void Dirty() => laidFor = null;

        bool IsItem(string id) => catalog.IsItem(id);
        public string Name(string id)
        {
            if (IsItem(id)) return catalog.ItemName(id);
            string shown = ContentData.Traits(id).displayName;   // a monster's, building's, wall's or gate's shown name
            if (catalog.IsEnemy(id) && !string.IsNullOrEmpty(shown)) return shown;
            var r = catalog.Row(id);
            if (r != null && !string.IsNullOrEmpty(r.label)) return r.label;
            return !string.IsNullOrEmpty(shown) ? shown : id.Replace('_', ' ');
        }

        // A building's keys: its two numbers ("1 then 1"), else its own letter; none for an item, a monster or a kind with no key.
        string[] KeysOf(string id)
        {
            if (IsItem(id) || catalog.IsEnemy(id) || catalog.Row(id) == null) return null;
            string chord = catalog.ChordOf(id);
            if (!string.IsNullOrEmpty(chord)) return chord.Split(new[] { " then " }, System.StringSplitOptions.None);
            string key = BarKeyMap.KeyOf(id);
            return key == null ? null : new[] { key };
        }

        public float Layout(string text, float width, bool done)
        {
            if (text == laidFor && Mathf.Approximately(width, laidWidth) && done == laidDone) return height;
            laidFor = text; laidWidth = width; laidDone = done;
            Plain = StepLinePlan.Plain(text, Name);
            foreach (var w in words) w.gameObject.SetActive(false);
            foreach (var t in icons) t.rect.gameObject.SetActive(false);
            foreach (var k in keycaps) k.back.gameObject.SetActive(false);
            int usedW = 0, usedI = 0, usedK = 0;
            float x = 0f, y = 0f, space = Size * 0.3f;
            var colour = done ? UiLook.Muted : Colour;
            var row = new List<(RectTransform rt, float x)>();
            void EndRow(float rowW) { if (Align == TextAnchor.MiddleCenter) foreach (var (r, x0) in row) r.anchoredPosition += new Vector2((width - rowW) / 2f, 0f); row.Clear(); }
            var pieces = StepLinePlan.Pieces(text);
            if (NameBeside) pieces = StepLinePlan.WithNames(pieces, Name);
            if (KeysBeside) pieces = StepLinePlan.WithKeys(pieces, KeysOf);
            foreach (var p in pieces)
            {
                RectTransform rt; float w;
                if (p.key)
                {
                    if (usedK == keycaps.Count)
                    {
                        // 1 Dec (his ask, a picture of a grey keyboard key): a light grey key with a dark letter and a darker lip under it,
                        // so it reads as a key on the dark card (the dark key it was looked like plain text).
                        var back = UiKit.Image("keycap", Root, new Color(0.80f, 0.80f, 0.78f, 1f));
                        var lip = back.gameObject.AddComponent<Shadow>();
                        lip.effectColor = new Color(0.45f, 0.45f, 0.43f, 1f);
                        lip.effectDistance = new Vector2(0f, -2f);
                        back.gameObject.AddComponent<Outline>().effectColor = new Color(0.35f, 0.35f, 0.33f, 0.9f);
                        var label = UiLook.Label("key", back.transform, "", Mathf.RoundToInt(Size * 0.8f), new Color(0.13f, 0.13f, 0.13f), TextAnchor.MiddleCenter);
                        label.rectTransform.Place(Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                        keycaps.Add((back, label));
                    }
                    var cap = keycaps[usedK++];
                    cap.label.text = p.text;
                    cap.back.gameObject.SetActive(true);
                    rt = cap.back.rectTransform; w = Mathf.Max(IconS * 0.8f, cap.label.preferredWidth + Size * 0.6f);
                }
                else if (p.icon)
                {
                    if (usedI == icons.Count)
                    {
                        var tile = UiLook.MakeTile(Root, IconS);
                        tile.fill.raycastTarget = true;   // the tip needs the pointer
                        int k = icons.Count;
                        iconNames.Add("");
                        UiKit.AddTip(tile.rect.gameObject, () => iconNames[k]);
                        icons.Add(tile);
                    }
                    var t = icons[usedI];
                    iconNames[usedI] = Name(p.text);
                    usedI++;
                    UiIcons.Apply(t.pic, IsItem(p.text) ? UiIcons.Group.Items : catalog.IsEnemy(p.text) ? UiIcons.Group.Enemies : UiIcons.Group.Buildings, p.text, UiKit.Gold);
                    t.rect.gameObject.SetActive(true);
                    rt = t.rect; w = IconS;
                }
                else
                {
                    if (usedW == words.Count) words.Add(UiLook.Label("word", Root, "", Size, Colour, TextAnchor.MiddleLeft));
                    var t = words[usedW++];
                    t.text = p.text; t.color = colour;
                    t.gameObject.SetActive(true);
                    w = t.preferredWidth;
                    rt = t.rectTransform;
                }
                float gap = x > 0f && !p.glued ? space : 0f;
                if (x > 0f && !p.glued && x + gap + w > width) { EndRow(x); x = 0f; y -= LineH; gap = 0f; }
                rt.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(x + gap, y - LineH / 2f), new Vector2(w, p.icon ? IconS : p.key ? IconS * 0.8f : LineH));
                x += gap + w;
            }
            height = -y + LineH;
            Root.sizeDelta = new Vector2(width, height);
            return height;
        }
    }
}
