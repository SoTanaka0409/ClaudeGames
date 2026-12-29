using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace SkyCrossing.EditorTools
{
    /// <summary>
    /// 外部の素材（Assets/ThirdParty/）を読み込んだあとの確認用の道具。
    /// 模型ごとの大きさ・骨組みの種類・入っている動きの名前をログに出すだけで、設定は変えない。
    /// </summary>
    public static class SkyCrossingThirdPartyCheck
    {
        private const string Root = "Assets/ThirdParty/Quaternius";

        /// <summary>人物と動きの模型を調べてログに出す。</summary>
        [MenuItem("SkyCrossing/Check/Third Party (Quaternius)")]
        public static void Run()
        {
            var log = new StringBuilder("[ThirdPartyCheck] start\n");
            string[] folders = { Root + "/BaseCharacters/Models", Root + "/UAL1", Root + "/UAL2", Root + "/NatureMegaKit/Models" };
            foreach (string guid in AssetDatabase.FindAssets("t:Model", folders))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (importer == null || prefab == null)
                {
                    log.AppendLine($"[ThirdPartyCheck] 読めない：{path}");
                    continue;
                }

                bool isNature = path.Contains("NatureMegaKit");
                Bounds? bounds = null;
                foreach (Renderer r in prefab.GetComponentsInChildren<Renderer>(true))
                {
                    if (bounds.HasValue) { Bounds b = bounds.Value; b.Encapsulate(r.bounds); bounds = b; } else { bounds = r.bounds; }
                }
                string size = bounds.HasValue ? bounds.Value.size.ToString("F2") : "-";

                if (isNature)
                {
                    log.AppendLine($"[ThirdPartyCheck] NATURE {System.IO.Path.GetFileNameWithoutExtension(path)} size={size}");
                    continue;
                }

                string[] clips = importer.importedTakeInfos.Select(t => t.name).ToArray();
                log.AppendLine($"[ThirdPartyCheck] == {path} | rig={importer.animationType} size={size} clips={clips.Length}");
                if (clips.Length > 0)
                {
                    log.AppendLine("[ThirdPartyCheck]   " + string.Join(", ", clips));
                }
            }
            Debug.Log(log.ToString());
        }
    }
}
