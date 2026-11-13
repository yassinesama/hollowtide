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
            var modelFolders = new List<string> { "Assets/Hollowtide/Art/Models" };
            if (AssetDatabase.IsValidFolder("Assets/Hollowtide/Art/Feel")) modelFolders.Add("Assets/Hollowtide/Art/Feel");
            foreach (var guid in AssetDatabase.FindAssets("t:GameObject", modelFolders.ToArray()))
            {
                var p = AssetDatabase.GUIDToAssetPath(guid);
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                if (go == null) continue;
                table.ModelNames.Add(Path.GetFileNameWithoutExtension(p));
                table.Models.Add(go);
            }
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", modelFolders.ToArray()))
            {
                var p = AssetDatabase.GUIDToAssetPath(guid);
                table.TextureNames.Add(Path.GetFileNameWithoutExtension(p));
                table.Textures.Add(AssetDatabase.LoadAssetAtPath<Texture2D>(p));
            }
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
            FileUtil.DeleteFileOrDirectory("build/web-main");
            Directory.Move("build/web-staging", "build/web-main");
            Debug.Log("web build: swapped in build/web-main");
        }

        // A development web build: full stack traces in the console, for playtest bug hunting.
        public static void WebDev()
        {
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.FullWithStacktrace;
            PlayerSettings.SetStackTraceLogType(LogType.Exception, StackTraceLogType.Full);
            PlayerSettings.SetStackTraceLogType(LogType.Error, StackTraceLogType.Full);
            Build(BuildTarget.WebGL, "build/web-main", BuildOptions.Development);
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

        public static void Mac()
        {
            NormalTraces();
            MacBuild();
        }

        // The Mac app compiled ahead of time with IL2CPP instead of Mono (13 Nov, Yassine: "try the other engine and report"), into its
        // own folder, never over the Mono app he plays. The project's backend is set back to what it was, whatever happens. Needs the
        // Unity module "Mac Build Support (IL2CPP)".
        public static void MacIl2cpp()
        {
            var nt = UnityEditor.Build.NamedBuildTarget.Standalone;
            var before = PlayerSettings.GetScriptingBackend(nt);
            try
            {
                PlayerSettings.SetScriptingBackend(nt, ScriptingImplementation.IL2CPP);
                NormalTraces();
                FileUtil.DeleteFileOrDirectory("build/mac-il2cpp");
                Build(BuildTarget.StandaloneOSX, "build/mac-il2cpp/Hollowtide.app");
            }
            finally
            {
                PlayerSettings.SetScriptingBackend(nt, before);
                AssetDatabase.SaveAssets();
                Debug.Log($"mac il2cpp: backend set back to {before}");
            }
        }

        // The app is built into an empty staging folder, then swapped in whole: never written over an
        // older app (an app rebuilt in place crashed at launch with "level0 is corrupted").
        static void MacBuild()
        {
            const string staging = "build/mac-staging/Hollowtide.app", final = "build/mac/Hollowtide.app";
            FileUtil.DeleteFileOrDirectory("build/mac-staging");
            Build(BuildTarget.StandaloneOSX, staging);
            var level0 = Path.Combine(staging, "Contents/Resources/Data/level0");
            if (!File.Exists(level0) || new FileInfo(level0).Length == 0) { Debug.LogError("mac build: level0 missing or empty, the old app is kept"); EditorApplication.Exit(1); return; }
            // macOS lets a running app be deleted, so nothing would refuse this swap: check first. Someone
            // may be playing it. The new build waits in build/mac-staging.
            if (AppIsRunning()) { Debug.LogError("mac build: the app is running, the swap is left undone; the new build waits in build/mac-staging"); EditorApplication.Exit(1); return; }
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

        static void Build(BuildTarget target, string output, BuildOptions extra = BuildOptions.None)
        {
            // A remade scene has new ids throughout, so it stays as it is unless it is missing or a
            // build asks with -remakescene. Its own content is in Make; the art table changes with the art.
            if (!File.Exists(ScenePath) || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-remakescene") >= 0) Make();
            else FillArtTable();
            KeepInstancingVariants();
            // The app and its program are both called Hollowtide.
            PlayerSettings.productName = "Hollowtide";
            PlayerSettings.forceSingleInstance = true;   // two copies at once panicked the Mac on 2026-11-06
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
            var report = UnityEditor.BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { ScenePath }, locationPathName = output, target = target, options = BuildOptions.CleanBuildCache | extra });
            var s = report.summary;
            Debug.Log($"build {s.result}: {output}, {s.totalSize / 1_000_000} MB, {s.totalTime.TotalSeconds:F0}s, {s.totalErrors} errors");
            if (s.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
            // A script saved while the build ran makes the app read its scene with the wrong field
            // layout ("level0 is corrupted" at launch): the editor laid the scene out with the old
            // script and the player was compiled from the new one. Refuse such a build.
            foreach (var f in Directory.GetFiles("Assets", "*.cs", SearchOption.AllDirectories))
                // Editor scripts never reach the app, and Unity ignores folders ending in ~ (UI/Check~).
                if (!f.Replace('\\', '/').Contains("/Editor/") && !f.Replace('\\', '/').Contains("~/") && File.GetLastWriteTime(f) > started.AddSeconds(-2))
                {
                    Debug.LogError($"build refused: {f} changed at {File.GetLastWriteTime(f):HH:mm:ss} while the build ran; run it again");
                    EditorApplication.Exit(1);
                }
        }
    }
}
