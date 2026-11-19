using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // A group of monsters (19 Nov, Yassine on the Range: "When I select a group of monsters, I want also to see them as a group and see
    // their face and hp so I can select the one losing something"): a box over monsters, or a double click on one, selects them;
    // the card shows one tile each, its picture and a life bar, the lowest life share first, live; a click opens that one's card, a
    // double click sends the camera there; the dead drop out; at most 30 tiles and "+N more". Rings at their feet in the world.
    public class EnemyGroupPanel
    {
        public const int MaxTiles = 30;
        const float TileS = 44f, Gap = 6f;
        const int PerRow = 6;
        readonly RectTransform root;
        readonly Text title, more;
        readonly List<(UiLook.Tile tile, Image life)> tiles = new List<(UiLook.Tile, Image)>();
        readonly int[] tileIds = new int[MaxTiles];
        readonly List<int> ids = new List<int>();
        readonly List<(int id, float share)> order = new List<(int, float)>();
        float sortedAt = -1f, clickAt = -1f;
        int clickId;
        public System.Action<int> OnPick;          // open that monster's card
        public System.Action<Vector2> OnFind;      // the camera there
        public bool Shown => root.gameObject.activeSelf;
        public IReadOnlyList<int> Ids => ids;
        public string Words { get; private set; } = "";   // shots

        // Top left under the strip, so a monster's card opened from it (bottom left) never sits on it.
        public EnemyGroupPanel(Transform parent)
        {
            var card = UiLook.Card("EnemyGroup", parent);
            root = card.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(8, -60), new Vector2(PerRow * (TileS + Gap) + 30f, 120));
            title = UiLook.Label("title", root, "", 18, UiKit.Gold, TextAnchor.UpperLeft, true);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(16, -10), new Vector2(-32, 24));
            more = UiLook.Label("more", root, "", 13, UiLook.Muted, TextAnchor.LowerRight);
            more.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-16, 8), new Vector2(-32, 18));
            for (int i = 0; i < MaxTiles; i++)
            {
                var t = UiLook.MakeTile(root, TileS);
                t.fill.raycastTarget = true;
                int slot = i;
                var b = t.rect.gameObject.AddComponent<Button>();
                b.targetGraphic = t.fill;
                b.onClick.AddListener(() => Clicked(slot));
                var back = UiLook.Round("life back", t.rect, UiLook.InkDeep);
                back.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 1), new Vector2(0, -2), new Vector2(-4, 5));
                var life = UiLook.Round("life", back.rectTransform, UiLook.Bar);
                life.rectTransform.anchorMin = Vector2.zero; life.rectTransform.anchorMax = Vector2.one;
                life.rectTransform.offsetMin = life.rectTransform.offsetMax = Vector2.zero;
                UiKit.AddTip(t.rect.gameObject, () => TipOf(slot));
                tiles.Add((t, life));
            }
            root.gameObject.SetActive(false);
        }

        UiState last;
        string TipOf(int slot)
        {
            if (last == null || tileIds[slot] == 0) return "";
            for (int i = 0; i < last.enemyCount; i++)
                if (last.enemies[i].id == tileIds[slot])
                {
                    var e = last.enemies[i];
                    var row = ContentData.Enemy(e.kind);
                    string n = row != null ? MiniJson.Str(row, "displayName") : null;
                    return (string.IsNullOrEmpty(n) ? e.kind : n) + ": " + Mathf.CeilToInt(e.hp) + " / " + Mathf.CeilToInt(e.maxHp);
                }
            return "";
        }

        void Clicked(int slot)
        {
            int id = tileIds[slot];
            if (id == 0) return;
            bool twice = id == clickId && Time.unscaledTime - clickAt < 0.35f;
            clickId = id; clickAt = Time.unscaledTime;
            if (twice && last != null) { for (int i = 0; i < last.enemyCount; i++) if (last.enemies[i].id == id) OnFind?.Invoke(last.enemies[i].pos); return; }
            OnPick?.Invoke(id);
        }

        public void Set(List<int> enemyIds)
        {
            ids.Clear(); ids.AddRange(enemyIds);
            sortedAt = -1f;
            if (ids.Count == 0) Clear();
        }

        public void Clear() { ids.Clear(); if (root.gameObject.activeSelf) root.gameObject.SetActive(false); Words = ""; }

        public void Refresh(UiState s, UiCatalog catalog, float top, float left)
        {
            last = s;
            if (ids.Count == 0) return;
            root.anchoredPosition = new Vector2(left, -top - 8f);
            // The dead drop out.
            ids.RemoveAll(id => { for (int i = 0; i < s.enemyCount; i++) if (s.enemies[i].id == id) return false; return true; });
            if (ids.Count == 0) { Clear(); return; }
            if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
            // Lowest life share first, sorted four times a second so the tiles do not jump every frame.
            if (Time.unscaledTime - sortedAt > 0.25f)
            {
                sortedAt = Time.unscaledTime;
                order.Clear();
                foreach (var id in ids)
                    for (int i = 0; i < s.enemyCount; i++)
                        if (s.enemies[i].id == id) { var e = s.enemies[i]; order.Add((id, e.maxHp > 0 ? e.hp / e.maxHp : 1f)); break; }
                order.Sort((a, b) => a.share.CompareTo(b.share));
            }
            int shown = Mathf.Min(MaxTiles, order.Count);
            for (int k = 0; k < MaxTiles; k++)
            {
                var (t, life) = tiles[k];
                bool on = k < shown;
                if (t.rect.gameObject.activeSelf != on) t.rect.gameObject.SetActive(on);
                tileIds[k] = on ? order[k].id : 0;
                if (!on) continue;
                t.rect.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(15 + (k % PerRow) * (TileS + Gap), -42 - (k / PerRow) * (TileS + Gap + 6)), new Vector2(TileS, TileS));
                for (int i = 0; i < s.enemyCount; i++)
                    if (s.enemies[i].id == tileIds[k])
                    {
                        var e = s.enemies[i];
                        UiIcons.Apply(t.pic, UiIcons.Group.Enemies, e.kind, catalog.EnemyColor(e.kind));
                        float f = e.maxHp > 0 ? Mathf.Clamp01(e.hp / e.maxHp) : 1f;
                        life.rectTransform.anchorMax = new Vector2(f, 1);
                        life.color = f > 0.6f ? UiLook.Bar : f > 0.3f ? UiKit.Flame : UiKit.Bad;
                        break;
                    }
            }
            title.text = ids.Count == 1 ? "1 monster" : ids.Count + " monsters";
            more.text = ids.Count > MaxTiles ? "+" + (ids.Count - MaxTiles) + " more" : "";
            int rows = (shown + PerRow - 1) / PerRow;
            root.sizeDelta = new Vector2(root.sizeDelta.x, 50f + rows * (TileS + Gap + 6) + (more.text.Length > 0 ? 22f : 6f));
            Words = title.text + (more.text.Length > 0 ? ", " + more.text : "");
        }
    }

    public partial class HollowtideUI
    {
        EnemyGroupPanel enemyGroup;
        public string EnemyGroupWords => enemyGroup != null ? enemyGroup.Words : "";   // shots
        float enemyClickAt = -9f; string enemyClickKind; Vector2 enemyClickMouse;

        void MakeEnemyGroup()
        {
            if (enemyGroup != null) return;
            enemyGroup = new EnemyGroupPanel(safeRoot);
            enemyGroup.OnPick = id => { MakeFocusParts(); enemyCard.Open(id); };
            enemyGroup.OnFind = p => OnMinimapGo?.Invoke(p);
        }

        // The monsters in a box (screen pixels), through our own camera.
        List<int> EnemiesIn(Rect r, UiState s, string kind = null)
        {
            var list = new List<int>();
            var cam = Cam;
            if (cam == null) return list;
            for (int i = 0; i < s.enemyCount; i++)
            {
                if (kind != null && s.enemies[i].kind != kind) continue;
                if (!IsSeen(s.enemies[i].pos)) continue;
                var q = cam.WorldToScreenPoint(Ghost.Ground(s.enemies[i].pos, 0.8f));
                if (q.z > 0 && r.Contains(new Vector2(q.x, q.y))) list.Add(s.enemies[i].id);
            }
            return list;
        }

        public void SelectEnemies(List<int> ids)   // also the shots'
        {
            MakeEnemyGroup();
            if (ids.Count > 0) { selection.Clear(); group.Clear(); }
            enemyGroup.Set(ids);
        }

        // A second click on a monster of the same kind within the double click time: every one of that kind on the screen.
        bool EnemyDoubleClick(UiState s, int enemyId, Vector2 mouse)
        {
            string kind = null;
            for (int i = 0; i < s.enemyCount; i++) if (s.enemies[i].id == enemyId) { kind = s.enemies[i].kind; break; }
            bool twice = kind != null && kind == enemyClickKind && OrderPlan.IsDouble(enemyClickAt, enemyClickMouse.x, enemyClickMouse.y, Time.unscaledTime, mouse.x, mouse.y);
            enemyClickAt = twice ? -9f : Time.unscaledTime; enemyClickKind = kind; enemyClickMouse = mouse;
            if (!twice) return false;
            SelectEnemies(EnemiesIn(new Rect(0, 0, Screen.width, Screen.height), s, kind));
            return true;
        }

        void EnemyGroupFrame(UiState s)
        {
            if (enemyGroup == null) return;
            enemyGroup.Refresh(s, Catalog, CoverUnits(), portrait != null && portrait.ScreenRect != null ? HeroPortrait.RightEdge : 8f);
        }

        // Rings at the feet of every monster in the group.
        void EnemyGroupMarks(UiState s)
        {
            if (enemyGroup == null || !enemyGroup.Shown) return;
            var ringColour = new Color(1f, 0.35f, 0.25f, 0.9f);
            foreach (var id in enemyGroup.Ids)
                for (int i = 0; i < s.enemyCount; i++)
                    if (s.enemies[i].id == id) { marks.Ring(s.enemies[i].pos, 0.9f, ringColour); break; }
        }
    }
}
