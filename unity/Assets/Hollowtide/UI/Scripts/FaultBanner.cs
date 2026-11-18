using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // A banner at the top when the game hit an error (17 Nov): plain words, red when the game cannot go on with "Back to the
    // last dusk", a close button. It stays until closed; a new fault shows it again. The Menu button above keeps working.
    public class FaultBanner
    {
        readonly RectTransform root;
        readonly Image plate;
        readonly Text words;
        readonly Button restore;
        int closedTick = int.MinValue; float closedAt = float.NaN;
        UiFault shown;
        public System.Action OnRestore;
        public bool Showing => root.gameObject.activeSelf;
        public string Words => Showing ? words.text : null;   // shots

        public FaultBanner(Transform canvas)
        {
            plate = UiKit.Framed("FaultBanner", canvas, UiKit.Panel);
            plate.raycastTarget = true;
            root = plate.rectTransform;
            root.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -104), new Vector2(640, 44));
            words = UiKit.Label("words", root, "", 15, UiKit.Text, TextAnchor.MiddleLeft, true);
            words.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 0.5f), new Vector2(12, 0), new Vector2(-230, 0));
            words.horizontalOverflow = HorizontalWrapMode.Wrap;
            restore = UiKit.Button("restore dusk", root, FaultPlan.Restore, 13, () => OnRestore?.Invoke());
            restore.GetComponent<RectTransform>().Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-44, 0), new Vector2(170, 30));
            var close = UiKit.Button("close fault", root, "x", 14, Close);
            close.GetComponent<RectTransform>().Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-8, 0), new Vector2(30, 30));
            UiKit.AddTip(close.gameObject, () => "Close this message");
            root.gameObject.SetActive(false);
        }

        void Close()
        {
            if (shown != null) { closedTick = shown.tick; closedAt = shown.at; }
            root.gameObject.SetActive(false);
        }

        public void Refresh(UiState s)
        {
            var f = s?.fault;
            bool show = f != null && FaultPlan.IsNew(f.tick, f.at, closedTick, closedAt);
            if (root.gameObject.activeSelf != show) root.gameObject.SetActive(show);
            if (!show) return;
            shown = f;
            root.SetAsLastSibling();
            words.text = FaultPlan.Words(f.what, f.goesOn, f.reported);
            plate.color = f.goesOn ? UiKit.Panel : new Color(0.45f, 0.08f, 0.06f, 0.96f);
            restore.gameObject.SetActive(!f.goesOn);
        }
    }
}
