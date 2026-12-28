using UnityEditor;
using UnityEngine;

namespace SurviveI95.EditorTools
{
    /// <summary>
    /// How the radio's songs and pictures are read in. Whole songs (ThirdParty/Radio) are read from the disk as they play: unpacked, one
    /// would take a hundred megabytes. The stations' round pictures (Resources/RadioArt) keep a clean edge at any size.
    /// </summary>
    class RadioImport : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if (!assetPath.Contains("ThirdParty/Radio/Resources/Radio/") || assetPath.Contains("/Voices/")) return; var a = (AudioImporter)assetImporter; a.loadInBackground = true; a.forceToMono = false;
            var s = a.defaultSampleSettings; s.loadType = AudioClipLoadType.Streaming; s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = .85f; s.preloadAudioData = false; a.defaultSampleSettings = s;
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("Resources/RadioArt/")) return; var t = (TextureImporter)assetImporter; t.alphaIsTransparency = true; t.mipmapEnabled = true; t.filterMode = FilterMode.Trilinear; t.wrapMode = TextureWrapMode.Clamp; t.maxTextureSize = 1024; t.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
