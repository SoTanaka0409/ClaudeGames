using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SkyCrossing.EditorTools
{
    /// <summary>
    /// すり抜けの原因調べ（場面は保存しない）。
    /// ・島ごとに、見た目の形と当たり判定の形を、上からの光線で比べる（見た目が当たりより高い所＝めり込んで見える所）。
    /// ・横からの光線で、見た目の壁に当たりが無い所を数える。
    /// ・当たり判定の無い、見た目のある物（岩など）を数える。
    /// </summary>
    public static class CollisionAudit
    {
        [MenuItem("SkyCrossing/Check/Collision Audit")]
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Prototype.unity");
            var log = new StringBuilder("[Audit] start\n");
            Physics.SyncTransforms();

            foreach (Transform island in Object.FindObjectsByType<Transform>().Where(t => t.parent != null && t.parent.name == "World" && t.name.Contains("Island")))
            {
                // 見た目の部品に、仮の当たり判定をつけて、当たりの部品と比べる
                var visuals = island.GetComponentsInChildren<MeshFilter>().Where(m => !m.name.EndsWith("_Col") && (!m.name.Contains("_LOD") || m.name.EndsWith("_LOD0"))).ToArray();
                log.AppendLine($"[Audit]   {island.name} の部品：" + string.Join(", ", island.GetComponentsInChildren<MeshFilter>().Select(m => $"{m.name}({m.sharedMesh?.triangles.Length / 3}三角)")));
                var cols = island.GetComponentsInChildren<Collider>().Where(c => c.enabled).ToArray();
                var temp = visuals.Select(v => { var c = v.gameObject.AddComponent<MeshCollider>(); c.sharedMesh = v.sharedMesh; return c; }).ToArray();
                Physics.SyncTransforms();
                Bounds b = visuals.Length > 0 ? visuals[0].GetComponent<Renderer>().bounds : new Bounds(island.position, Vector3.one);
                foreach (var v in visuals)
                {
                    b.Encapsulate(v.GetComponent<Renderer>().bounds);
                }
                int samples = 0, higher = 0, missingCol = 0;
                float worst = 0f;
                Vector3 worstAt = Vector3.zero;
                for (float x = b.min.x; x <= b.max.x; x += 1f)
                {
                    for (float z = b.min.z; z <= b.max.z; z += 1f)
                    {
                        var ray = new Ray(new Vector3(x, b.max.y + 5f, z), Vector3.down);
                        float vis = Hit(ray, temp), col = Hit(ray, cols);
                        if (float.IsNaN(vis))
                        {
                            continue;
                        }
                        samples++;
                        if (float.IsNaN(col))
                        {
                            missingCol++;
                            continue;
                        }
                        float diff = col - vis; // 正：見た目のほうが高い（そこに立つと足がめり込む／横から入り込める）
                        if (diff > 0.3f)
                        {
                            higher++;
                        }
                        if (diff > worst)
                        {
                            worst = diff;
                            worstAt = new Vector3(x, b.max.y + 5f - vis, z);
                        }
                    }
                }
                // 横から：見た目の壁に当たって、当たり判定には当たらない（または1m以上奥）
                int sideRays = 0, sideMiss = 0;
                for (float y = b.min.y; y <= b.max.y; y += 1f)
                {
                    for (int k = 0; k < 72; k++)
                    {
                        float a = k * 5f * Mathf.Deg2Rad;
                        Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        var ray = new Ray(b.center - dir * (b.extents.magnitude + 5f) + Vector3.up * (y - b.center.y), dir);
                        float vis = Hit(ray, temp), col = Hit(ray, cols);
                        if (float.IsNaN(vis))
                        {
                            continue;
                        }
                        sideRays++;
                        if (float.IsNaN(col) || col - vis > 1f)
                        {
                            sideMiss++;
                        }
                    }
                }
                foreach (var c in temp)
                {
                    Object.DestroyImmediate(c);
                }
                log.AppendLine($"[Audit] {island.name}: 当たりの部品 {cols.Length} / 上から {samples} 点のうち、当たりが無い {missingCol}・見た目が0.3m以上高い {higher}（最大 {worst:0.00}m at {worstAt}） / 横から {sideRays} 本のうち、壁に当たりが無いか1m以上奥 {sideMiss}");
            }

            var noCol = Object.FindObjectsByType<MeshRenderer>()
                .Where(r => r.GetComponentInParent<Collider>() == null && r.GetComponentInChildren<Collider>() == null)
                .Where(r => r.bounds.size.y > 0.8f && r.gameObject.layer != 8)
                .GroupBy(r => r.transform.root.name + "/" + (r.transform.parent != null ? r.transform.parent.name : r.name))
                .Select(g => $"{g.Key}({g.First().name} 高さ{g.First().bounds.size.y:0.0}m)×{g.Count()}");
            log.AppendLine("[Audit] 当たりの無い、高さ0.8m以上の見た目：" + string.Join(" / ", noCol));
            Debug.Log(log.ToString());
        }

        private static float Hit(Ray ray, Collider[] cs)
        {
            float best = float.NaN;
            foreach (Collider c in cs)
            {
                if (c != null && c.Raycast(ray, out RaycastHit h, 10000f) && (float.IsNaN(best) || h.distance < best))
                {
                    best = h.distance;
                }
            }
            return best;
        }
    }
}
