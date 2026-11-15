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

        // The content pin (14 Nov, design: "a stamp that says cae228a over other content is a lie his save would pay for"): while
        // unity/.content-pin names a commit, every copy takes content/ as it was at that commit, exported once into
        // Library/PinnedContent/<commit>, never the live folder. Remove the file (at the next sim-sync) to build from content/ again.
        // Null when there is no pin; an export that fails is an error and falls back to nothing (the build then has no content).
        static string Pinned()
        {
            var unity = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var pinFile = Path.Combine(unity, ".content-pin");
            if (!File.Exists(pinFile)) return null;
            var commit = File.ReadAllText(pinFile).Trim();
            if (commit.Length == 0) return null;
            var root = Path.Combine(unity, "Library", "PinnedContent", commit);
            var done = Path.Combine(root, ".exported");
            var content = Path.Combine(root, "content");
            if (File.Exists(done)) return content;
            if (Directory.Exists(root)) Directory.Delete(root, true);
            Directory.CreateDirectory(root);
            var repo = Path.GetFullPath(Path.Combine(unity, ".."));
            var tar = Path.Combine(root, "content.tar");
            if (!Run("/usr/bin/git", $"-C \"{repo}\" archive --format=tar -o \"{tar}\" {commit} content") || !Run("/usr/bin/tar", $"-xf \"{tar}\" -C \"{root}\""))
            {
                Debug.LogError($"content pin: could not export content at {commit}; the pinned build has no content");
                return content;
            }
            File.Delete(tar);
            File.WriteAllText(done, commit);
            Debug.Log($"content pin: content/ exported at {commit} into {content}");
            return content;
        }

        static bool Run(string exe, string args)
        {
            var info = new System.Diagnostics.ProcessStartInfo(exe, args) { UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true, CreateNoWindow = true };
            using var p = System.Diagnostics.Process.Start(info);
            string err = p.StandardError.ReadToEnd();
            p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            if (p.ExitCode != 0) Debug.LogError($"content pin: {exe} {args} failed ({p.ExitCode}): {err}");
            return p.ExitCode == 0;
        }

        public static void Copy(bool log)
        {
            // HOLLOWTIDE_CONTENT_DIR: build from another content folder (an export of a content commit,
            // when shift-content's working tree is half edited). Default: the repo's content/.
            var over = System.Environment.GetEnvironmentVariable("HOLLOWTIDE_CONTENT_DIR");
            var src = !string.IsNullOrEmpty(over) ? Path.GetFullPath(over) : Pinned() ?? Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "content"));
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
