// Editor-only batch build helper. Not included in player builds.
// Usage: Unity -batchmode -quit -projectPath <proj> -buildTarget Win64 -executeMethod KKBuild.BuildWin64 [-kkOut <path/to/Game.exe>]
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class KKBuild
{
    public static void BuildWin64()
    {
        string outPath = "/workspace/kk-build/win-player/KaijuKrasher.exe";
        var args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-kkOut");
        if (i >= 0 && i + 1 < args.Length) outPath = args[i + 1];

        string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0) scenes = new[] { "Assets/Scenes/SampleScene.unity" };

        // Building Windows players from Linux requires Mono. Force it for this build only.
        var prevBackend = PlayerSettings.GetScriptingBackend(BuildTargetGroup.Standalone);
        if (prevBackend != ScriptingImplementation.Mono2x)
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);

        try
        {
            var opts = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outPath,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None
            };
            Debug.Log("[KKBuild] Building " + string.Join(", ", scenes) + " -> " + outPath);
            BuildReport report = BuildPipeline.BuildPlayer(opts);
            Debug.Log("[KKBuild] Result: " + report.summary.result + ", errors: " + report.summary.totalErrors + ", size: " + report.summary.totalSize);
            if (report.summary.result != BuildResult.Succeeded)
                EditorApplication.Exit(1);
        }
        finally
        {
            if (prevBackend != ScriptingImplementation.Mono2x)
                PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, prevBackend);
        }
    }
}
