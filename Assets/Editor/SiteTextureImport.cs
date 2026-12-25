using UnityEditor;
using UnityEngine;

namespace SurviveI95.EditorTools
{
    /// <summary>How the gas stations' pictures (Resources/Sites, painted by Tools/art/site_textures.py) are read in: _n is bumps, _r is
    /// numbers and not a color, and all of them stay sharp at a slant.</summary>
    class SiteTextureImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("Resources/Sites/")) return; var t = (TextureImporter)assetImporter; string n = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            t.anisoLevel = 8; t.mipmapEnabled = true; t.maxTextureSize = 2048; t.wrapMode = n.StartsWith("signs") || n.StartsWith("neon") ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            if (n.EndsWith("_n")) t.textureType = TextureImporterType.NormalMap; else if (n.EndsWith("_r")) t.sRGBTexture = false;
            if (n.StartsWith("signs") || n.StartsWith("neon")) { t.alphaIsTransparency = true; t.mipMapsPreserveCoverage = true; t.alphaTestReferenceValue = .5f; }
        }
    }
}
