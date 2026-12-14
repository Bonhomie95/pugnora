using UnityEditor;

/// Boxer FBX files are static hierarchies; animation is driven from BoxerClips.json at runtime.
public sealed class BoxerImport : AssetPostprocessor
{
    public override uint GetVersion() => 2;
    void OnPreprocessModel()
    {
        if (!assetPath.Contains("/Resources/Boxers/")) return;
        var m = (ModelImporter)assetImporter;
        m.useFileScale = false; m.globalScale = 1f; m.animationType = ModelImporterAnimationType.None; m.importAnimation = false;
        m.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
    }
}
