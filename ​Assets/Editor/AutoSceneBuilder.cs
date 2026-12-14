#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public class AutoSceneBuilder : IPreprocessBuildWithReport
{
    private const string SceneFolder = "Assets/Scenes";
    private const string StartupScenePath = "Assets/Scenes/StartupScene.unity";
    private const string ArenaScenePath = "Assets/Scenes/ArenaScene.unity";

    public int callbackOrder => 0;

    // Runs automatically before Unity builds an APK / Player (including via GameCI)
    public void OnPreprocessBuild(BuildReport report)
    {
        BuildAllScenes();
    }

    [MenuItem("VR Sandbox/Build Startup and Arena Scenes")]
    public static void BuildAllScenesMenu()
    {
        BuildAllScenes();
        EditorUtility.DisplayDialog("VR Sandbox", "Created and wired StartupScene and ArenaScene.", "OK");
    }

    public static void BuildAllScenes()
    {
        if (!Directory.Exists(SceneFolder))
        {
            Directory.CreateDirectory(SceneFolder);
        }

        EnsureEventSystemInCurrentOrNewScene();
        CreateStartupScene();
        CreateArenaScene();

        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(StartupScenePath, true),
            new EditorBuildSettingsScene(ArenaScenePath, true)
        };

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    private static void CreateStartupScene()
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        GameObject camObj = new GameObject("Main Camera");
        camObj.tag = "MainCamera";
        Camera cam = camObj.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        camObj.AddComponent<AudioListener>();

        EnsureEventSystem();

        GameObject canvasObj = new GameObject("GeminiSplashCanvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvasObj.AddComponent<CanvasScaler>();
        canvasObj.AddComponent<GraphicRaycaster>();
        CanvasGroup canvasGroup = canvasObj.AddComponent<CanvasGroup>();

