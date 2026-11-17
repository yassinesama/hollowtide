using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The card buttons and their keys (CardKeyPlan holds the table). Bind puts the keycap on the button's corner and listens;
    // Fire clicks the first shown button whose key went down this frame.
    public static class CardKeys
    {
        static readonly List<(Button b, KeyCode code)> bound = new List<(Button, KeyCode)>();

        public static void Bind(Button b, string key)
        {
            if (b == null || string.IsNullOrEmpty(key)) return;
            Keycap(b.transform, key);
            var code = CodeOf(key);
            if (code != KeyCode.None) bound.Add((b, code));
        }

        public static KeyCode CodeOf(string key)
        {
            if (key == null || key.Length != 1) return KeyCode.None;
            char c = char.ToUpperInvariant(key[0]);
            if (c >= '0' && c <= '9') return KeyCode.Alpha0 + (c - '0');
            if (c >= 'A' && c <= 'Z') return KeyCode.A + (c - 'A');
            return KeyCode.None;
        }

        // The small dark key on the button's top right corner, gold letters, as the bar's letters are drawn.
        public static void Keycap(Transform button, string key)
        {
            var back = UiKit.Image("keycap", button, new Color(0f, 0f, 0f, 0.75f));
            back.raycastTarget = false;
            back.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-1, -1), new Vector2(Mathf.Max(12f, 6f * key.Length + 6f), 12f));
            var t = UiKit.Label("k", back.transform, key, 9, new Color(1f, 0.83f, 0.3f), TextAnchor.MiddleCenter, true);
            t.raycastTarget = false;
            t.rectTransform.Fill();
        }

        // Every frame while a card is open and no tool is in hand. True when a card button was clicked by its key.
        public static bool Fire()
        {
            bound.RemoveAll(x => x.b == null);
            foreach (var (b, code) in bound)
            {
                if (!b.gameObject.activeInHierarchy || !b.interactable) continue;
                bool down = Input.GetKeyDown(code) || (code > KeyCode.Alpha0 && code <= KeyCode.Alpha9 && Input.GetKeyDown(KeyCode.Keypad0 + (code - KeyCode.Alpha0)));
                if (!down) continue;
                b.onClick.Invoke();
                return true;
            }
            return false;
        }
    }
}
