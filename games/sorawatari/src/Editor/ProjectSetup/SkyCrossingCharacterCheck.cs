using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SkyCrossing.EditorTools
{
    /// <summary>
    /// 取り込んだ人物と動き（Quaternius）の確認用の道具。設定は変えず、シーンも保存しない。
    /// ・材質の描き方（シェーダー）が URP のものかを調べる。
    /// ・動きの記録が指す骨の名前が、人物の骨組みに全部あるかを数える（Generic のまま使えるかの目安）。
    /// ・実際に動きを人物に当てて、骨が動くかを確かめ、画像に撮る。
    /// </summary>
    public static class SkyCrossingCharacterCheck
    {
        private const string Q = "Assets/ThirdParty/Quaternius";
        private const string OutputFolder = "Docs/画面";

        private static readonly string[] Characters =
        {
            Q + "/BaseCharacters/Models/Superhero_Male_FullBody.fbx",
            Q + "/BaseCharacters/Models/Superhero_Female_FullBody.fbx",
        };

        private static readonly (string fbx, string clip)[] TestClips =
        {
            (Q + "/UAL2/UAL2_Standard.fbx", "Armature|Sword_Regular_A"),
            (Q + "/UAL1/UAL1_Standard.fbx", "Armature|Jump_Loop"),
            (Q + "/UAL1/UAL1_Standard.fbx", "Armature|Roll"),
        };

        /// <summary>シェーダー・骨の対応・動きの当たりを調べ、画像を撮る。</summary>
        [MenuItem("SkyCrossing/Check/Characters and Animations")]
        public static void Run()
        {
            var log = new StringBuilder("[CharCheck] start\n");
            LogShaders(log);

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(35f, 150f, 0f);

            var placed = new List<GameObject>();
            float x = -2f;
            foreach (var (fbx, clipName) in TestClips)
            {
                AnimationClip clip = LoadClip(fbx, clipName);
                foreach (string characterPath in Characters.Take(1))
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(characterPath);
                    if (prefab == null || clip == null)
                    {
                        log.AppendLine($"[CharCheck] 読めない：{characterPath} / {clipName}");
                        continue;
                    }

                    GameObject character = Object.Instantiate(prefab, new Vector3(x, 0f, 0f), Quaternion.Euler(0f, 180f, 0f));
                    character.name = $"{Path.GetFileNameWithoutExtension(characterPath)}_{clipName}";
                    placed.Add(character);
                    log.AppendLine(CheckBinding(character, clip));

                    Dictionary<Transform, Quaternion> before = character.GetComponentsInChildren<Transform>().ToDictionary(t => t, t => t.localRotation);
                    clip.SampleAnimation(character, clip.length * 0.4f);
                    int moved = before.Count(kv => Quaternion.Angle(kv.Key.localRotation, kv.Value) > 1f);
                    log.AppendLine($"[CharCheck]   当てたあと動いた骨：{moved}/{before.Count}");
                    x += 2f;
                }
            }

            // 自然の模型を少し並べて、URP で色が出るかも一緒に撮る
            string[] nature = { "CommonTree_1", "Bush_Common_Flowers", "Clover_1" };
            float nx = -4f;
            foreach (string n in nature)
            {
                var p = AssetDatabase.LoadAssetAtPath<GameObject>($"{Q}/NatureMegaKit/Models/{n}.fbx");
                if (p != null) { Object.Instantiate(p, new Vector3(nx, 0f, 4f), Quaternion.identity); }
                nx += 4f;
            }

            Capture(new Vector3(0f, 1.6f, -6.5f), new Vector3(0f, 1.2f, 1f), "2026-12-28_人物と動き_URP確認.png");
            log.AppendLine("[CharCheck] 画像：" + Path.GetFullPath(Path.Combine(OutputFolder, "2026-12-28_人物と動き_URP確認.png")));
            Debug.Log(log.ToString());
        }

        private static void LogShaders(StringBuilder log)
        {
            var counts = new Dictionary<string, int>();
            foreach (string folder in new[] { Q + "/BaseCharacters", Q + "/NatureMegaKit", Q + "/UAL2/FemaleMannequin" })
            {
                foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { folder }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    foreach (Material m in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>())
                    {
                        string key = $"{folder.Replace(Q + "/", "")} : {(m.shader != null ? m.shader.name : "(なし)")} : tex={(m.mainTexture != null)}";
                        counts[key] = counts.TryGetValue(key, out int c) ? c + 1 : 1;
                    }
                }
            }
            foreach (var kv in counts.OrderBy(k => k.Key))
            {
                log.AppendLine($"[CharCheck] SHADER {kv.Key} ×{kv.Value}");
            }
        }

        private static AnimationClip LoadClip(string fbx, string clipName)
        {
            return AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().FirstOrDefault(c => c.name == clipName);
        }

        private static string CheckBinding(GameObject character, AnimationClip clip)
        {
            EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(clip);
            string[] paths = bindings.Select(b => b.path).Distinct().ToArray();
            int found = paths.Count(p => character.transform.Find(p) != null || p == "");
            string missing = string.Join(", ", paths.Where(p => p != "" && character.transform.Find(p) == null).Take(5));
            return $"[CharCheck] {clip.name} → {character.name}: 骨の道すじ {found}/{paths.Length} が人物にある" + (missing.Length > 0 ? $"（無い例：{missing}）" : "");
        }

        private static void Capture(Vector3 from, Vector3 lookAt, string fileName)
        {
            var camera = new GameObject("CheckCamera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.55f, 0.75f, 0.95f);
            camera.transform.position = from;
            camera.transform.LookAt(lookAt);

            var target = new RenderTexture(1600, 900, 24);
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            image.Apply();
            Directory.CreateDirectory(OutputFolder);
            File.WriteAllBytes(Path.Combine(OutputFolder, fileName), image.EncodeToPNG());
            RenderTexture.active = null;
            camera.targetTexture = null;
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(image);
        }
    }
}
