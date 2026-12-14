using System;
using UnityEditor;
using UnityEngine;

internal sealed class PlayerTextureImport : AssetPostprocessor
{
    private void OnPreprocessTexture()
    {
        const string root = "Assets/TheVent/Resources/Vent/Player/";
        if (!assetPath.StartsWith(root, StringComparison.Ordinal)) return;
        var importer = (TextureImporter)assetImporter;
        bool normal = assetPath.EndsWith("Normal.jpg", StringComparison.Ordinal) || assetPath.EndsWith("Normal.png", StringComparison.Ordinal);
        importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        importer.sRGBTexture = !normal;
        importer.maxTextureSize = 2048;
        importer.mipmapEnabled = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.textureCompression = TextureImporterCompression.Compressed;
    }
}
