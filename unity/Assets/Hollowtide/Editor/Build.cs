using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Hollowtide.Editor
{
    // Headless helpers called from the Makefile with -executeMethod.
    public static class Build
    {
        const string ScenePath = "Assets/Hollowtide/Scenes/CastShowcase.unity";

        // The scene is one empty object carrying the CastShowcase script; everything else is
        // built by code at start, the same way the Godot scene works.
        [MenuItem("Hollowtide/Make scene")]
        public static void MakeScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("CastShowcase").AddComponent<CastShowcase>();
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Color.black;
            RenderSettings.skybox = null;
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("scene saved: " + ScenePath);
        }

        public static void Mac() => Run(BuildTarget.StandaloneOSX, "build/showcase/CastShowcase.app");

        public static void Web()
        {
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            Run(BuildTarget.WebGL, "build/web");
        }

        static void Run(BuildTarget target, string output)
        {
            MakeScene();
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = output,
                target = target,
                options = BuildOptions.None,
            });
            var s = report.summary;
            Debug.Log($"build {s.result}: {output}, {s.totalSize / 1_000_000} MB, {s.totalTime.TotalSeconds:F0}s, {s.totalErrors} errors");
            if (s.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }

    // Character models: keep their animations as plain clips (the "Legacy" kind) so the scripts
    // can cross fade them by name without building an animation state machine.
    public class ModelImport : AssetPostprocessor
    {
        void OnPreprocessModel()
        {
            if (!assetPath.Contains("/Hollowtide/Resources/")) return;
            var importer = (ModelImporter)assetImporter;
            importer.animationType = assetPath.Contains("/Characters/") ? ModelImporterAnimationType.Legacy : ModelImporterAnimationType.None;
            importer.importAnimation = assetPath.Contains("/Characters/");
            // The Main scene bakes character animation frames into combined meshes, which needs readable meshes.
            importer.isReadable = assetPath.Contains("/Characters/") || assetPath.Contains("/Props/");
        }
    }
}
