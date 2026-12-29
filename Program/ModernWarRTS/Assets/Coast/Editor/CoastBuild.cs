using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class CoastBuild
{
    const string PathInProject = "Assets/Coast/Stage.unity";

    public static void Configure()
    {
        GraphicsSettings.defaultRenderPipeline = null;
        int previous = QualitySettings.GetQualityLevel();
        for (int i = 0; i < QualitySettings.names.Length; ++i)
        {
            QualitySettings.SetQualityLevel(i, false);
            QualitySettings.renderPipeline = null;
        }
        QualitySettings.SetQualityLevel(previous);
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultIsNativeResolution = false;
        PlayerSettings.defaultScreenWidth = 1440;
        PlayerSettings.defaultScreenHeight = 810;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.SplashScreen.show = false;
        if (!File.Exists(PathInProject))
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("청람 해안 | Stage", typeof(Coast.CoastGame));
            if (!EditorSceneManager.SaveScene(scene, PathInProject))
                throw new Exception("Could not save scene.");
        }
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(PathInProject, true) };
        AssetDatabase.SaveAssets();
        Debug.Log("COAST_CONFIG_OK " + GraphicsSettings.currentRenderPipeline);
    }

    [MenuItem("Coast/Build Windows")]
    public static void Windows()
    {
        if (!File.Exists(PathInProject)) Configure();
        Directory.CreateDirectory("Builds/Windows");
        var build = BuildPipeline.BuildPlayer(new[] {PathInProject}, "Builds/Windows/Bunkoon.exe",
            BuildTarget.StandaloneWindows64, BuildOptions.None);
        if (build.summary.result != BuildResult.Succeeded)
            throw new Exception("Player build failed: " + build.summary.result);
        Debug.Log("COAST_BUILD_OK " + build.summary.totalSize);
    }
}
