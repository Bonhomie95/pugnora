using System;
using UnityEditor;
using UnityEditor.Build.Reporting;

public static class BuildScript
{
    static void Build(BuildTarget t, string path, BuildTargetGroup g)
    {
        EditorUserBuildSettings.SwitchActiveBuildTarget(g, t);
        var opts = new BuildPlayerOptions { scenes = new[] { "Assets/Scenes/Main.unity" }, locationPathName = path, target = t, options = BuildOptions.None };
        var r = BuildPipeline.BuildPlayer(opts);
        Console.WriteLine("BUILD " + t + " " + r.summary.result + " errors=" + r.summary.totalErrors + " size=" + r.summary.totalSize);
        if (r.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
    }

    [MenuItem("Pugnora/Build Android APK")]
    public static void Android()
    {
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
        Build(BuildTarget.Android, "Builds/Pugnora.apk", BuildTargetGroup.Android);
    }

    [MenuItem("Pugnora/Build iOS Xcode project")]
    public static void IOS() => Build(BuildTarget.iOS, "Builds/iOS", BuildTargetGroup.iOS);
}
