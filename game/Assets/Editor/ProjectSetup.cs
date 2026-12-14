using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

public static class ProjectSetup
{
    [MenuItem("Pugnora/Apply Project Settings")]
    public static void Apply()
    {
        PlayerSettings.companyName = "Bonhomie LLC"; PlayerSettings.productName = "Pugnora";
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "dev.bonhomieinc.pugnora");
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, "dev.bonhomieinc.pugnora");
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.allowedAutorotateToPortrait = false; PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true; PlayerSettings.allowedAutorotateToLandscapeRight = true;
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Main.unity");
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Scenes/Main.unity", true) };
        AssetDatabase.SaveAssets();
    }
}
