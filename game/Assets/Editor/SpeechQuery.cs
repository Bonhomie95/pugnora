using System.IO;
using UnityEditor.Android;

/// Android 11 hides other apps' services unless they are asked for: without this no speech engine is found.
public class SpeechQuery : IPostGenerateGradleAndroidProject
{
    public int callbackOrder => 0;

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        var file = Path.Combine(path, "src/main/AndroidManifest.xml");
        var xml = File.ReadAllText(file);
        if (!xml.Contains("android.permission.INTERNET"))
            xml = xml.Replace("</manifest>", "  <uses-permission android:name=\"android.permission.INTERNET\" />\n</manifest>");
        if (xml.Contains("TTS_SERVICE")) { File.WriteAllText(file, xml); return; }
        File.WriteAllText(file, xml.Replace("</manifest>", "  <queries><intent><action android:name=\"android.intent.action.TTS_SERVICE\" /></intent></queries>\n" +
            "  <uses-permission android:name=\"android.permission.VIBRATE\" />\n</manifest>"));   // for the taps in Haptic.cs
    }
}

#if UNITY_IOS
public static class ClubNetworkPermission
{
    [UnityEditor.Callbacks.PostProcessBuild]
    public static void Explain(UnityEditor.BuildTarget target, string path)
    {
        if (target != UnityEditor.BuildTarget.iOS) return;
        var plist = new UnityEditor.iOS.Xcode.PlistDocument();
        var file = Path.Combine(path, "Info.plist");
        plist.ReadFromFile(file);
        plist.root.SetString("NSLocalNetworkUsageDescription", "Host or join a Pugnora bout with another player on your Wi-Fi.");
        plist.root.SetBoolean("ITSAppUsesNonExemptEncryption", false);   // no encryption of our own: skips the export question on every upload
        plist.WriteToFile(file);
    }
}
#endif
