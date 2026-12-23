#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MultiArena.EditorTools
{
    /// <summary>
    /// First-open setup: creates Assets/Scenes/Main.unity (the game UI builds itself at runtime, so the scene is just a camera),
    /// registers it in Build Settings and configures a resizable 1280x720 window so the game works on laptops/desktops.
    /// Also available as MultiArena > Create Main Scene.
    /// </summary>
    [InitializeOnLoad]
    public static class ProjectSetup
    {
        private const string ScenePath = "Assets/Scenes/Main.unity";

        static ProjectSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (!File.Exists(ScenePath)) CreateMainScene();
            };
        }

        [MenuItem("MultiArena/Create Main Scene")]
        public static void CreateMainScene()
        {
            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            // desktop-friendly defaults: windowed, resizable, keeps running when you alt-tab to the server console
            PlayerSettings.runInBackground = true;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.resizableWindow = true;
            // phones: the layout is landscape only, and must stay clear of the camera notch
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.Android.renderOutsideSafeArea = false;
            PlayerSettings.companyName = "MultiArena";
            PlayerSettings.productName = "MultiArena";

            AssetDatabase.SaveAssets();
            Debug.Log("MultiArena: created " + ScenePath + ", added it to Build Settings and set a resizable 1280x720 window. Press Play.");
        }
    }
}
#endif
