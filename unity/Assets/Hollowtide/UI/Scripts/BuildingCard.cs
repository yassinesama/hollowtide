using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The one card that tells what a building is, the same in three places: hovering its bar
    // button (or the phone's drawer entry), hovering a placed building in the world, and the
    // selected building's panel. Name and picture on top, a line of plain words, then the item
    // lines (costs, needs and makes, eats, takes), then one live line in colour (how full a tower
    // is and how many shots are left, or what the pile is short of).
    public class BuildingCard
    {
        public const float Width = 320f;
        readonly UiCatalog catalog;
        readonly RectTransform root;
        readonly Text title, body, footer;
        readonly Image picture;
        readonly ItemLines lines;

        public RectTransform Root => root;

        public BuildingCard(Transform parent, UiCatalog catalog, string name = "BuildingCard")
        {
            this.catalog = catalog;
            var frame = UiLook.Card(name, parent);   // the card look (19 Nov)
            frame.raycastTarget = false;
            root = frame.rectTransform;
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0); root.pivot = new Vector2(0.5f, 0);
            title = UiKit.Label("title", frame.transform, "", 17, UiKit.Gold, TextAnchor.UpperLeft, true);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(10, -8), new Vector2(-64, 20));
            picture = UiKit.Image("picture", frame.transform, Color.white);
            picture.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-8, -6), new Vector2(44, 44));
            picture.preserveAspect = true;
            body = UiKit.Label("body", frame.transform, "", 13, UiKit.Text, TextAnchor.UpperLeft);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            lines = new ItemLines(frame.transform, catalog);
            footer = UiKit.Label("footer", frame.transform, "", 13, UiKit.Text, TextAnchor.UpperLeft, true);
            footer.horizontalOverflow = HorizontalWrapMode.Wrap;
            title.rectTransform.anchoredPosition = new Vector2(14, -12);
            UiLook.Fonts(frame.transform);
            root.gameObject.SetActive(false);
        }

        public void Hide() => root.gameObject.SetActive(false);

        // Fills the card and sizes it; the caller places it. withCost: the bar's card shows the price.
        public void Show(BarRow row, string name, string words, bool withCost, string live, Color liveColor, System.Func<string, int> pile = null)
        {
            title.text = name ?? row?.label ?? "";
            var pic = row == null || row.mode == PlaceMode.Dismantle || row.mode == PlaceMode.Repair || row.mode == PlaceMode.Stamp ? null : UiIcons.Get(UiIcons.Group.Buildings, row.kind);
            picture.enabled = pic != null;
            if (pic != null) picture.sprite = pic;
            float y = -32f, inner = Width - 20f;
            body.text = words ?? "";
            body.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(10, y), new Vector2(-64, 0));
            float bodyH = string.IsNullOrEmpty(body.text) ? 0f : body.preferredHeight + 2f;
            body.rectTransform.sizeDelta = new Vector2(-64, bodyH);
            y -= Mathf.Max(bodyH, 22f) + 4f;
            lines.Begin(inner);
            lines.Describe(row, withCost, pile);   // with the pile: each cost as "have/need" in colour (11 Nov)
            float linesH = lines.End();
            lines.Root.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(10, y), new Vector2(inner, linesH));
            if (linesH > 0) y -= linesH + 6f;
            footer.text = live ?? "";
            footer.color = liveColor;
            footer.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(10, y), new Vector2(-20, 0));
            float footH = string.IsNullOrEmpty(footer.text) ? 0f : footer.preferredHeight + 2f;
            footer.rectTransform.sizeDelta = new Vector2(-20, footH);
            if (footH > 0) y -= footH + 4f;
            root.sizeDelta = new Vector2(Width, -y + 6f);
            root.SetAsLastSibling();   // over the hero and selection panels
            root.gameObject.SetActive(true);
        }

        // The live line for a placed building: how full it is, what it eats now, shots left.
        public static string LiveLine(UiBuilding b, BarRow row, UiCatalog catalog)
        {
            if (b == null) return null;
            if (b.wrecked) return "Ruined: rebuild or clear it";
            var sb = new System.Text.StringBuilder();
            sb.Append("Health ").Append(Mathf.CeilToInt(b.hp)).Append(" of ").Append(Mathf.CeilToInt(b.maxHp));
            sb.Insert(0, TowerLevelPlan.Line(b.level, b.stone));
            if (b.showsAmmo)
            {
                if (b.ammo.Count == 0 && (row == null || row.isTower)) sb.Append(". Nothing to fire");   // tower words, never on a maker (13 Nov kiln shot)
                foreach (var a in b.ammo) sb.Append('\n').Append(catalog.ItemName(a.item)).Append(' ').Append(a.shots).Append(" of ").Append(a.maxShots).Append(" shots");
                var hold = LightWords.IdleLine(b.idle, b.holdFire);
                if (hold != null) sb.Append('\n').Append(hold);
                return sb.ToString();
            }
            if (b.hasHopper)
            {
                if (b.hopper.item != null && b.hopper.count > 0)
                {
                    sb.Append(". Eating ").Append(catalog.ItemName(b.hopper.item)).Append(", ").Append(b.hopper.count).Append(" of ").Append(b.hopper.max);
                    if (row != null && row.isTower)
                    {
                        int per = row.shotsPerItem.TryGetValue(b.hopper.item, out int s) ? s : 1;
                        sb.Append(" (").Append(b.hopper.count * per).Append(" shots left)");
                    }
                }
                else sb.Append(row != null && row.isTower ? ". Empty: no shots" : ". Empty");
            }
            var idle = LightWords.Idle(b.idle);   // why it does nothing (11 Nov night)
            if (idle != null) sb.Append('\n').Append(idle);
            return sb.ToString();
        }
    }
}
