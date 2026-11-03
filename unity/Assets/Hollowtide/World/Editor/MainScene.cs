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

        // Lists every model and texture shift-content placed in Art/Models into the art table the scene
        // reads by name (World/Resources/World/ArtTable.asset).
        public static void FillArtTable()
        {
            const string path = "Assets/Hollowtide/World/Resources/World/ArtTable.asset";
            var table = AssetDatabase.LoadAssetAtPath<ArtTable>(path);
            if (table == null) { table = ScriptableObject.CreateInstance<ArtTable>(); AssetDatabase.CreateAsset(table, path); }
            table.ModelNames.Clear(); table.Models.Clear(); table.TextureNames.Clear(); table.Textures.Clear();
            foreach (var guid in AssetDatabase.FindAssets("t:GameObject", new[] { "Assets/Hollowtide/Art/Models" }))
            {
                var p = AssetDatabase.GUIDToAssetPath(guid);
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                if (go == null) continue;
                table.ModelNames.Add(Path.GetFileNameWithoutExtension(p));
                table.Models.Add(go);
            }
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Hollowtide/Art/Models" }))
            {
                var p = AssetDatabase.GUIDToAssetPath(guid);
                table.TextureNames.Add(Path.GetFileNameWithoutExtension(p));
                table.Textures.Add(AssetDatabase.LoadAssetAtPath<Texture2D>(p));
            }
            EditorUtility.SetDirty(table);
            AssetDatabase.SaveAssets();
            Debug.Log($"art table: {table.Models.Count} models, {table.Textures.Count} textures");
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
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            Build(BuildTarget.WebGL, "build/web-main");
        }

        public static void Mac() => Build(BuildTarget.StandaloneOSX, "build/mac/Hollowtide.app");

        static void Build(BuildTarget target, string output)
        {
            Make();
            // The app and its program are both called Hollowtide.
            PlayerSettings.productName = "Hollowtide";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone, "com.hollowtide.game");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
            var report = UnityEditor.BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { ScenePath }, locationPathName = output, target = target, options = BuildOptions.CleanBuildCache });
            var s = report.summary;
            Debug.Log($"build {s.result}: {output}, {s.totalSize / 1_000_000} MB, {s.totalTime.TotalSeconds:F0}s, {s.totalErrors} errors");
            if (s.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
