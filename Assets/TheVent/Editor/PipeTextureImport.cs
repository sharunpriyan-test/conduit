using System;
using UnityEditor;
using UnityEngine;

internal sealed class PipeTextureImport : AssetPostprocessor
{
    private void OnPreprocessTexture()
    {
        const string root = "Assets/TheVent/Resources/Vent/";
        bool pipe = assetPath.StartsWith(root + "Pipes/", StringComparison.Ordinal);
        if (!pipe && assetPath != root + "WetPrint.png") return;
        var importer = (TextureImporter)assetImporter;
        importer.maxTextureSize = 1024;
        importer.mipmapEnabled = true;
        importer.wrapMode = pipe ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        importer.textureCompression = TextureImporterCompression.Compressed;
        importer.sRGBTexture = assetPath.EndsWith("Color.png", StringComparison.Ordinal) ||
            assetPath.EndsWith("/WetPrint.png", StringComparison.Ordinal);
        if (assetPath.EndsWith("Normal.png", StringComparison.Ordinal))
            importer.textureType = TextureImporterType.NormalMap;
    }
}

