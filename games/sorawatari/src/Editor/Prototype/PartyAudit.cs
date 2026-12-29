using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using SkyCrossing.Party;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SkyCrossing.EditorTools
{
    /// <summary>
    /// 点検：本番の場面で、キャラの見た目（元の模型）が重なっていないかを一覧にし、各キャラの正面の絵を撮る。
    /// 場面は読むだけで保存しない。使い方：-executeMethod SkyCrossing.EditorTools.PartyAudit.Run -auditOut フォルダ
    /// </summary>
    public static class PartyAudit
    {
        public static void Run()
        {
            string outDir = Arg("-auditOut") ?? "Temp/PartyAudit";
            Directory.CreateDirectory(outDir);
            EditorSceneManager.OpenScene(TerrainIslandBuilder.ScenePath, OpenSceneMode.Single);
            var sb = new StringBuilder();
            var all = Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            sb.AppendLine($"場面の中の、骨つきの体（SkinnedMeshRenderer）：{all.Length}");
            var bySource = new Dictionary<string, List<string>>();
            foreach (var r in all)
            {
                // その体が、どの人（いちばん上の親から数えて、Visual の上）に付いているか
                Transform t = r.transform;
                while (t.parent != null && t.name != "Visual") t = t.parent;
                string owner = t.parent != null ? t.parent.name : t.name;
                Object src = PrefabUtility.GetCorrespondingObjectFromOriginalSource(r.gameObject);
                string path = src != null ? AssetDatabase.GetAssetPath(src) : "(元なし)";
                string key = path;
                if (!bySource.TryGetValue(key, out var list)) bySource[key] = list = new List<string>();
                if (!list.Contains(owner)) list.Add(owner);
            }
            foreach (var kv in bySource.OrderBy(k => k.Key))
            {
                sb.AppendLine($"{kv.Key} ← {string.Join(" / ", kv.Value)}{(kv.Value.Count > 1 ? "  ★同じ模型を2人以上が使っている" : "")}");
            }
            sb.AppendLine();
            var members = Object.FindObjectsByType<PartyMember>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            sb.AppendLine($"仲間：{members.Length}");
            var shots = new List<(string, Transform)>();
            foreach (var m in members)
            {
                // 実行中と同じように、役職の見分けの色を当てる（場面は保存しない）
                if (m.Build != null && m.Build.Current != null) m.Build.Apply(m.Build.Current);
            }
            foreach (var m in members)
            {
                int visuals = 0;
                foreach (Transform c in m.transform) if (c.name == "Visual") visuals++;
                var smr = m.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                string meshes = string.Join(",", smr.Select(s => s.sharedMesh != null ? s.sharedMesh.name : "null").Distinct().Take(6));
                Object src = smr.Length > 0 ? PrefabUtility.GetCorrespondingObjectFromOriginalSource(smr[0].gameObject) : null;
                sb.AppendLine($"- {m.name}（id {m.MemberId} / {m.DisplayName}）Visual の数 {visuals} / 体 {smr.Length} / 元 {(src != null ? AssetDatabase.GetAssetPath(src) : "-")} / 形 {meshes}");
                shots.Add((m.MemberId, m.transform));
            }
            File.WriteAllText(Path.Combine(outDir, "party_audit.txt"), sb.ToString());
            Debug.Log("[PartyAudit]\n" + sb);

            // 正面の絵（裏の実行でも描ける設定で起動したとき）
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                var camGo = new GameObject("AuditCam");
                var cam = camGo.AddComponent<Camera>();
                cam.fieldOfView = 30f;
                var rt = new RenderTexture(640, 900, 24);
                cam.targetTexture = rt;
                foreach (var (id, tr) in shots)
                {
                    Vector3 p = tr.position + Vector3.up * 1.0f + tr.forward * 4.2f;
                    cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(tr.position + Vector3.up * 0.95f - p));
                    Save(cam, rt, Path.Combine(outDir, $"front_{id}.png"));
                }
                // 3人が入る、ふつうの遊びのカメラに近い絵（後ろ斜め上）
                Transform hero = shots.FirstOrDefault(s => s.Item1 == "hero").Item2;
                if (hero != null)
                {
                    var wide = new RenderTexture(1600, 900, 24);
                    cam.targetTexture = wide;
                    cam.fieldOfView = 55f;
                    Vector3 p = hero.position + Vector3.up * 2.6f - hero.forward * 6.5f;
                    cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(hero.position + Vector3.up * 1.2f - p));
                    Save(cam, wide, Path.Combine(outDir, "party_back.png"));
                    p = hero.position + Vector3.up * 1.6f + hero.forward * 7.5f;
                    cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(hero.position + Vector3.up * 1.0f - hero.forward * 1.5f - p));
                    Save(cam, wide, Path.Combine(outDir, "party_front.png"));
                }
            }
            EditorApplication.Exit(0);
        }

        private static void Save(Camera cam, RenderTexture rt, string path)
        {
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(path, tex.EncodeToPNG());
        }

        private static string Arg(string name)
        {
            string[] a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
