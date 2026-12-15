using UnityEditor;

/// Boxer FBX files are static hierarchies; animation is driven from BoxerClips.json at runtime.
public sealed class BoxerImport : AssetPostprocessor
{
    public override uint GetVersion() => 3;
    void OnPreprocessTexture()
    {   // muscle relief and kit marks are numbers, not colours
        if (assetPath.Contains("/Resources/Humans/nrm_") || assetPath.Contains("/Resources/Humans/kit_")) ((TextureImporter)assetImporter).sRGBTexture = false;
    }
    void OnPreprocessModel()
    {
        if (!assetPath.Contains("/Resources/Boxers/")) return;
        var m = (ModelImporter)assetImporter;
        m.useFileScale = false; m.globalScale = 1f; m.animationType = ModelImporterAnimationType.None; m.importAnimation = false;
        m.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
    }
}
