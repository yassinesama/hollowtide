using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The saved stamps: a small list beside the bar while the stamp tool is in hand. Save keeps the stamp
    // in hand under the next free name, no typing needed, a click takes a saved one, x throws it away.
    // They live on the player's machine, up to twelve, one JSON string each, never in the save game.
    public class StampPanel
    {
        public const int Max = 12;
        const string NamesKey = "hollowtide.stamps";
        const float RowH = 30f, Width = 190f;

        readonly RectTransform root;
        readonly Button save;
        readonly List<GameObject> rows = new List<GameObject>();
        readonly PlacementTool placement;
        List<string> names;
        bool dirty = true;

        public StampPanel(Transform parent, PlacementTool placement)
        {
            this.placement = placement;
            root = UiKit.Framed("Stamps", parent, UiKit.Panel).rectTransform;
            root.GetComponent<Image>().raycastTarget = true;
            save = UiKit.Button("save stamp", root, "Save this stamp", 13, Save);
            save.GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(8, -8), new Vector2(Width - 16f, RowH - 4f));
            names = Names();
        }

        static List<string> Names()
        {
            var list = new List<string>();
            try
            {
                var text = PlayerPrefs.GetString(NamesKey, "");
                foreach (var n in text.Split('\n')) if (n.Length > 0) list.Add(n);
            }
            catch (System.Exception e) { Debug.LogWarning("[ui] saved stamps unreadable: " + e.Message); }
            return list;
        }

        void Keep()
        {
            PlayerPrefs.SetString(NamesKey, string.Join("\n", names));
            PlayerPrefs.Save();
            dirty = true;
        }

        void Save()
        {
            var stamp = placement.Stamp;
            if (stamp == null || names.Count >= Max) return;
            int i = 1;
            while (names.Contains("Stamp " + i)) i++;
            stamp.name = "Stamp " + i;
            PlayerPrefs.SetString(NamesKey + "." + stamp.name, JsonUtility.ToJson(stamp));
            names.Add(stamp.name);
            Keep();
        }

        void Take(string name)
        {
            var json = PlayerPrefs.GetString(NamesKey + "." + name, "");
            if (json.Length == 0) return;
            placement.Hold(JsonUtility.FromJson<Blueprint>(json));
        }

        void Forget(string name)
        {
            PlayerPrefs.DeleteKey(NamesKey + "." + name);
            names.Remove(name);
            Keep();
        }

        void Build()
        {
            foreach (var r in rows) Object.Destroy(r);
            rows.Clear();
            for (int i = 0; i < names.Count; i++)
            {
                string n = names[i];
                float y = -8f - RowH * (i + 1);
                var pick = UiKit.Button("stamp " + i, root, n, 13, () => Take(n));
                pick.GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(8, y), new Vector2(Width - 50f, RowH - 4f));
                var drop = UiKit.Button("forget " + i, root, "x", 13, () => Forget(n));
                drop.GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(Width - 38f, y), new Vector2(30f, RowH - 4f));
                rows.Add(pick.gameObject); rows.Add(drop.gameObject);
            }
            root.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(8, 40), new Vector2(Width, 16f + RowH * (names.Count + 1)));
            dirty = false;
        }

        public void Refresh()
        {
            bool on = placement.Active && placement.Row.mode == PlaceMode.Stamp;
            root.gameObject.SetActive(on);
            if (!on) return;
            if (dirty) Build();
            save.interactable = placement.Stamp != null && names.Count < Max;
        }
    }
}
