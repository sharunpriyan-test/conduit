using UnityEditor;
using UnityEngine;

internal sealed class InterfaceImport : AssetPostprocessor
{
    private void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/TheVent/Resources/Vent/Interface/")) return;
        var importer = (TextureImporter)assetImporter;
        importer.npotScale = TextureImporterNPOTScale.None;
        bool preview = assetPath.Contains("/Interface/Shots/");
        importer.maxTextureSize = preview ? 512 : 2048;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.filterMode = FilterMode.Bilinear;
        importer.mipmapEnabled = false;
        importer.isReadable = false;
        bool transparent = !preview && assetPath.EndsWith(".png") && !assetPath.Contains("/Interface/Final");
        importer.alphaIsTransparency = transparent;
        importer.textureCompression = transparent ? TextureImporterCompression.Uncompressed : TextureImporterCompression.Compressed;
    }
}
