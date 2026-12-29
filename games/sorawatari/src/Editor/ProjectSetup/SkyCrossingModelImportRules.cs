using UnityEditor;
using UnityEngine;

namespace SkyCrossing.EditorTools
{
    /// <summary>
    /// 自作の模型（Blender から書き出した FBX）と色見本を読み込むときの決まり。
    /// ・大きさ1、ファイルの単位を使う。
    /// ・向きの焼き込み（Bake Axis Conversion）は使わない：2026-12-28 に試したところ、
    ///   Blender 側の書き出し設定と重なって +X と +Z が逆になったため。向きは Blender の書き出し（Apply Transform）でそろえる。
    /// ・名前の終わりが「_Col」の部品は、当たり判定（MeshCollider）にして、見た目には出さない。
    /// ・色見本（名前が「Palette」を含む画像）は、色がにじまないよう Point・圧縮なし・縮小画像なしにする。
    /// 外部の素材（Assets/ThirdParty/）には手を出さない。
    /// </summary>
    public sealed class SkyCrossingModelImportRules : AssetPostprocessor
    {
        private const string OwnModelsFolder = "Assets/_Project/Models/";
        private const string CollisionSuffix = "_Col";

        private bool IsOwnModelAsset => assetPath.StartsWith(OwnModelsFolder);

        private void OnPreprocessModel()
        {
            if (!IsOwnModelAsset)
            {
                return;
            }

            var importer = (ModelImporter)assetImporter;
            importer.bakeAxisConversion = false;
            importer.globalScale = 1f;
            importer.useFileScale = true;
        }

        private void OnPostprocessModel(GameObject root)
        {
            if (!IsOwnModelAsset)
            {
                return;
            }

            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.name.EndsWith(CollisionSuffix) || filter.sharedMesh == null)
                {
                    continue;
                }

                MeshCollider collider = filter.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = filter.sharedMesh;

                // 見た目には出さない（当たり判定だけ残す）
                var renderer = filter.GetComponent<MeshRenderer>();
                if (renderer != null)
                {
                    Object.DestroyImmediate(renderer);
                }
            }
        }

        private void OnPreprocessTexture()
        {
            if (!IsOwnModelAsset || !assetPath.Contains("Palette"))
            {
                return;
            }

            var importer = (TextureImporter)assetImporter;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
        }
    }
}
