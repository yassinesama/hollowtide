using UnityEngine;

namespace Hollowtide.World
{
    // The watchbuilds caption (14 Nov, Yassine wanted to watch the tests build his examples one by one): one line along the top of the
    // screen naming the example and what is wanted, then PASS (green) or FAIL (red) with the sim's numbers, or WAITING (grey) when the
    // example cannot run on this build yet. Parade drives it; nothing else uses it.
    public sealed class WatchCaption : MonoBehaviour
    {
        string text = "", mark = "", detail = "";
        Color markColor = Color.white;
        GUIStyle box, big, small;

        public void Show(string line) { text = line; mark = ""; detail = ""; }
        public void Mark(bool ok, string why) { mark = ok ? "PASS" : "FAIL"; markColor = ok ? new Color(0.3f, 0.85f, 0.35f) : new Color(0.95f, 0.3f, 0.25f); detail = why; }
        public void Wait(string why) { mark = "WAITING"; markColor = new Color(0.7f, 0.7f, 0.7f); detail = why; }

        void OnGUI()
        {
            if (string.IsNullOrEmpty(text)) return;
            float scale = Mathf.Max(1f, Screen.height / 900f);
            box ??= new GUIStyle(GUI.skin.box) { normal = { background = Texture2D.whiteTexture } };
            big ??= new GUIStyle(GUI.skin.label) { wordWrap = true, fontStyle = FontStyle.Bold };
            small ??= new GUIStyle(GUI.skin.label) { wordWrap = true };
            big.fontSize = Mathf.RoundToInt(20 * scale); small.fontSize = Mathf.RoundToInt(15 * scale);
            float w = Mathf.Min(Screen.width - 32f, 1100f * scale), x = (Screen.width - w) / 2f, y = 70f * scale;
            float h = (string.IsNullOrEmpty(mark) ? 60f : 100f) * scale;
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.72f);
            GUI.Box(new Rect(x, y, w, h), GUIContent.none, box);
            GUI.color = Color.white;
            GUI.Label(new Rect(x + 14f, y + 8f, w - 28f, 50f * scale), text, big);
            if (!string.IsNullOrEmpty(mark))
            {
                GUI.color = markColor;
                GUI.Label(new Rect(x + 14f, y + 56f * scale, 130f * scale, 36f * scale), mark, big);
                GUI.color = new Color(0.9f, 0.9f, 0.9f);
                GUI.Label(new Rect(x + 14f + 140f * scale, y + 58f * scale, w - 170f * scale, 40f * scale), detail, small);
            }
            GUI.color = old;
        }
    }
}
