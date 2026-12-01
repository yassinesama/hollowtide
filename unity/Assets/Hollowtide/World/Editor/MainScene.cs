using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Hollowtide.World.Editor
{
    // Makes the Main scene (owned by shift-world): one object with MainBoot and WorldGame, a camera,
    // and shift-ui's HollowtideUI prefab dropped in. Everything else is built by code at start. Also
    // builds the web and Mac versions of it. Called from the Makefile.
    public static class MainScene
    {
        public const string ScenePath = "Assets/Hollowtide/World/Main.unity";
        const string UiPrefab = "Assets/Hollowtide/UI/Prefabs/HollowtideUI.prefab";

        // Lists every model and texture in Art/Models (shift-content) and Art/Feel (shift-feel) into the
        // art table the scene reads by name (World/Resources/World/ArtTable.asset).
        public static void FillArtTable()
        {
            const string path = "Assets/Hollowtide/World/Resources/World/ArtTable.asset";
            var table = AssetDatabase.LoadAssetAtPath<ArtTable>(path);
            if (table == null) { table = ScriptableObject.CreateInstance<ArtTable>(); AssetDatabase.CreateAsset(table, path); }
            table.ModelNames.Clear(); table.Models.Clear(); table.TextureNames.Clear(); table.Textures.Clear();
            // 18 Nov (feel's belts, same names as content's oak set): Art/Feel first, and a name already in the table is skipped,
            // so for a duplicate name feel's file wins, whatever the folder order.
            var modelFolders = new List<string>();
            if (AssetDatabase.IsValidFolder("Assets/Hollowtide/Art/Feel")) modelFolders.Add("Assets/Hollowtide/Art/Feel");
            modelFolders.Add("Assets/Hollowtide/Art/Models");
            int shadowed = 0;
            foreach (var folder in modelFolders)
            {
                foreach (var guid in AssetDatabase.FindAssets("t:GameObject", new[] { folder }))
                {
                    var p = AssetDatabase.GUIDToAssetPath(guid);
                    var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                    string n = Path.GetFileNameWithoutExtension(p);
                    if (go == null) continue;
                    if (table.ModelNames.Contains(n)) { shadowed++; continue; }
                    table.ModelNames.Add(n); table.Models.Add(go);
                }
                foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
                {
                    var p = AssetDatabase.GUIDToAssetPath(guid);
                    string n = Path.GetFileNameWithoutExtension(p);
                    if (table.TextureNames.Contains(n)) { shadowed++; continue; }
                    table.TextureNames.Add(n); table.Textures.Add(AssetDatabase.LoadAssetAtPath<Texture2D>(p));
                }
            }
            Debug.Log($"art table: {shadowed} names in Art/Models shadowed by Art/Feel");
            table.ClipNames.Clear(); table.Clips.Clear();
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Hollowtide/Art/Audio" }))
            {
                var p = AssetDatabase.GUIDToAssetPath(guid);
                table.ClipNames.Add(Path.GetFileName(p));
                table.Clips.Add(AssetDatabase.LoadAssetAtPath<AudioClip>(p));
            }
            EditorUtility.SetDirty(table);
            AssetDatabase.SaveAssets();
            Debug.Log($"art table: {table.Models.Count} models, {table.Textures.Count} textures, {table.Clips.Count} sounds");
        }

        // The World draws items, the hero's stack, enemies and arrows with GPU instancing, from
        // materials made at run time. Unity strips shader variants no saved material uses, which
        // threw the instancing variant away and made all of them invisible. Keep every variant.
        static void KeepInstancingVariants()
        {
            var gs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (gs.Length == 0) return;
            var so = new SerializedObject(gs[0]);
            var p = so.FindProperty("m_InstancingStripping");
            if (p != null && p.intValue != 2) { p.intValue = 2; so.ApplyModifiedProperties(); Debug.Log("graphics: instancing variants kept"); }
        }

        [MenuItem("Hollowtide/Make Main scene")]
        public static void Make()
        {
            FillArtTable();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var main = new GameObject("Main");
            main.AddComponent<MainBoot>();
            main.AddComponent<WorldGame>();
            var cam = new GameObject("Main Camera") { tag = "MainCamera" };
            cam.AddComponent<Camera>();
            cam.AddComponent<CameraRig>();
            var ui = AssetDatabase.LoadAssetAtPath<GameObject>(UiPrefab);
            if (ui != null) PrefabUtility.InstantiatePrefab(ui);
            else Debug.LogWarning("Main scene: UI prefab not found at " + UiPrefab);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Color.black;
            RenderSettings.skybox = null;
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("Main scene saved: " + ScenePath + (ui != null ? " with the UI prefab" : " without the UI prefab"));
        }

        public static void Web()
        {
            NormalTraces();
            // Brotli with the loader's own fallback: the files work from any server, the loader unpacks
            // them itself. Every setting here is for the size of the phone's download.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
            PlayerSettings.WebGL.decompressionFallback = true;
            var web = UnityEditor.Build.NamedBuildTarget.WebGL;
            // High removes code nothing calls by name; link.xml in Bridge keeps what JSON reads by reflection.
            PlayerSettings.SetManagedStrippingLevel(web, ManagedStrippingLevel.High);
            PlayerSettings.SetIl2CppCodeGeneration(web, UnityEditor.Build.Il2CppCodeGeneration.OptimizeSize);
            PlayerSettings.SetIl2CppCompilerConfiguration(web, Il2CppCompilerConfiguration.Master);
            EditorUserBuildSettings.SetPlatformSettings("WebGL", "CodeOptimization", "DiskSize");
            // The Unity logo screen is a 2.7 MB picture inside the data file.
            PlayerSettings.SplashScreen.show = false;
            // File names carry a hash of their content: a phone can keep them for good, and a new
            // build has new names, so the home screen icon always gets the latest game.
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            // Like the Mac app: built aside, swapped in only when whole and not refused, so the
            // served folder never holds a half or refused build.
            FileUtil.DeleteFileOrDirectory("build/web-staging");
            Build(BuildTarget.WebGL, "build/web-staging");
            KeepWebFiles("build/web-staging/index.html");
            FileUtil.DeleteFileOrDirectory("build/web-main");
            Directory.Move("build/web-staging", "build/web-main");
            Debug.Log("web build: swapped in build/web-main");
        }

        // 21 Nov (web deploy): everything the game writes goes to DataDir.Data, which on the web is a folder kept in the browser's
        // database (IndexedDB). Unity copies it there on each write only when the page asks (autoSyncPersistentDataPath); without
        // it a save lived in memory and was gone when the tab closed. The page's config is Unity's own template, so the switch
        // is written into it here, for every web build; a template that no longer has the line fails the build loudly.
        static void KeepWebFiles(string page)
        {
            const string at = "var config = {";
            string html = File.ReadAllText(page);
            if (!html.Contains(at)) throw new System.Exception("web build: no '" + at + "' in " + page + ", the browser would not keep saves");
            File.WriteAllText(page, html.Replace(at, at + "\n        autoSyncPersistentDataPath: true,"));
            Debug.Log("web build: saves kept in the browser's database (autoSyncPersistentDataPath)");
        }

        // A development web build: full stack traces in the console, for playtest bug hunting.
        public static void WebDev()
        {
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.FullWithStacktrace;
            PlayerSettings.SetStackTraceLogType(LogType.Exception, StackTraceLogType.Full);
            PlayerSettings.SetStackTraceLogType(LogType.Error, StackTraceLogType.Full);
            Build(BuildTarget.WebGL, "build/web-main", BuildOptions.Development);
            KeepWebFiles("build/web-main/index.html");
        }

        // Normal builds: only explicitly thrown exceptions and short log lines (the dev build changes these).
        static void NormalTraces()
        {
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
            PlayerSettings.SetStackTraceLogType(LogType.Warning, StackTraceLogType.None);
            PlayerSettings.SetStackTraceLogType(LogType.Error, StackTraceLogType.ScriptOnly);
            PlayerSettings.SetStackTraceLogType(LogType.Exception, StackTraceLogType.ScriptOnly);
        }

        // The Mac app is IL2CPP since 13 Nov (Yassine: "go for the engine that works and has the same result"): compiled ahead of time, it
        // rounds floats as written, like the headless .NET tournament, so its games, saves and records are the same game tick for tick
        // (Mono kept float sums at double precision and drifted from tick 27). The project stays Mono for the editor; the build sets the
        // backend for itself and sets it back. Its symbols folder (Hollowtide_BackUpThisFolder_ButDontShipItWithYourGame, about 2.3 GB)
        // is written beside the app in the staging folder and deleted with it after the swap; never shipped or committed.
        public static void Mac() => WithBackend(ScriptingImplementation.IL2CPP, () => { NormalTraces(); MacBuild(); });

        // The Mono player, for comparison only, into its own folder (make mac-mono).
        public static void MacMono() => WithBackend(ScriptingImplementation.Mono2x, () => SideBuild("build/mac-mono"));

        // The IL2CPP player into a side folder (24 Nov, shift-audit: does today's IL2CPP build still compute the same game as headless
        // .NET?): HT_BUILD_DIR, else build/mac-exact; never build/mac and no swap.
        public static void MacExact() => WithBackend(ScriptingImplementation.IL2CPP, () => SideBuild("build/mac-exact"));

        // The Windows download for itch (1 Dec, his ask): the Mono player for 64 bit Windows into build/win (make win-build), the folder
        // make itch-desktop stages. Mono like the Mac game he plays; nothing here swaps or runs it.
        public static void Win() => WithBackend(ScriptingImplementation.Mono2x, () => SideBuild("build/win", BuildTarget.StandaloneWindows64, "Hollowtide.exe"));

        // 18 Nov (he plays while we build): HT_BUILD_DIR builds into a side folder, so the app he is running is never written over.
        static void SideBuild(string fallback, BuildTarget target = BuildTarget.StandaloneOSX, string player = "Hollowtide.app")
        {
            NormalTraces();
            string dir = System.Environment.GetEnvironmentVariable("HT_BUILD_DIR");
            if (string.IsNullOrEmpty(dir)) dir = fallback;
            FileUtil.DeleteFileOrDirectory(dir);
            Build(target, dir + "/" + player);
        }

        // A failed build inside WithBackend stops by an exception, not by quitting Unity, so the backend is always set back first (an
        // EditorApplication.Exit there would skip the finally and leave the project on IL2CPP). Outside WithBackend (the web) it quits as before.
        sealed class BuildStop : System.Exception { }
        static int backendDepth;
        static void Fail() { if (backendDepth > 0) throw new BuildStop(); EditorApplication.Exit(1); }

        const string SettingsPath = "ProjectSettings/ProjectSettings.asset";
        // The scriptingBackend block of ProjectSettings.asset, as text: what this build must leave exactly as it found it.
        static string BackendBlock()
        {
            var lines = File.ReadAllLines(SettingsPath);
            int i = System.Array.FindIndex(lines, l => l.TrimStart().StartsWith("scriptingBackend:"));
            if (i < 0) return "";
            var sb = new System.Text.StringBuilder(lines[i]);
            for (int k = i + 1; k < lines.Length && lines[k].StartsWith("    "); k++) sb.Append('\n').Append(lines[k]);
            return sb.ToString();
        }

        static void WithBackend(ScriptingImplementation backend, System.Action build)
        {
            var nt = UnityEditor.Build.NamedBuildTarget.Standalone;
            var before = PlayerSettings.GetScriptingBackend(nt);
            string blockBefore = BackendBlock(), fileBefore = File.ReadAllText(SettingsPath);
            bool failed = false;
            backendDepth++;
            try { PlayerSettings.SetScriptingBackend(nt, backend); build(); }
            catch (BuildStop) { failed = true; }
            catch (System.Exception e) { Debug.LogError("mac build: " + e); failed = true; }
            finally
            {
                backendDepth--;
                PlayerSettings.SetScriptingBackend(nt, before);
                AssetDatabase.SaveAssets();
                Debug.Log($"mac build: backend {backend}, set back to {before}");
            }
            // Loud if the project's backend did not come back as it was (13 Nov, design: the editor stays Mono).
            if (BackendBlock() != blockBefore) { Debug.LogError($"mac build: ProjectSettings scriptingBackend changed by the build: was [{blockBefore}], now [{BackendBlock()}]"); failed = true; }
            else if (File.ReadAllText(SettingsPath) != fileBefore) Debug.LogWarning("mac build: ProjectSettings.asset changed outside the scripting backend during the build; check git");
            if (failed) EditorApplication.Exit(1);
        }

        // The app is built into an empty staging folder, then swapped in whole: never written over an
        // older app (an app rebuilt in place crashed at launch with "level0 is corrupted").
        static void MacBuild()
        {
            const string staging = "build/mac-staging/Hollowtide.app", final = "build/mac/Hollowtide.app";
            FileUtil.DeleteFileOrDirectory("build/mac-staging");
            Build(BuildTarget.StandaloneOSX, staging);
            var level0 = Path.Combine(staging, "Contents/Resources/Data/level0");
            if (!File.Exists(level0) || new FileInfo(level0).Length == 0) { Debug.LogError("mac build: level0 missing or empty, the old app is kept"); Fail(); return; }
            // macOS lets a running app be deleted, so nothing would refuse this swap: check first. Someone
            // may be playing it. The new build waits in build/mac-staging.
            if (AppIsRunning()) { Debug.LogError("mac build: the app is running, the swap is left undone; the new build waits in build/mac-staging"); Fail(); return; }
            FileUtil.DeleteFileOrDirectory(final);
            Directory.CreateDirectory("build/mac");
            Directory.Move(staging, final);
            FileUtil.DeleteFileOrDirectory("build/mac-staging");
            Debug.Log($"mac build: swapped in {final}, level0 {new FileInfo(Path.Combine(final, "Contents/Resources/Data/level0")).Length} bytes");
        }

        static bool AppIsRunning()
        {
            using var pgrep = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("/usr/bin/pgrep", "-f Hollowtide.app/Contents/MacOS") { UseShellExecute = false, RedirectStandardOutput = true });
            pgrep.WaitForExit();
            return pgrep.ExitCode == 0;
        }

        const string BuildStampPath = "Assets/Hollowtide/World/Resources/World/BuildStamp.txt";
        static void Build(BuildTarget target, string output, BuildOptions extra = BuildOptions.None)
        {
            // A remade scene has new ids throughout, so it stays as it is unless it is missing or a
            // build asks with -remakescene. Its own content is in Make; the art table changes with the art.
            if (!File.Exists(ScenePath) || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-remakescene") >= 0) Make();
            else FillArtTable();
            KeepInstancingVariants();
            // The build's own stamp (13 Nov night, Yassine played the 18:51 build for an hour thinking it was the new one): when it was
            // built, local time, and which kind, read at run time by Hollowtide.Bridge.BuildStamp for the menu, the log and the title.
            Directory.CreateDirectory(Path.GetDirectoryName(BuildStampPath));
            var backend = PlayerSettings.GetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone);
            File.WriteAllText(BuildStampPath, System.DateTime.Now.ToString("yyyy-MM-dd'T'HH:mm") + "|" + (backend == ScriptingImplementation.IL2CPP ? "full" : "quick"));
            AssetDatabase.ImportAsset(BuildStampPath, ImportAssetOptions.ForceUpdate);
            // The app and its program are both called Hollowtide.
            PlayerSettings.productName = "Hollowtide";
            PlayerSettings.forceSingleInstance = true;   // two copies at once panicked the Mac on 2026-11-06
            // The processor and graphics chip times per frame in the perf log (14 Nov, batching step 0): the 33.3 ms vsync lock hid how
            // much work a frame really costs. Unity only measures them in a player built with this on.
            PlayerSettings.enableFrameTimingStats = true;
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone, "com.hollowtide.game");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
            // The player's table of field layouts (TypeDb) is cached in Library/BuildPlayerData and
            // shared with shift-ui's UI test build, which compiles other scripts. A stale table writes
            // the scene with the wrong field sizes and the app says "level0 is corrupted" at launch
            // (seen in a binary2text dump: every component the wrong length). Start from a fresh one.
            FileUtil.DeleteFileOrDirectory("Library/BuildPlayerData");
            // The build stamp the game shows after the map name, so anyone can read which build runs.
            // In Bridge/Resources/Content, which git ignores (ContentCopy fills it).
            Directory.CreateDirectory("Assets/Hollowtide/Bridge/Resources/Content");
            File.WriteAllText("Assets/Hollowtide/Bridge/Resources/Content/build-stamp.txt", System.DateTime.Now.ToString("MMM d HH:mm", System.Globalization.CultureInfo.InvariantCulture));
            AssetDatabase.ImportAsset("Assets/Hollowtide/Bridge/Resources/Content/build-stamp.txt");
            var started = System.DateTime.Now;
            // A shader that fails to compile throws nothing and the build still "succeeds": the app draws it black (15 Nov, LookViewColour
            // undeclared, the whole world black). Every shader error of the build is caught, and the app is deleted so it cannot be opened.
            var shaderErrors = new List<string>();
            void Heard(string text, string stack, LogType type) { if (text != null && text.Contains("Shader error in '")) lock (shaderErrors) shaderErrors.Add(text.Split('\n')[0]); }
            Application.logMessageReceivedThreaded += Heard;
            UnityEditor.Build.Reporting.BuildReport report;
            try { report = UnityEditor.BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { ScenePath }, locationPathName = output, target = target, options = BuildOptions.CleanBuildCache | extra }); }
            finally { Application.logMessageReceivedThreaded -= Heard; }
            var s = report.summary;
            Debug.Log($"build {s.result}: {output}, {s.totalSize / 1_000_000} MB, {s.totalTime.TotalSeconds:F0}s, {s.totalErrors} errors");
            if (s.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) Fail();
            // The log file too, from where this build began (the shader compiler's lines do not always come through the callback).
            string logPath = Application.consoleLogPath;
            if (!string.IsNullOrEmpty(logPath) && File.Exists(logPath))
            {
                try
                {
                    using (var f = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    using (var rd = new StreamReader(f))
                        foreach (var line in rd.ReadToEnd().Split('\n'))
                            if (line.Contains("Shader error in '") && !shaderErrors.Contains(line.Trim())) shaderErrors.Add(line.Trim());
                }
                catch (System.Exception e) { Debug.LogWarning("build: log not read for shader errors: " + e.Message); }
            }
            if (shaderErrors.Count > 0)
            {
                foreach (var e in shaderErrors) Debug.LogError("build refused, a shader did not compile: " + e);
                FileUtil.DeleteFileOrDirectory(output);
                Fail();
            }
            // A script saved while the build ran makes the app read its scene with the wrong field
            // layout ("level0 is corrupted" at launch): the editor laid the scene out with the old
            // script and the player was compiled from the new one. Refuse such a build.
            foreach (var f in Directory.GetFiles("Assets", "*.cs", SearchOption.AllDirectories))
                // Editor scripts never reach the app, and Unity ignores folders ending in ~ (UI/Check~).
                if (!f.Replace('\\', '/').Contains("/Editor/") && !f.Replace('\\', '/').Contains("~/") && File.GetLastWriteTime(f) > started.AddSeconds(-2))
                {
                    Debug.LogError($"build refused: {f} changed at {File.GetLastWriteTime(f):HH:mm:ss} while the build ran; run it again");
                    Fail();
                }
        }
    }
}
