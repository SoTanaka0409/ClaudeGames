using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SkyCrossing.EditorTools
{
    /// <summary>試作の場面を開いて、いくつかの場所から画像を撮る（記録用。場面は保存しない）。</summary>
    public static class PrototypeCapture
    {
        private const string OutputFolder = "Docs/画面";

        [MenuItem("SkyCrossing/Prototype/Capture Prototype Views")]
        public static void Run()
        {
            EditorSceneManager.OpenScene(PrototypeSceneBuilder.ScenePath, OpenSceneMode.Single);
            var player = GameObject.Find("Player").transform;
            Vector3 p = player.position;
            Directory.CreateDirectory(OutputFolder);

            Shot(p + player.forward * 4.5f + Vector3.up * 2.2f, p + Vector3.up * 1.0f, "2026-12-28_試作_開始位置_第2版.png");
            Shot(p + Vector3.up * 1.7f, p + Vector3.up * 1.2f + player.forward * 50f, "2026-12-28_試作_開始位置から島Bを見る.png");
            Shot(p + new Vector3(-6f, 2.5f, 8f), p + new Vector3(3f, 1.2f, 3.5f), "2026-12-28_試作_村の長と灯台.png");
            Vector3 camp = GameObject.Find("Camp_B").transform.position;
            // 陣地・全体・遠景は第1版と同じ位置
            Shot(camp + new Vector3(-22f, 10f, -18f), camp + Vector3.up * 1.5f, "2026-12-28_試作_陣地.png");
            Shot(camp + new Vector3(-7f, 2.2f, -9f), camp + new Vector3(0f, 1.0f, 2f), "2026-12-28_試作_陣地_人物v1_近く.png");
            Shot(new Vector3(-90f, 140f, -140f), new Vector3(80f, 35f, 40f), "2026-12-28_試作_全体_斜め上から.png");
            Shot(p + Vector3.up * 1.7f, new Vector3(600f, 80f, 4000f), "2026-12-28_試作_遠景4km.png");
            string diag = System.Environment.GetEnvironmentVariable("SKY_CAPTURE_DIAG");
            if (!string.IsNullOrEmpty(diag))
            {
                // 調べもの用：点の光を消して撮る（保存先は環境変数の場所）
                foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
                {
                    Debug.Log($"[Capture] 光 {l.name} 種類={l.type} 強さ={l.intensity} 範囲={l.range}");
                    if (l.type == LightType.Point) l.enabled = false;
                }
                Shot(p + player.forward * 4.5f + Vector3.up * 2.2f, p + Vector3.up * 1.0f, System.IO.Path.Combine(diag, "no_point_light.png"), true);
            }
            Debug.Log("[Capture] 画像を保存：" + Path.GetFullPath(OutputFolder));
        }

        private static void Shot(Vector3 from, Vector3 lookAt, string file, bool fullPath = false)
        {
            var go = new GameObject("CaptureCamera");
            var cam = go.AddComponent<Camera>();
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 4500f;
            cam.fieldOfView = 60f;
            cam.clearFlags = CameraClearFlags.Skybox;
            go.transform.position = from;
            go.transform.LookAt(lookAt);
            var rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(fullPath ? file : Path.Combine(OutputFolder, file), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(go);
        }
    }
}
