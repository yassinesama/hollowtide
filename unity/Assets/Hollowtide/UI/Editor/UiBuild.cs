using System.IO;
using Hollowtide.UI.Test;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Hollowtide.UI.Editor
{
    // Headless helpers for the UI, run with -executeMethod:
    //   Hollowtide.UI.Editor.UiBuild.MakeAll   makes the prefab and the UI test scene
    //   Hollowtide.UI.Editor.UiBuild.Mac       also builds the test scene as a Mac app (unity/build/ui-mac)
    // The Mac app run with -uishots takes the review screenshots into UI_SHOTS_DIR and quits.
    public static class UiBuild
    {
        public const string PrefabPath = "Assets/Hollowtide/UI/Prefabs/HollowtideUI.prefab";
        public const string ScenePath = "Assets/Hollowtide/UI/Scenes/UI.unity";

        [MenuItem("Hollowtide/UI/Make prefab and test scene")]
        public static void MakeAll()
        {
            MakePrefab();
            MakeScene();
        }

        // The one root prefab shift-world drops into Main. It holds only the entry component;
        // the bar, strip and panels are built by code when Bind is called.
        public static void MakePrefab()
        {
            var go = new GameObject("HollowtideUI");
            go.layer = 5;
            go.AddComponent<HollowtideUI>();
            PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            Object.DestroyImmediate(go);
            Debug.Log("prefab saved: " + PrefabPath);
        }

        public static void MakeScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var ui = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var boot = new GameObject("UiTestBoot").AddComponent<UiTestBoot>();
            boot.ui = ui.GetComponent<HollowtideUI>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("scene saved: " + ScenePath);
        }

        public static void Mac()
        {
            MakeAll();
            const string output = "build/ui-mac/HollowtideUI.app";
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
            var report = UnityEditor.BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = output,
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.None,
            });
            var s = report.summary;
            Debug.Log($"ui build {s.result}: {output}, {s.totalSize / 1_000_000} MB, {s.totalTime.TotalSeconds:F0}s, {s.totalErrors} errors");
            if (s.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
