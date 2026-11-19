using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The polished look (18 Nov, Yassine: "I want it pretty like that"): one language for every card, bar and page. A calm dark
    // panel with a thin light line inside its edge and small ember diamonds in the corners; a title plate; section headers with
    // rules either side; item, building, monster and boost pictures on the same rounded dark tile; small count badges. Titles in
    // Marcellus SC, numbers and text in Fira Sans (both SIL Open Font License, Resources/Fonts). Our own colours: night ink, a
    // parchment line, ember and gold.
    public static class UiLook
    {
        public static readonly Color Ink = new Color(0.1f, 0.095f, 0.115f, 0.97f);       // the panel
        public static readonly Color InkDeep = new Color(0.065f, 0.06f, 0.075f, 0.98f);  // plates and boxes
        public static readonly Color Line = new Color(0.84f, 0.78f, 0.62f, 0.55f);       // the thin parchment line
        public static readonly Color Ember = new Color(0.95f, 0.55f, 0.2f, 1f);          // the corner diamonds
        public static readonly Color TileFill = new Color(0.17f, 0.16f, 0.19f, 1f);
        public static readonly Color TileEdge = new Color(0.32f, 0.3f, 0.34f, 1f);
        public static readonly Color Muted = new Color(0.68f, 0.64f, 0.58f, 1f);
        public static readonly Color Bar = new Color(0.36f, 0.66f, 0.52f, 1f);

        static Font display, body;
        public static Font Display => display != null ? display : (display = Resources.Load<Font>("Fonts/MarcellusSC-Regular") ?? UiKit.Font);
        public static Font Body => body != null ? body : (body = Resources.Load<Font>("Fonts/FiraSans-SemiBold") ?? UiKit.Font);

        static Sprite rounded, ring;
        // A rounded square, nine sliced, for tiles, badges and bars.
        public static Sprite Rounded => rounded != null ? rounded : (rounded = RoundSprite(false));
        // The same shape as a 3 px outline, for the framed tile.
        public static Sprite Ring => ring != null ? ring : (ring = RoundSprite(true));

        static Sprite RoundSprite(bool outline)
        {
            const int n = 48, r = 12;
            var tex = new Texture2D(n, n) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, r, n - r), cy = Mathf.Clamp(y + 0.5f, r, n - r);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    float a = Mathf.Clamp01(r - d + 0.5f);
                    if (outline)
                    {
                        float inner = Mathf.Min(Mathf.Min(x + 0.5f, n - x - 0.5f), Mathf.Min(y + 0.5f, n - y - 0.5f));
                        bool corner = (x + 0.5f < r || x + 0.5f > n - r) && (y + 0.5f < r || y + 0.5f > n - r);
                        a = corner ? Mathf.Clamp01(r - d + 0.5f) * Mathf.Clamp01(d - (r - 3f) + 0.5f) : Mathf.Clamp01(3.5f - inner);
                    }
                    px[y * n + x] = new Color(1, 1, 1, a);   // (rounded tile and ring)
                }
            tex.SetPixels(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r + 2, r + 2, r + 2, r + 2));
        }

        public static Image Round(string name, Transform parent, Color color, bool outline = false)
        {
            var img = UiKit.Image(name, parent, color, outline ? Ring : Rounded);
            img.type = Image.Type.Sliced;
            img.raycastTarget = false;
            return img;
        }

        public static Text Label(string name, Transform parent, string text, int size, Color color, TextAnchor align, bool title = false)
        {
            var t = UiKit.Label(name, parent, text, size, color, align, false);
            t.font = title ? Display : Body;
            t.raycastTarget = false;
            return t;
        }

        // Four thin lines inset from a rect's edge.
        public static void Lines(RectTransform rt, Color color, float inset, float thick = 1.5f)
        {
            void L(string n, Vector2 min, Vector2 max, Vector2 pos, Vector2 size)
            {
                var i = UiKit.Image(n, rt, color); i.raycastTarget = false;
                i.rectTransform.Place(min, max, new Vector2(0.5f, 0.5f), pos, size);
            }
            L("line top", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -inset), new Vector2(-2 * inset, thick));
            L("line bottom", new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, inset), new Vector2(-2 * inset, thick));
            L("line left", new Vector2(0, 0), new Vector2(0, 1), new Vector2(inset, 0), new Vector2(thick, -2 * inset));
            L("line right", new Vector2(1, 0), new Vector2(1, 1), new Vector2(-inset, 0), new Vector2(thick, -2 * inset));
        }

        static void Diamond(Transform parent, Vector2 anchor, Vector2 at, float size, Color c)
        {
            var d = UiKit.Image("diamond", parent, c); d.raycastTarget = false;
            d.rectTransform.Place(anchor, anchor, new Vector2(0.5f, 0.5f), at, new Vector2(size, size));
            d.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
        }

        // A warning on the card look: the same ink, warmed to ember (an advice that a rift woke, a red alert).
        public static readonly Color WarnInk = new Color(0.30f, 0.08f, 0.05f, 0.98f);

        // The card's trimmings on any rect: the thin parchment line and the ember diamonds, small for a slim bar.
        public static void Trim(RectTransform rt, bool slim)
        {
            float inset = slim ? 3f : 6f;
            Lines(rt, Line, inset, slim ? 1f : 1.5f);
            if (slim)
            {
                Diamond(rt, new Vector2(0, 0.5f), new Vector2(inset, 0), 6f, Ember);
                Diamond(rt, new Vector2(1, 0.5f), new Vector2(-inset, 0), 6f, Ember);
                return;
            }
            foreach (var (a, p) in new[] { (new Vector2(0, 1), new Vector2(inset, -inset)), (new Vector2(1, 1), new Vector2(-inset, -inset)), (new Vector2(0, 0), new Vector2(inset, inset)), (new Vector2(1, 0), new Vector2(-inset, inset)) })
                Diamond(rt, a, p, 7f, Ember);
        }

        // The card look as an Image, for panels that colour or click their plate: a full card, or a slim bar (advice, toast, chip).
        public static Image Card(string name, Transform parent, bool slim = false)
        {
            var bg = UiKit.Image(name, parent, new Color(Ink.r, Ink.g, Ink.b, 1f));
            bg.raycastTarget = true;
            Trim(bg.rectTransform, slim);
            return bg;
        }

        // The card's fonts on a whole panel: big gold or bold titles in the display face, every other line in the body face.
        public static void Fonts(Transform root)
        {
            foreach (var t in root.GetComponentsInChildren<Text>(true))
            {
                bool head = t.fontSize >= 22 || (t.fontStyle == FontStyle.Bold && t.color == UiKit.Gold);
                t.font = head ? Display : Body;
                t.fontStyle = FontStyle.Normal;
            }
        }

        // The panel every card and page sits on.
        public static RectTransform Frame(string name, Transform parent)
        {
            var bg = UiKit.Image(name, parent, Ink);
            bg.raycastTarget = true;
            var rt = bg.rectTransform;
            Trim(rt, false);
            return rt;
        }

        // The title plate: a dark band with a double thin line, the name in capitals.
        public static Text TitlePlate(Transform parent, string text, float y, float h = 54f)
        {
            var plate = UiKit.Image("title plate", parent, InkDeep); plate.raycastTarget = false;
            plate.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(-36, h));
            Lines(plate.rectTransform, Line, 3f, 1.2f);
            Lines(plate.rectTransform, new Color(Line.r, Line.g, Line.b, 0.3f), 7f, 1f);
            var t = Label("title", plate.transform, (text ?? "").ToUpperInvariant(), 24, UiKit.Gold, TextAnchor.MiddleCenter, true);
            t.rectTransform.Fill();
            return t;
        }

        // A section header: the words in the middle, a rule either side.
        public static Text Section(Transform parent, string text, float y, float width, int size = 17, Color? color = null)
        {
            var t = Label("section " + text, parent, text, size, color ?? Muted, TextAnchor.MiddleCenter, true);
            t.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(width, 26));
            for (int s = -1; s <= 1; s += 2)
            {
                var r = UiKit.Image("rule", parent, Line); r.raycastTarget = false;
                r.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(s * (width / 2f - 30f), y - 13), new Vector2(width / 2f - 100f, 1.5f));
            }
            return t;
        }

        // A picture on its rounded dark tile; ring: the gold frame of the chosen one.
        public class Tile { public RectTransform rect; public Image fill, pic, ring; public Text badge; public Image badgeBack; }
        public static Tile MakeTile(Transform parent, float size)
        {
            var tile = new Tile();
            tile.fill = Round("tile", parent, TileFill);
            tile.rect = tile.fill.rectTransform;
            tile.rect.sizeDelta = new Vector2(size, size);
            var edge = Round("edge", tile.rect, TileEdge, true); edge.rectTransform.Fill();
            tile.pic = UiKit.Image("pic", tile.rect, Color.white); tile.pic.raycastTarget = false; tile.pic.preserveAspect = true;
            tile.pic.rectTransform.Fill(size * 0.07f);   // the picture fills its tile (18 Nov: they read small)
            tile.ring = Round("ring", tile.rect, UiKit.Gold, true); tile.ring.rectTransform.Fill(-3f); tile.ring.enabled = false;
            tile.badgeBack = Round("badge", tile.rect, InkDeep);
            tile.badgeBack.rectTransform.Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(4, -6), new Vector2(26, 17));
            tile.badge = Label("count", tile.badgeBack.transform, "", 11, UiKit.Text, TextAnchor.MiddleCenter);
            tile.badge.rectTransform.Fill();
            tile.badgeBack.gameObject.SetActive(false);
            return tile;
        }

        public static void Badge(Tile t, string text)
        {
            bool on = !string.IsNullOrEmpty(text);
            t.badgeBack.gameObject.SetActive(on);
            if (on) t.badge.text = text;
        }
    }
}
