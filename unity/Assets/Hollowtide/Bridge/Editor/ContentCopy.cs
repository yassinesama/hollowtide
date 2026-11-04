using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Hollowtide.Bridge.Editor
{
    // Copies the repo's content/*.json (and content/maps/*.json) into Bridge/Resources/Content so a
    // build can read them, plus an index file listing them. Runs when the editor starts, before every
    // build, and from the menu. The copy is generated; the truth stays in content/ (shift-content's).
    [InitializeOnLoad]
    public class ContentCopy : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        static ContentCopy() { EditorApplication.delayCall += () => Copy(false); }

        public void OnPreprocessBuild(BuildReport report) { Copy(true); }

        [MenuItem("Hollowtide/Copy content")]
        public static void CopyFromMenu() { Copy(true); }

        public static void Copy(bool log)
        {
            // HOLLOWTIDE_CONTENT_DIR: build from another content folder (an export of a content commit,
            // when shift-content's working tree is half edited). Default: the repo's content/.
            var over = System.Environment.GetEnvironmentVariable("HOLLOWTIDE_CONTENT_DIR");
            var src = !string.IsNullOrEmpty(over) ? Path.GetFullPath(over) : Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "content"));
            if (log) Debug.Log("content source: " + src);
            var dst = Path.Combine(Application.dataPath, "Hollowtide", "Bridge", "Resources", "Content");
            if (!Directory.Exists(src)) { Debug.LogError("content folder not found at " + src); return; }
            Directory.CreateDirectory(dst);
            var index = new StringBuilder();
            int n = 0;
            bool changed = false;
            foreach (var file in Directory.GetFiles(src, "*.json", SearchOption.AllDirectories))
            {
                var rel = Path.GetRelativePath(src, file).Replace('\\', '/');
                var key = rel.Substring(0, rel.Length - ".json".Length);
                var target = Path.Combine(dst, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                var text = File.ReadAllText(file);
                if (!File.Exists(target) || File.ReadAllText(target) != text) { File.WriteAllText(target, text); changed = true; }
                index.AppendLine(key);
                n++;
            }
            var indexPath = Path.Combine(dst, "index.txt");
            var indexText = index.ToString();
            if (!File.Exists(indexPath) || File.ReadAllText(indexPath) != indexText) { File.WriteAllText(indexPath, indexText); changed = true; }
            if (changed) AssetDatabase.Refresh();
            if (log) Debug.Log($"content copied: {n} files into {dst}");
        }
    }
}
