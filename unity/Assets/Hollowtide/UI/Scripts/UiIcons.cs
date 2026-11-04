using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The icon table: one picture per building, item and enemy kind, rendered once from the real
    // models by shift-world's editor script into UI/Resources/Icons/<Buildings|Items|Enemies>/<kind>.png.
    // Every place that shows a kind (bar, tooltips, admin panel, counters, pile, hero stack, load
    // menu, dusk preview) asks here. A kind with no picture falls back to its coloured square and
    // logs one warning, so a missing icon is visible but never breaks the screen.
    public static class UiIcons
    {
        public enum Group { Buildings, Items, Enemies }

        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
        static readonly HashSet<string> warned = new HashSet<string>();

        public static Sprite Get(Group group, string kind)
        {
            if (string.IsNullOrEmpty(kind)) return null;
            string key = group + "/" + kind;
            if (cache.TryGetValue(key, out var s)) return s;
            s = Resources.Load<Sprite>("Icons/" + key);
            // The lumber camp and the mine were one "drill" until 4 Nov: its picture stands in until theirs exist.
            if (s == null && group == Group.Buildings && (kind == "lumber_camp" || kind == "mine")) s = Resources.Load<Sprite>("Icons/Buildings/drill");
            cache[key] = s;
            if (s == null && warned.Add(key)) Debug.LogWarning("UI icon missing: Icons/" + key + ".png, showing the coloured square");
            return s;
        }

        // Puts the kind's picture on an Image, or the plain square (or disc) in its colour.
        public static void Apply(Image img, Group group, string kind, Color fallback, Sprite fallbackShape = null)
        {
            var s = Get(group, kind);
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
