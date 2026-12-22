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
        if (xml.Contains("TTS_SERVICE")) return;
        File.WriteAllText(file, xml.Replace("</manifest>", "  <queries><intent><action android:name=\"android.intent.action.TTS_SERVICE\" /></intent></queries>\n" +
            "  <uses-permission android:name=\"android.permission.VIBRATE\" />\n</manifest>"));   // for the taps in Haptic.cs
    }
}
