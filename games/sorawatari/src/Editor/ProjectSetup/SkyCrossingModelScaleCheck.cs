using System.Text;
using UnityEditor;
using UnityEngine;

namespace SkyCrossing.EditorTools
{
    /// <summary>
    /// 外から持ってきた模型（FBX）が、Unity 側の尺度（1単位＝1m、+Y上、+Z前）に合っているかを
    /// 数字で確かめるエディタ専用の道具。シーンもファイルも変えず、結果をログに出すだけ。
    /// </summary>
    public static class SkyCrossingModelScaleCheck
    {
        private const string IslandsFolder = "Assets/_Project/Models/Islands";

        /// <summary>
        /// 島のフォルダにある FBX をすべて読み、部品ごとの位置と大きさをログに出す。
        /// </summary>
        [MenuItem("SkyCrossing/Check/Model Scale (Islands)")]
        public static void Run()
        {
            string[] guids = AssetDatabase.FindAssets("t:Model", new[] { IslandsFolder });
            var log = new StringBuilder("[ScaleCheck] start\n");

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null)
                {
                    log.AppendLine($"[ScaleCheck] 読めない：{path}");
                    continue;
                }

                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer != null)
                {
                    log.AppendLine($"[ScaleCheck] == {path} | globalScale={importer.globalScale} useFileScale={importer.useFileScale} fileScale={importer.fileScale} bakeAxis={importer.bakeAxisConversion}");
                }

                // 一時的に作って測り、すぐ消す（シーンには保存しない）
                GameObject instance = Object.Instantiate(prefab);
                try
                {
                    log.AppendLine($"[ScaleCheck]   root rot={instance.transform.rotation.eulerAngles} scale={instance.transform.lossyScale}");
                    Bounds? all = null;
                    foreach (Renderer r in instance.GetComponentsInChildren<Renderer>(true))
                    {
                        Bounds b = r.bounds;
                        log.AppendLine($"[ScaleCheck]   {r.name}: center={b.center:F2} size={b.size:F2}");
                        if (all.HasValue) { Bounds t = all.Value; t.Encapsulate(b); all = t; } else { all = b; }
                    }
                    if (all.HasValue)
                    {
                        log.AppendLine($"[ScaleCheck]   ALL: center={all.Value.center:F2} size={all.Value.size:F2}");
                    }
                    foreach (MeshCollider c in instance.GetComponentsInChildren<MeshCollider>(true))
                    {
                        bool visible = c.GetComponent<Renderer>() != null;
                        log.AppendLine($"[ScaleCheck]   COLLIDER {c.name}: size={c.bounds.size:F2} verts={(c.sharedMesh != null ? c.sharedMesh.vertexCount : 0)} visible={visible}");
                    }
                }
                finally
                {
                    Object.DestroyImmediate(instance);
                }
            }

            Debug.Log(log.ToString());
        }

        /// <summary>
        /// 島の当たり判定の上面を、0.5m おきに真上から光線で調べ、
        /// となり合う点の高さの差（段差）の最大を出す。歩いて引っかかるかの目安にする。
        /// </summary>
        [MenuItem("SkyCrossing/Check/Island Top Steps")]
        public static void RunStepCheck()
        {
            const float spacing = 0.5f;
            var log = new StringBuilder("[StepCheck] start\n");
            foreach (string name in new[] { "Island_A_v4", "Island_B_v4", "Island_C_v4" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{IslandsFolder}/{name}.fbx");
                if (prefab == null) { log.AppendLine($"[StepCheck] 無い：{name}"); continue; }

                GameObject instance = Object.Instantiate(prefab);
                try
                {
                    Physics.SyncTransforms();
                    Bounds b = instance.GetComponentInChildren<MeshCollider>().bounds;
                    int nx = Mathf.CeilToInt(b.size.x / spacing), nz = Mathf.CeilToInt(b.size.z / spacing);
                    var heights = new float?[nx, nz];
                    for (int i = 0; i < nx; i++)
                    for (int k = 0; k < nz; k++)
                    {
                        var origin = new Vector3(b.min.x + i * spacing, b.max.y + 50f, b.min.z + k * spacing);
                        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, b.size.y + 100f) && hit.normal.y > 0.7f)
                        {
                            heights[i, k] = hit.point.y;
                        }
                    }

                    float maxStep = 0f; int over03 = 0, over05 = 0, walls = 0, pairs = 0;
                    for (int i = 0; i < nx; i++)
                    for (int k = 0; k < nz; k++)
                    {
                        if (!heights[i, k].HasValue) continue;
                        foreach (var (di, dk) in new[] { (1, 0), (0, 1) })
                        {
                            int a = i + di, c = k + dk;
                            if (a >= nx || c >= nz || !heights[a, c].HasValue) continue;
                            float d = Mathf.Abs(heights[a, c].Value - heights[i, k].Value);
                            pairs++;
                            if (d > 1.0f) { walls++; continue; } // 1m を超える差は壁・家・岩のふち（歩いて越えない）
                            maxStep = Mathf.Max(maxStep, d);
                            if (d > 0.3f) over03++;
                            if (d > 0.5f) over05++;
                        }
                    }
                    log.AppendLine($"[StepCheck] {name}: pairs={pairs} maxStep(<=1m)={maxStep:F2}m over0.3m={over03} over0.5m={over05} walls(>1m)={walls}");
                }
                finally
                {
                    Object.DestroyImmediate(instance);
                }
            }
            Debug.Log(log.ToString());
        }
    }
}
