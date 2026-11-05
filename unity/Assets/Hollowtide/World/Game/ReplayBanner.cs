using System.Text;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // The words over a -replay: how far it has got, then the test's assertions, "replay over" and the
    // world hash at the end. Plain immediate drawing: it only exists during a replay, never in the game.
    public sealed class ReplayBanner : MonoBehaviour
    {
        public ReplayFile File;
        GUIStyle style;

        void OnGUI()
        {
            if (File == null) return;
            style ??= new GUIStyle(GUI.skin.box) { fontSize = 20, wordWrap = true, alignment = TextAnchor.MiddleCenter, padding = new RectOffset(16, 16, 10, 10) };
            var text = new StringBuilder();
            if (File.Over)
            {
                foreach (var w in File.Words) text.AppendLine(w);
                text.Append("replay over, world hash ").Append(File.Hash);
                if (File.ExpectedHash != null) text.Append(File.ExpectedHash == File.Hash ? " (matches the test)" : " (the test had " + File.ExpectedHash + ")");
                if (File.Refused > 0) text.Append(", ").Append(File.Refused).Append(" refused");
            }
            else text.Append("replay: ").Append(File.Applied).Append(" of ").Append(File.CommandCount).Append(" commands");
            float width = Mathf.Min(760f, Screen.width - 32f);
            var content = new GUIContent(text.ToString());
            float height = style.CalcHeight(content, width);
            GUI.Box(new Rect((Screen.width - width) / 2f, 76f, width, height), content, style);
        }
    }
}
