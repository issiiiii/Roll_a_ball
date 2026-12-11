using System;
using System.IO;
using CoinCircuit;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class ProjectSetup
{
    [MenuItem("Coin Circuit/Create Scene and Build Windows")]
    public static void CreateAndBuild()
    {
        Directory.CreateDirectory("Assets/Scenes");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        new GameObject("Coin Circuit - Game").AddComponent<RollGame>();
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/CoinCircuit.unity");
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Scenes/CoinCircuit.unity", true) };
        PlayerSettings.companyName = "Sorao";
        PlayerSettings.productName = "Coin Circuit";
        PlayerSettings.defaultScreenWidth = 1280; PlayerSettings.defaultScreenHeight = 800;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = false;
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        QualitySettings.vSyncCount = 1;
        Assert(RollGame.CalculateScore(20, 2, 12.2f, true) == 2160, "clear score");
        Assert(RollGame.CalculateScore(3, 1, 0, false) == 250, "timeout score");
        Assert(RollGame.CalculateScore(0, 5, 0, false) == 0, "score floor");
        Assert(RollGame.CalculateScore(20, 0, 0, true) == 2000, "zero-time clear");
        Debug.Log("SCORING CHECKS PASSED (4)");
        AssetDatabase.SaveAssets();
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes = new[] { "Assets/Scenes/CoinCircuit.unity" },
            locationPathName = "Build/Windows/CoinCircuit.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.Development
        });
        if (report.summary.result != BuildResult.Succeeded) throw new Exception("Build failed: " + report.summary.result);
        Debug.Log("COIN CIRCUIT BUILD SUCCEEDED");
    }
    static void Assert(bool condition, string name) { if (!condition) throw new Exception("Failed: " + name); }
}
