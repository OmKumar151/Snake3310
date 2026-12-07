using UnityEditor;
using UnityEngine;

/// <summary>
/// Import rules for the generated art and audio (Tools/generate_assets.py),
/// so re-generating never needs manual Inspector tweaks.
/// </summary>
public class ArtImportSettings : AssetPostprocessor
{
    private const string ArtRoot = "Assets/Art/";
    private const string AudioRoot = "Assets/Audio/";

    private void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(ArtRoot)) return;

        var importer = (TextureImporter)assetImporter;
        string file = System.IO.Path.GetFileNameWithoutExtension(assetPath);

        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.filterMode = FilterMode.Bilinear;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.npotScale = TextureImporterNPOTScale.None;

        // Snake body textures are sampled by a LineRenderer, not drawn as sprites.
        if (file.StartsWith("body_"))
        {
            importer.textureType = TextureImporterType.Default;
            importer.wrapModeU = TextureWrapMode.Repeat;
            importer.wrapModeV = TextureWrapMode.Clamp;
            return;
        }

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.wrapMode = TextureWrapMode.Clamp;

        bool world = assetPath.Contains("/Snake/") || assetPath.Contains("/Food/") ||
                     assetPath.Contains("/PowerUps/") || assetPath.Contains("/FX/") ||
                     assetPath.Contains("/Board/");
        importer.spritePixelsPerUnit = world ? 128 : 100;

        // 2x2 checker used to preview the board in the editor: one pixel per cell.
        if (file == "board_checker")
        {
            importer.filterMode = FilterMode.Point;
            importer.spritePixelsPerUnit = 1;
        }

        Vector4 border = Vector4.zero;
        switch (file)
        {
            case "ui_rounded": border = Vector4.one * 40; break;
            case "ui_panel": border = Vector4.one * 76; break;
            case "ui_shadow": border = Vector4.one * 100; break;
            case "board_frame": border = Vector4.one * 32; break;
        }

        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        bool fullRect = border != Vector4.zero || file == "board_checker";
        settings.spriteMeshType = fullRect ? SpriteMeshType.FullRect : SpriteMeshType.Tight;
        settings.spriteBorder = border;
        importer.SetTextureSettings(settings);
    }

    private void OnPreprocessAudio()
    {
        if (!assetPath.StartsWith(AudioRoot)) return;

        var importer = (AudioImporter)assetImporter;
        bool music = assetPath.Contains("music");

        AudioImporterSampleSettings s = importer.defaultSampleSettings;
        s.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
        s.compressionFormat = music ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
        s.quality = 0.6f;
        importer.defaultSampleSettings = s;
        importer.forceToMono = true;
    }
}
