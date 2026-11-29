using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // Card FTT-509 (29 Nov, his play: he thought a mine would dig copper and it dug silver): while a mine or a camp is being placed, the
    // ghost draws a line to the node the rules say it will work (PlacementTool.MarkWorksNode); this puts that node's item picture on a
    // dark disc just above the node, so he sees copper or silver before he clicks.
    public partial class HollowtideUI
    {
        const float WorksIconPx = 40f, WorksIconUp = 1.4f;   // the picture's size on the canvas, and how high above the node (metres)
        Image worksDisc, worksIcon;
        string worksShown;

        void WorksIconFrame()
        {
            var cam = Cam;
            var at = Placement != null && Placement.Active ? Placement.WorksAt : null;
            var q = at.HasValue && cam != null ? cam.WorldToScreenPoint(Ghost.Ground(at.Value, WorksIconUp)) : Vector3.zero;
            bool show = q.z > 0f && !string.IsNullOrEmpty(Placement.WorksItem);
            if (worksDisc == null)
            {
                if (!show) return;
                worksDisc = UiLook.Round("works node", canvas.transform, new Color(0.08f, 0.07f, 0.06f, 0.85f), true);
                worksDisc.rectTransform.sizeDelta = new Vector2(WorksIconPx + 10f, WorksIconPx + 10f);
                worksIcon = UiKit.Image("works item", worksDisc.transform, Color.white);
                worksIcon.rectTransform.anchorMin = worksIcon.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                worksIcon.rectTransform.sizeDelta = new Vector2(WorksIconPx, WorksIconPx);
                worksIcon.rectTransform.anchoredPosition = Vector2.zero;
            }
            worksDisc.gameObject.SetActive(show);
            if (!show) return;
            if (worksShown != Placement.WorksItem) { worksShown = Placement.WorksItem; UiIcons.Apply(worksIcon, UiIcons.Group.Items, worksShown, UiKit.Text); }
            worksDisc.rectTransform.position = new Vector3(q.x, q.y, 0f);   // the canvas draws over the screen: its positions are pixels
            worksDisc.transform.SetAsLastSibling();
        }
    }
}
