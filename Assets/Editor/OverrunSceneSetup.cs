using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Overrun.EditorTools
{
    /// <summary>
    /// First-open convenience: creates Assets/Scenes/Main.unity containing a single "Bootstrap" object,
    /// registers it in Build Settings and opens it. Everything else is built at runtime.
    /// </summary>
    [InitializeOnLoad]
    public static class OverrunSceneSetup
    {
        const string SceneFolder = "Assets/Scenes";
        const string ScenePath = "Assets/Scenes/Main.unity";

        static OverrunSceneSetup()
        {
            EditorApplication.delayCall += AutoSetup;
        }

        static void AutoSetup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!File.Exists(ScenePath))
            {
                BuildScene();
                return;
            }
            EnsureBuildSettings();
            Scene active = SceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(active.path) && !active.isDirty)
                EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Overrun/Rebuild Main Scene")]
        public static void Rebuild()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Overrun] Exit Play mode before rebuilding the scene.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildScene();
        }

        static void BuildScene()
        {
            if (!AssetDatabase.IsValidFolder(SceneFolder)) AssetDatabase.CreateFolder("Assets", "Scenes");
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject go = new GameObject("Bootstrap");
            go.AddComponent<Overrun.Core.Bootstrap>();
            // Fog is enabled at runtime; saving it in the scene keeps the fog shader variants in player builds
            // (automatic fog-mode stripping looks at scene settings).
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.011f;
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();
            EnsureBuildSettings();
            EditorSceneManager.OpenScene(ScenePath);
            Debug.Log("[Overrun] Created " + ScenePath + " - press Play.");
        }

        static void EnsureBuildSettings()
        {
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
            if (scenes.Length == 1 && scenes[0].path == ScenePath && scenes[0].enabled) return;
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }
    }
}
