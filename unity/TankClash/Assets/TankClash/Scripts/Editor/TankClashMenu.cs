#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TankClash.EditorTools
{
    public static class TankClashMenu
    {
        const string ScenePath = "Assets/TankClash/TankClash.unity";

        [MenuItem("Tank Clash/Create and Open Scene")]
        static void CreateScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("TankClash").AddComponent<Game>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuild();
            Debug.Log("Tank Clash scene saved to " + ScenePath + ". Press Play.");
        }

        [MenuItem("Tank Clash/Set Portrait Player Settings")]
        static void Portrait()
        {
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            Debug.Log("Default orientation set to Portrait. In the Game view pick a 1080x1920 (portrait) resolution.");
        }

        static void AddToBuild()
        {
            var list = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (list.Exists(s => s.path == ScenePath)) return;
            list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
#endif
