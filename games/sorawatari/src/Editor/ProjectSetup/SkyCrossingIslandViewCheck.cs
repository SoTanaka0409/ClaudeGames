using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SkyCrossing.EditorTools
{
    /// <summary>
    /// 浮島の LOD の組み方を数字で確かめ、試作の配置（島A・B・C＋4km先の遠景）を
    /// 開始位置のカメラから撮って画像に保存する、エディタ専用の確認用の道具。
    /// シーンは保存しない（その場で作って、撮って、閉じる）。
    /// </summary>
    public static class SkyCrossingIslandViewCheck
    {
        private const string IslandsFolder = "Assets/_Project/Models/Islands";
        private const string OutputFolder = "Docs/画面";

        private static readonly (string name, Vector3 position)[] Layout =
        {
            ("Island_A_v5", new Vector3(0f, 40f, 0f)),
            ("Island_B_v5", new Vector3(145f, 20f, 0f)),
            ("Island_C_v5", new Vector3(55f, 60f, 115f)),
            ("FarIsland_1_v1", new Vector3(600f, 80f, 4000f)),
            ("FarIsland_2_v1", new Vector3(-900f, 0f, 3900f)),
        };

        /// <summary>LOD Group の有無と切り替えの値をログに出す。</summary>
        [MenuItem("SkyCrossing/Check/Island LOD")]
        public static void RunLodCheck()
        {
            var log = new StringBuilder("[LodCheck] start\n");
            foreach (var (name, _) in Layout)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{IslandsFolder}/{name}.fbx");
                if (prefab == null) { log.AppendLine($"[LodCheck] 無い：{name}"); continue; }

                LODGroup group = prefab.GetComponentInChildren<LODGroup>(true);
                if (group == null)
                {
                    log.AppendLine($"[LodCheck] {name}: LODGroup なし（renderers={prefab.GetComponentsInChildren<Renderer>(true).Length}）");
                    continue;
                }

                LOD[] lods = group.GetLODs();
                log.Append($"[LodCheck] {name}: LODGroup あり size={group.size:F1} lods={lods.Length}");
                for (int i = 0; i < lods.Length; i++)
                {
                    log.Append($" | LOD{i} h={lods[i].screenRelativeTransitionHeight:F3} r={lods[i].renderers.Length}");
                }
                log.AppendLine();
            }
            Debug.Log(log.ToString());
        }

        /// <summary>開始位置（島Aの上、目の高さ）から、B と遠景の方向を撮る。</summary>
        [MenuItem("SkyCrossing/Check/Capture Island View")]
        public static void CaptureView()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(40f, -30f, 0f);

            foreach (var (name, position) in Layout)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{IslandsFolder}/{name}.fbx");
                if (prefab != null)
                {
                    Object.Instantiate(prefab, position, Quaternion.identity).name = name;
                }
            }

            var camera = new GameObject("CheckCamera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.55f, 0.75f, 0.95f);
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 4500f;
            camera.fieldOfView = 60f;

            Directory.CreateDirectory(OutputFolder);
            Capture(camera, new Vector3(5f, 41.7f, 22f), new Vector3(300f, 60f, 4000f), "2026-12-28_遠景_開始位置から_第2版.png");
            Capture(camera, new Vector3(20f, 41.7f, 5f), new Vector3(145f, 20f, 0f), "2026-12-28_島B_開始位置から_第2版.png");
            Capture(camera, new Vector3(-120f, 160f, -160f), new Vector3(70f, 30f, 40f), "2026-12-28_試作の島_斜め上から_第2版.png");
            Debug.Log("[ViewCheck] 画像を保存：" + Path.GetFullPath(OutputFolder));
        }

        private static void Capture(Camera camera, Vector3 from, Vector3 lookAt, string fileName)
        {
            camera.transform.position = from;
            camera.transform.LookAt(lookAt);

            var target = new RenderTexture(1600, 900, 24);
            camera.targetTexture = target;
            camera.Render();

            RenderTexture.active = target;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            image.Apply();
            File.WriteAllBytes(Path.Combine(OutputFolder, fileName), image.EncodeToPNG());

            RenderTexture.active = null;
            camera.targetTexture = null;
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(image);
        }
    }
}
