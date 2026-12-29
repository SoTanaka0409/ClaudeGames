using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SkyCrossing.EditorTools
{
    /// <summary>
    /// game-3dmodel の人物（Assets/_Project/Models/Characters/）の確認。設定は変えず、場面も保存しない。
    /// ・材質と色見本、背の高さ、骨の数、動きの骨の道すじが全部あるか、をログに出す。
    /// ・大きい動き（転がり・剣・ジャンプ・やられ）の途中の姿勢を撮って、マントやすその突き抜けを見る。
    /// </summary>
    public static class CharacterModelCheck
    {
        private const string Folder = "Assets/_Project/Models/Characters";
        private const string Q = "Assets/ThirdParty/Quaternius";
        private const string OutputFolder = "Docs/画面";

        private static readonly string[] Models = { "Hero_v1", "Enemy_Swordsman_v3", "Enemy_Archer_v1" };

        private static readonly (string fbx, string clip, float t)[] Poses =
        {
            (Q + "/UAL1/UAL1_Standard.fbx", "Roll", 0.4f),
            (Q + "/UAL2/UAL2_Standard.fbx", "Sword_Regular_C", 0.45f),
            (Q + "/UAL1/UAL1_Standard.fbx", "Jump_Loop", 0.5f),
            (Q + "/UAL1/UAL1_Standard.fbx", "Sprint_Loop", 0.3f),
            (Q + "/UAL1/UAL1_Standard.fbx", "Death01", 0.9f),
        };

        [MenuItem("SkyCrossing/Check/Character Models (game-3dmodel)")]
        public static void Run()
        {
            var log = new StringBuilder("[ModelCheck] start\n");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(35f, 160f, 0f);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = Vector3.one * 5f;

            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "/CharacterPalette_v1.png");
            var ti = (TextureImporter)AssetImporter.GetAtPath(Folder + "/CharacterPalette_v1.png");
            log.AppendLine($"[ModelCheck] 色見本 filter={ti?.filterMode} 圧縮={ti?.textureCompression} mip={ti?.mipmapEnabled} 大きさ={(tex != null ? tex.width + "x" + tex.height : "なし")}");

            AnimationClip refClip = Clip(Poses[0].fbx, Poses[0].clip);
            float row = 0f;
            foreach (string m in Models)
            {
                string path = $"{Folder}/{m}.fbx";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null)
                {
                    log.AppendLine($"[ModelCheck] 読めない：{path}");
                    continue;
                }
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                log.AppendLine($"[ModelCheck] {m}: 種類={importer.animationType} 大きさ={importer.globalScale} ファイルの単位={importer.useFileScale}");
                foreach (Material mat in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>())
                {
                    Texture t = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : mat.mainTexture;
                    log.AppendLine($"[ModelCheck]   材質 {mat.name} : {mat.shader.name} : 画像={(t != null ? t.name : "なし")}");
                }

                float x = 0f;
                foreach (var (fbx, clipName, t) in Poses)
                {
                    GameObject go = Object.Instantiate(prefab, new Vector3(x, 0f, row), Quaternion.identity);
                    go.name = $"{m}_{clipName}";
                    FaceForward(go);
                    AnimationClip clip = Clip(fbx, clipName);
                    if (clip != null)
                    {
                        clip.SampleAnimation(go, clip.length * t);
                    }
                    x += 2.2f;
                    if (clipName == "Roll")
                    {
                        // いちばん最初の1体で、骨・高さ・道すじを調べる（動きを当てる前の値は別に出す）
                    }
                }

                GameObject probe = Object.Instantiate(prefab, new Vector3(-3f, 0f, row), Quaternion.identity);
                probe.name = m + "_Rest";
                FaceForward(probe);
                Bounds b = Bounds(probe);
                int bones = probe.GetComponentsInChildren<Transform>().Length;
                string binding = refClip != null ? CheckBinding(probe, refClip) : "動きなし";
                log.AppendLine($"[ModelCheck]   背 {b.size.y:0.00}m / 足の下 {b.min.y:0.000}m / 横 {b.size.x:0.00}m / 部品の数 {bones} / いちばん上の回転 {prefab.transform.rotation.eulerAngles} / {binding}");
                row -= 4f;
            }

            Shot(new Vector3(4.4f, 1.6f, 6f), new Vector3(4.4f, 0.9f, -4f), "2026-12-28_人物v1_動きの姿勢_正面.png");
            Shot(new Vector3(4.4f, 1.6f, -14f), new Vector3(4.4f, 0.9f, -4f), "2026-12-28_人物v1_動きの姿勢_背中.png");
            // 主人公（いちばん前の列 z=0）の近くから：転がり(x=0)・剣3段目(x=2.2)・走り(x=6.6)を、背中側と横から
            Shot(new Vector3(1.1f, 1.3f, 3.2f), new Vector3(1.1f, 0.6f, 0f), "2026-12-28_主人公v1_転がりと剣_背中寄り.png");
            Shot(new Vector3(-2.2f, 1.0f, 0.3f), new Vector3(1.1f, 0.6f, 0f), "2026-12-28_主人公v1_転がりと剣_横.png");
            Shot(new Vector3(6.6f, 1.3f, 3f), new Vector3(6.6f, 0.9f, 0f), "2026-12-28_主人公v1_走り_背中.png");
            Debug.Log(log.ToString());
        }

        private static void FaceForward(GameObject go)
        {
            Transform foot = Find(go.transform, "foot_r");
            Transform ball = Find(go.transform, "ball_r");
            if (foot == null || ball == null)
            {
                return;
            }
            Vector3 f = ball.position - foot.position;
            f.y = 0f;
            float angle = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            go.transform.rotation = Quaternion.Euler(0f, -Mathf.Round(angle / 90f) * 90f + 180f, 0f) * go.transform.rotation;
        }

        private static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs)
            {
                b.Encapsulate(r.bounds);
            }
            return b;
        }

        private static string CheckBinding(GameObject character, AnimationClip clip)
        {
            string[] paths = AnimationUtility.GetCurveBindings(clip).Select(x => x.path).Distinct().ToArray();
            int found = paths.Count(p => p == "" || character.transform.Find(p) != null);
            return $"動きの骨の道すじ {found}/{paths.Length}";
        }

        private static AnimationClip Clip(string fbx, string name) =>
            AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().FirstOrDefault(c => c.name == "Armature|" + name || c.name == name);

        private static Transform Find(Transform root, string name) =>
            root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        private static void Shot(Vector3 from, Vector3 lookAt, string file)
        {
            var go = new GameObject("Cam");
            var cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.6f, 0.75f, 0.92f);
            cam.fieldOfView = 50f;
            go.transform.position = from;
            go.transform.LookAt(lookAt);
            var rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var img = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            img.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            img.Apply();
            Directory.CreateDirectory(OutputFolder);
            File.WriteAllBytes(Path.Combine(OutputFolder, file), img.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(img);
            Object.DestroyImmediate(go);
        }
    }
}
