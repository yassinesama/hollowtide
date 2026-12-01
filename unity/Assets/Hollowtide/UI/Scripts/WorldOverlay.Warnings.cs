using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.UI
{
    // 1 Dec (his words: "text like 'wood is going into the storehouse while the volley tower is empty' ... pollute a lot. Could you have a !
    // mark and when hovering you see the message. And maybe '! 2' like the count of warnings"): a building's warnings gather here during the
    // frame and show as one small "!" over it, with their count when more than one; the pointer on it opens every line.
    public partial class WorldOverlay
    {
        readonly List<(int id, Vector2 at, string line)> pendingWarn = new List<(int, Vector2, string)>();

        void Warn(int id, Vector2 at, string line) => pendingWarn.Add((id, at, line));

        void FlushWarnings()
        {
            float k = canvas.scaleFactor > 0 ? canvas.scaleFactor : 1f;
            Vector2 mouse = (Vector2)Input.mousePosition / k;
            var done = new HashSet<int>();
            foreach (var first in pendingWarn)
            {
                if (!done.Add(first.id)) continue;
                var lines = new List<string>();
                foreach (var x in pendingWarn) if (x.id == first.id) lines.Add(x.line);
                var w = warnings.Take();
                w.rect.anchoredPosition = first.at;
                // The small badge: the "!" circle, and the count beside it when there are two or more.
                w.text.text = lines.Count > 1 ? lines.Count.ToString() : "";
                var small = new Vector2(lines.Count > 1 ? 24f + w.text.preferredWidth + 6f : 24f, 22f);
                bool over = mouse.x >= first.at.x - small.x / 2f - 4f && mouse.x <= first.at.x + small.x / 2f + 4f
                         && mouse.y >= first.at.y - 4f && mouse.y <= first.at.y + small.y + 4f;
                if (!over) { w.rect.sizeDelta = small; continue; }
                w.text.text = string.Join("\n", lines);
                w.rect.sizeDelta = new Vector2(w.text.preferredWidth + 34f, 18f * lines.Count + 6f);
                w.rect.SetAsLastSibling();
            }
        }
    }
}
