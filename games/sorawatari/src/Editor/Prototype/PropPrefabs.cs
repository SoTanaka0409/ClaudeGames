using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SkyCrossing.EditorTools
{
    /// <summary>
    /// 飛んでいる最中に出す物（矢・光の粒・目的地の輪・地図の印）の模型を、実行中に読み込める入れ物（Resources/Props の prefab）にする。
    /// 元は Models/ の FBX（自作の模型）。当たりは付けない。
    /// </summary>
    internal static class PropPrefabs
    {
        private const string Out = "Assets/_Project/Resources/Props";

        private static readonly Dictionary<string, string> Hex = new Dictionary<string, string>
        {
            { "wood", "7A4E36" }, { "iron", "5E6673" }, { "feather", "4C8DB8" }, { "brass", "C99B46" }, { "light", "BDF4FF" }, { "roof", "4C8DB8" },
        };

        internal static void BuildAll()
        {
            PrototypeSceneBuilder.EnsureFolder(Out);
            Make("Assets/_Project/Models/Props/Prop_Arrow_v1.fbx", "ArrowModel");
            Make("Assets/_Project/Models/Markers/Marker_WindFeather_v1.fbx", "FeatherMarker");
            Make("Assets/_Project/Models/Markers/Marker_WindRing_v1.fbx", "RingMarker");
            Make("Assets/_Project/Models/Markers/Marker_MapPin_v1.fbx", "PinMarker");
            AssetDatabase.SaveAssets();
        }

        private static void Make(string fbx, string name)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            if (src == null)
            {
                Debug.LogWarning("[Props] 模型が無い：" + fbx);
                return;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = name;
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                Material[] ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                {
                    string key = ms[i] != null ? ms[i].name.Split(' ')[0].Split('.')[0] : "wood";
                    ColorUtility.TryParseHtmlString("#" + (Hex.TryGetValue(key, out string h) ? h : "CCCCCC"), out Color c);
                    ms[i] = key == "light" ? PrototypeSceneBuilder.Unlit("Prop_" + key, c) : PrototypeSceneBuilder.Lit("Prop_" + key, c);
                }
                r.sharedMaterials = ms;
            }
            PrefabUtility.SaveAsPrefabAsset(go, Out + "/" + name + ".prefab");
            Object.DestroyImmediate(go);
        }
    }
}
