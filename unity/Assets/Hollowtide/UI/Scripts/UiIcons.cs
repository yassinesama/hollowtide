using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The icon table: one picture per building, item and enemy kind, rendered once from the real
    // models by shift-world's editor script into UI/Resources/Icons/<Buildings|Items|Enemies>/<kind>.png.
    // Every place that shows a kind (bar, tooltips, admin panel, counters, pile, hero stack, load
    // menu, dusk preview) asks here. A kind with no picture of its own shows the "?" tile (Icons/unknown.png; 16 Nov,
    // Yassine: "placeholder should be ?", never another thing's picture) and logs one warning. Damage types (fire, frost)
    // are not things: they keep their coloured square.
    public static class UiIcons
    {
        public enum Group { Buildings, Items, Enemies, Tech, Units, Damage, Controls }   // Controls: the UI's own drawn glyphs, Icons/Controls/<name> (16 Nov)   // Damage: Icons/Damage/<kind> (fire, frost...), coloured square until drawn (14 Nov)   // Units: Icons/Units/<kind> (content, 9 Nov)   // Tech: the ember tree, Icons/Tech/<id> (content, 8 Nov)

        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
        static readonly HashSet<string> warned = new HashSet<string>();

        // warn false: a picture that may not exist yet (an upgrade step's own model), no warning when it does not.
        public static Sprite Get(Group group, string kind, bool warn = true)
        {
            if (string.IsNullOrEmpty(kind)) return null;
            string key = group + "/" + kind;
            if (cache.TryGetValue(key, out var s)) return s;
            s = Resources.Load<Sprite>("Icons/" + key);
            cache[key] = s;
            if (s == null && warn && warned.Add(key)) Debug.LogWarning("UI icon missing: Icons/" + key + ".png, showing the ? tile");
            return s;
        }

        static Sprite unknown;
        static bool unknownLoaded;
        // The "?" tile, null only if its file is gone.
        public static Sprite Unknown
        {
            get
            {
                if (!unknownLoaded) { unknown = Resources.Load<Sprite>("Icons/unknown"); unknownLoaded = true; }
                return unknown;
            }
        }

        // Puts the kind's picture on an Image, or the plain square (or disc) in its colour.
        public static void Apply(Image img, Group group, string kind, Color fallback, Sprite fallbackShape = null)
        {
            var s = Get(group, kind);
            if (s == null && group != Group.Damage && !string.IsNullOrEmpty(kind)) s = Unknown;
            if (s != null)
            {
                img.sprite = s;
                img.preserveAspect = true;
                var white = Color.white; white.a = fallback.a;
                img.color = white;
                var edge = img.GetComponent<Outline>();
                if (edge != null) edge.enabled = false;   // the picture carries its own outline
            }
            else
            {
                img.sprite = fallbackShape != null ? fallbackShape : UiKit.White;
                img.preserveAspect = false;
                img.color = fallback;
            }
        }
    }
}
