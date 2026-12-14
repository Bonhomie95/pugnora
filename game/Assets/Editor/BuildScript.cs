using System;
using UnityEditor;
using UnityEditor.Build.Reporting;

public static class BuildScript
{
    static void Build(BuildTarget t, string path, BuildTargetGroup g)
    {
        EditorUserBuildSettings.SwitchActiveBuildTarget(g, t);
        EnsureBaseMaterial();
        // the whole game is built from code, so engine-code stripping removes things it needs (black screen on device)
        PlayerSettings.stripEngineCode = false;
        PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.FromBuildTargetGroup(g), ManagedStrippingLevel.Minimal);
        var opts = new BuildPlayerOptions { scenes = new[] { "Assets/Scenes/Main.unity" }, locationPathName = path, target = t, options = BuildOptions.None };
        var r = BuildPipeline.BuildPlayer(opts);
        Console.WriteLine("BUILD " + t + " " + r.summary.result + " errors=" + r.summary.totalErrors + " size=" + r.summary.totalSize);
        if (r.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
    }

    public static void EnsureBaseMaterial()
    {
        const string path = "Assets/Resources/Base.mat";
        var m = AssetDatabase.LoadAssetAtPath<UnityEngine.Material>(path);
        if (m == null) { m = new UnityEngine.Material(UnityEngine.Shader.Find("Standard")); AssetDatabase.CreateAsset(m, path); }
        // keeps the glow variant (hit flash, punch warning) in the build; Unity drops the keyword if the colour is pure black
        m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new UnityEngine.Color(0.004f, 0.004f, 0.004f));
        m.globalIlluminationFlags = UnityEngine.MaterialGlobalIlluminationFlags.RealtimeEmissive;
        EditorUtility.SetDirty(m); AssetDatabase.SaveAssets();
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

    [MenuItem("Pugnora/Build iOS Simulator project")]
    public static void IOSSimulator()
    {
        var was = PlayerSettings.iOS.sdkVersion; PlayerSettings.iOS.sdkVersion = iOSSdkVersion.SimulatorSDK;
        var arch = PlayerSettings.iOS.simulatorSdkArchitecture; PlayerSettings.iOS.simulatorSdkArchitecture = AppleMobileArchitectureSimulator.ARM64;
        try { Build(BuildTarget.iOS, "Builds/iOS-sim", BuildTargetGroup.iOS); }
        finally { PlayerSettings.iOS.sdkVersion = was; PlayerSettings.iOS.simulatorSdkArchitecture = arch; }
    }
}
