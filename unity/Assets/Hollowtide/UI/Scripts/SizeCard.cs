using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The guided step "the rift never stops, night monsters are bigger" (16 Nov, content): a helper of kind "sizes" shows the
    // step's enemy (helperUnit, a runner when none) as it is by day next to how big it is at night, at the game's own ratio
    // (sim DaySize and NightSize, limits.json enemyForms).
    public class SizeCard
    {
        const float DaySide = 40f;
        readonly UiCatalog catalog;
        readonly RectTransform root;
        readonly Image dayIcon, nightIcon;
        readonly Text dayWords, nightWords;
        public bool Showing => root.gameObject.activeSelf;

        public SizeCard(Transform canvas, UiCatalog catalog)
        {
            this.catalog = catalog;
            var plate = UiKit.Framed("SizeCard", canvas, UiKit.Panel);
            root = plate.rectTransform;
            root.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 140), new Vector2(260, 150));
            dayIcon = UiKit.Image("day", root, Color.white);
            dayIcon.rectTransform.Place(new Vector2(0.25f, 0), new Vector2(0.25f, 0), new Vector2(0.5f, 0), new Vector2(0, 36), new Vector2(DaySide, DaySide));
            nightIcon = UiKit.Image("night", root, Color.white);
            nightIcon.rectTransform.Place(new Vector2(0.72f, 0), new Vector2(0.72f, 0), new Vector2(0.5f, 0), new Vector2(0, 36), new Vector2(DaySide, DaySide));
            dayWords = UiKit.Label("day words", root, "By day", 14, UiKit.Text);
            dayWords.rectTransform.Place(new Vector2(0.25f, 0), new Vector2(0.25f, 0), new Vector2(0.5f, 0), new Vector2(0, 8), new Vector2(110, 24));
            nightWords = UiKit.Label("night words", root, "At night", 14, UiKit.Flame, TextAnchor.MiddleCenter, true);
            nightWords.rectTransform.Place(new Vector2(0.72f, 0), new Vector2(0.72f, 0), new Vector2(0.5f, 0), new Vector2(0, 8), new Vector2(110, 24));
            root.gameObject.SetActive(false);
        }

        public void Refresh(UiState s)
        {
            var t = s.tutorial;
            bool show = t.active && !t.done && t.helperKind == "sizes";
            if (root.gameObject.activeSelf != show) root.gameObject.SetActive(show);
            if (!show) return;
            string kind = string.IsNullOrEmpty(t.helperUnit) ? ContentData.FirstEnemy() : t.helperUnit;
            var (d, n) = NightLeftPlan.SizePictures(s.daySize, s.nightSize, DaySide);
            n = Mathf.Min(n, 100f);
            UiIcons.Apply(dayIcon, UiIcons.Group.Enemies, kind, catalog.EnemyColor(kind));
            UiIcons.Apply(nightIcon, UiIcons.Group.Enemies, kind, catalog.EnemyColor(kind));
            dayIcon.rectTransform.sizeDelta = new Vector2(d, d);
            nightIcon.rectTransform.sizeDelta = new Vector2(n, n);
        }
    }
}
