using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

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

    // ---------------------------------------------------------------- store builds (tools/release/build.sh drives these)
    static string Env(string key, string fallback) { var v = Environment.GetEnvironmentVariable(key); return string.IsNullOrEmpty(v) ? fallback : v; }

    /// Version and build number come from the environment so a release never needs a hand edit.
    static void Stamp()
    {
        PlayerSettings.bundleVersion = Env("PUGNORA_VERSION", PlayerSettings.bundleVersion);
        int build = int.Parse(Env("PUGNORA_BUILD", "1"));
        PlayerSettings.Android.bundleVersionCode = build; PlayerSettings.iOS.buildNumber = build.ToString();
        ApplyIcons();
    }

    [MenuItem("Pugnora/Build Android App Bundle (store)")]
    public static void AndroidBundle()
    {
        // The upload key and its password live outside the repository; tools/release/make_keystore.sh writes this file.
        string props = Env("PUGNORA_RELEASE_PROPS", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".pugnora/release.properties"));
        if (!File.Exists(props)) { Console.WriteLine("BUILD Android Failed: no " + props + " (run tools/release/make_keystore.sh once)"); EditorApplication.Exit(1); return; }
        var kv = File.ReadAllLines(props).Where(l => l.Contains("=")).ToDictionary(l => l.Substring(0, l.IndexOf('=')).Trim(), l => l.Substring(l.IndexOf('=') + 1).Trim());
        PlayerSettings.Android.useCustomKeystore = true;
        PlayerSettings.Android.keystoreName = kv["keystore"]; PlayerSettings.Android.keystorePass = kv["password"];
        PlayerSettings.Android.keyaliasName = kv["alias"]; PlayerSettings.Android.keyaliasPass = kv["password"];
        PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)int.Parse(Env("PUGNORA_TARGET_SDK", "36"));
        EditorUserBuildSettings.buildAppBundle = true;
        Stamp();
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
        Build(BuildTarget.Android, "Builds/Pugnora.aab", BuildTargetGroup.Android);
    }

    [MenuItem("Pugnora/Build iOS Xcode project (store)")]
    public static void IOSStore()
    {
        PlayerSettings.iOS.appleEnableAutomaticSigning = true;
        PlayerSettings.iOS.appleDeveloperTeamID = Env("PUGNORA_TEAM", "");
        PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneOnly;   // the menus are laid out for wide phones; an iPad runs it as a phone app
        Stamp();
        Build(BuildTarget.iOS, "Builds/iOS-Store", BuildTargetGroup.iOS);
    }

    /// One picture for every launcher size, plus Android's two-layer adaptive icon. tools/release/icons.py makes the files.
    [MenuItem("Pugnora/Apply App Icons")]
    public static void ApplyIcons()
    {
        var icon = IconTexture("Assets/Icons/icon_1024.png", false);
        if (icon == null) { Console.WriteLine("ICONS missing: run tools/release/icons.py"); return; }
        PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
        var kind = UnityEditor.Android.AndroidPlatformIconKind.Adaptive;
        var adaptive = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
        var back = IconTexture("Assets/Icons/adaptive_bg.png", false); var front = IconTexture("Assets/Icons/adaptive_fg.png", true);
        foreach (var a in adaptive) a.SetTextures(back, front);
        PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, adaptive);
        AssetDatabase.SaveAssets();
    }

    /// After the engine's logo comes ours: the game's own picture behind its name.
    [MenuItem("Pugnora/Apply Launch Screen")]
    public static void ApplySplash()
    {
        var art = SpriteAt("Assets/Resources/Welcome.jpg"); var mark = SpriteAt("Assets/Icons/wordmark.png");
        if (art == null || mark == null) { Console.WriteLine("SPLASH missing: run tools/release/art.py"); return; }
        PlayerSettings.SplashScreen.show = true; PlayerSettings.SplashScreen.showUnityLogo = true;
        PlayerSettings.SplashScreen.unityLogoStyle = PlayerSettings.SplashScreen.UnityLogoStyle.LightOnDark;
        PlayerSettings.SplashScreen.drawMode = PlayerSettings.SplashScreen.DrawMode.AllSequential;
        PlayerSettings.SplashScreen.animationMode = PlayerSettings.SplashScreen.AnimationMode.Dolly;
        PlayerSettings.SplashScreen.background = art; PlayerSettings.SplashScreen.backgroundColor = new Color(0.02f, 0.03f, 0.07f);
        PlayerSettings.SplashScreen.overlayOpacity = 0.6f; PlayerSettings.SplashScreen.blurBackgroundImage = false;
        PlayerSettings.SplashScreen.logos = new[] { PlayerSettings.SplashScreenLogo.CreateWithUnityLogo(2f), PlayerSettings.SplashScreenLogo.Create(2.2f, mark) };
        AssetDatabase.SaveAssets();
        Console.WriteLine("SPLASH applied");
    }

    static Sprite SpriteAt(string path)
    {
        AssetDatabase.ImportAsset(path);
        if (AssetImporter.GetAtPath(path) is not TextureImporter t) return null;
        if (t.textureType != TextureImporterType.Sprite || t.mipmapEnabled)
        { t.textureType = TextureImporterType.Sprite; t.spriteImportMode = SpriteImportMode.Single; t.mipmapEnabled = false; t.maxTextureSize = 2048; t.SaveAndReimport(); }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static Texture2D IconTexture(string path, bool alpha)
    {
        AssetDatabase.ImportAsset(path);
        if (AssetImporter.GetAtPath(path) is not TextureImporter t) return null;
        if (t.textureCompression != TextureImporterCompression.Uncompressed || t.mipmapEnabled || t.npotScale != TextureImporterNPOTScale.None || (t.alphaSource != TextureImporterAlphaSource.None) != alpha)
        {
            t.textureCompression = TextureImporterCompression.Uncompressed; t.mipmapEnabled = false; t.npotScale = TextureImporterNPOTScale.None;
            t.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None; t.alphaIsTransparency = alpha;
            t.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    [MenuItem("Pugnora/Build iOS Simulator project")]
    public static void IOSSimulator()
    {
        var was = PlayerSettings.iOS.sdkVersion; PlayerSettings.iOS.sdkVersion = iOSSdkVersion.SimulatorSDK;
        var arch = PlayerSettings.iOS.simulatorSdkArchitecture; PlayerSettings.iOS.simulatorSdkArchitecture = AppleMobileArchitectureSimulator.ARM64;
        try { Build(BuildTarget.iOS, "Builds/iOS-sim", BuildTargetGroup.iOS); }
        finally { PlayerSettings.iOS.sdkVersion = was; PlayerSettings.iOS.simulatorSdkArchitecture = arch; }
    }
}
