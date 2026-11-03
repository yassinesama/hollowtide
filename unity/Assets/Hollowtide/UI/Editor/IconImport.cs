using UnityEditor;

namespace Hollowtide.UI.Editor
{
    // Every PNG under UI/Resources/Icons comes in as a UI sprite: alpha is transparency, no mipmaps,
    // no compression blur, so the 128 px pictures stay crisp on the buttons.
    public class IconImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').Contains("/Hollowtide/UI/Resources/Icons/")) return;
            var t = (TextureImporter)assetImporter;
            t.textureType = TextureImporterType.Sprite;
            t.spriteImportMode = SpriteImportMode.Single;
            t.alphaIsTransparency = true;
            t.mipmapEnabled = false;
            t.textureCompression = TextureImporterCompression.Uncompressed;
            t.wrapMode = UnityEngine.TextureWrapMode.Clamp;
        }
    }
}
