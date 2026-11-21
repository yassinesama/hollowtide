using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The small card a click on a resource opens (13 Nov, Yassine, "deposits and mines"): its name, what is left as a bar
    // like a health bar (or "Unlimited"), and on a deposit how many mines dig it. Words from NodePlan. Beside the resource,
    // kept on screen; it follows the node each frame and closes when the node is gone.
    public class NodeCard
    {
        readonly RectTransform root, barBack;
        readonly Image barFill;
        readonly Text title, left, mines;
        public int NodeId { get; private set; }
        public bool Open => NodeId != 0;
        public string Words => Open ? title.text + ", " + left.text + (mines.text.Length > 0 ? ", " + mines.text : "") : "";   // shots

        public NodeCard(Transform parent)
        {
            var bg = UiKit.Framed("NodeCard", parent, UiKit.Panel);
            root = bg.rectTransform;
            root.Place(Vector2.zero, Vector2.zero, new Vector2(0, 0.5f), Vector2.zero, new Vector2(220, 92));
            title = UiKit.Label("title", root, "", 17, UiKit.Gold, TextAnchor.UpperLeft, true);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(10, -8), new Vector2(-20, 22));
            barBack = UiKit.Image("bar back", root, new Color(0, 0, 0, 0.55f)).rectTransform;
            barBack.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(10, -34), new Vector2(-20, 12));
            barFill = UiKit.Image("bar", barBack, new Color(0.35f, 0.8f, 0.35f));
            barFill.rectTransform.anchorMin = Vector2.zero; barFill.rectTransform.anchorMax = new Vector2(1, 1);
            barFill.rectTransform.offsetMin = barFill.rectTransform.offsetMax = Vector2.zero;
            left = UiKit.Label("left", root, "", 15, UiKit.Text, TextAnchor.UpperLeft);
            left.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(10, -50), new Vector2(-20, 20));
            mines = UiKit.Label("mines", root, "", 15, UiKit.Text, TextAnchor.UpperLeft);
            mines.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(10, -70), new Vector2(-20, 20));
            root.gameObject.SetActive(false);
        }

        public void Show(int nodeId) => NodeId = nodeId;
        public void Hide() { NodeId = 0; if (root.gameObject.activeSelf) root.gameObject.SetActive(false); }

        // Once a frame. screenAt: the node on the screen in canvas units, null when it is behind the camera.
        public void Frame(UiState s, UiCatalog catalog, Vector2? screenAt, Vector2 area)
        {
            if (NodeId == 0) return;
            var n = s.nodes.Find(x => x.id == NodeId);
            if (n == null || screenAt == null) { Hide(); return; }
            bool trees = ContentData.NodeIsTrees(n.kind);
            title.text = NodePlan.Title(trees, catalog.ItemName(ContentData.NodeItem(n.kind) ?? n.kind));
            left.text = NodePlan.Left(n.remaining, n.maxRemaining, n.unlimited);
            float fill = NodePlan.Fill(n.remaining, n.maxRemaining, n.unlimited);
            barBack.gameObject.SetActive(fill >= 0f);
            if (fill >= 0f) { barFill.rectTransform.anchorMax = new Vector2(fill, 1); barFill.rectTransform.offsetMax = Vector2.zero; barFill.color = fill > 0.5f ? new Color(0.35f, 0.8f, 0.35f) : fill > 0.2f ? UiKit.Flame : UiKit.Bad; }
            mines.text = NodePlan.Mines(trees, n.mines, n.mineCap) ?? "";
            var size = root.sizeDelta;
            size.y = mines.text.Length > 0 ? 92f : 72f;
            root.sizeDelta = size;
            var at = screenAt.Value + new Vector2(30, 0);
            at.x = Mathf.Clamp(at.x, 8, area.x - size.x - 8);
            at.y = Mathf.Clamp(at.y, size.y / 2f + 120, area.y - size.y / 2f - 60);
            root.anchoredPosition = at;
            if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
        }
    }
}
