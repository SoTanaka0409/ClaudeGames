using UnityEditor;
using UnityEngine;

namespace SkyCrossing.EditorTools
{
    /// <summary>Resources/UI の絵を、スプライト（9分割の枠つき・圧縮なし）として取り込む。</summary>
    public sealed class UiArtImporter : AssetPostprocessor
    {
        private static int BorderFor(string name)
        {
            if (name.StartsWith("panel_")) return 48;
            if (name.StartsWith("btn_")) return 34;
            if (name == "bar_back") return 14;
            if (name == "bar_fill") return 12;
            if (name == "keycap") return 14;
            return 0;
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.Contains("/Resources/UI/"))
            {
                return;
            }
            var ti = (TextureImporter)assetImporter;
            string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            int border = BorderFor(name);
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = 100f;
            ti.spriteBorder = new Vector4(border, border, border, border);
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.filterMode = FilterMode.Bilinear;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.wrapMode = TextureWrapMode.Clamp;
        }
    }
}
