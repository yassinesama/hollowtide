using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.Bridge
{
    // Reads the content files. In a build they come from Bridge/Resources/Content, a copy of the
    // repo's content/ folder made by the editor script ContentCopy before every build and on every
    // editor start. The copy is generated and not in git.
    public static class ContentSource
    {
        public static Dictionary<string, string> LoadAll()
        {
            var all = new Dictionary<string, string>();
            var index = Resources.Load<TextAsset>("Content/index");
            if (index == null)
            {
                Debug.LogError("content index missing: run Hollowtide > Copy content, or build through the Makefile");
                return all;
            }
            foreach (var line in index.text.Split('\n'))
            {
                var key = line.Trim();
                if (key.Length == 0) continue;
                var t = Resources.Load<TextAsset>("Content/" + key);
                if (t != null) all[key] = t.text;
                else Debug.LogWarning("content file missing: " + key);
            }
            return all;
        }
    }
}
