using System;
using UnityEditor;
using UnityEngine;
using SkyCrossing.World;

namespace SkyCrossing.EditorTools
{
    /// <summary>
    /// 空賊の陣地（G2）と嵐の島（G3）を、game-3dmodel の模型で作る。町と同じ置き方（TownBuilder.Place）を使う。
    /// 当たりは模型の _Col、遠くは軽い形（DistanceDetail）。旗の布は別の物（Flag）なので、解放で色を変えられる。
    /// </summary>
    internal static class CampBuilder
    {
        internal const string CampFolder = "Assets/_Project/Models/Camp";

        internal static bool HasModels => AssetDatabase.LoadAssetAtPath<GameObject>(CampFolder + "/EnemyFlag_v1.fbx") != null
                                          && AssetDatabase.LoadAssetAtPath<GameObject>(CampFolder + "/StormIsland_v1.fbx") != null;

        /// <summary>陣地の飾り（旗・テント・見張り台・柵・焚き火・武器立て・木箱）。戻り値は旗の布。</summary>
        internal static Renderer BuildCamp(Transform parent, Vector3 center, Func<float, float, float> groundY)
        {
            GameObject Put(string file, float x, float z, float yawDeg)
            {
                var pos = new Vector3(center.x + x, groundY(center.x + x, center.z + z) - 0.05f, center.z + z);
                return TownBuilder.Place(file, pos, Quaternion.Euler(0f, yawDeg, 0f), parent, null, CampFolder, 70f);
            }

            GameObject flagGo = Put("EnemyFlag_v1", 0f, 0f, 0f);
            Put("Tent_L_v1", 0f, 12f, 180f);
            Put("Tent_S_v1", -9f, 12f, 160f);
            Put("WatchTower_v1", -14f, -5f, 90f);
            Put("Campfire_v1", 3f, -1f, 0f);
            Put("WeaponRack_v1", -8f, 1f, 90f);
            Put("CrateStack_v1", 6f, 10f, 200f);
            Put("CrateStack_v1", 12f, 8f, 90f);
            // 柵：西は x=-11 の線（北南に3区画×2）、東は x=11 の線。2m ずつ並べる。
            for (int i = 0; i < 6; i++) Put("Palisade_v1", -11f, -5f + i * 2f + 1f, 90f);
            for (int i = 0; i < 4; i++) Put("Palisade_v1", 11f, -3f + i * 2f + 1f, 90f);

            // 焚き火の炎のゆらぎと明かり
            foreach (var fire in parent.GetComponentsInChildren<Transform>(true))
            {
                if (fire.name == "Campfire")
                {
                    var l = new GameObject("FireLight").AddComponent<Light>();
                    l.transform.SetParent(fire, false);
                    l.transform.localPosition = new Vector3(0f, 1.2f, 0f);
                    l.type = LightType.Point;
                    l.color = new Color(1f, 0.6f, 0.3f);
                    l.range = 12f;
                    l.intensity = 2.5f;
                    l.shadows = LightShadows.None;
                    var fl = fire.gameObject.AddComponent<FireFlicker>();
                    fl.Configure(fire.Find("Flame"), l);
                }
            }

            Renderer flag = null;
            if (flagGo != null)
            {
                Transform cloth = flagGo.transform.Find("Flag");
                if (cloth != null) flag = cloth.GetComponent<Renderer>();
            }
            return flag;
        }

        /// <summary>嵐の島の足場（浮島の形）。原点は上面の中心、歩く面が高さ0。</summary>
        internal static GameObject BuildStormIsland(Transform parent)
        {
            GameObject go = TownBuilder.Place("StormIsland_v1", parent.position, Quaternion.identity, parent, null, CampFolder, 160f);
            if (go != null) go.name = "StormIslandModel";
            return go;
        }
    }
}
