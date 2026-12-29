using System.Collections.Generic;
using System.Linq;
using SkyCrossing.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace SkyCrossing.EditorTools
{
    /// <summary>
    /// 見た目の見本 第2弾：見本1（色・光・空・輪郭線）に加えて、
    /// ・木・岩・草花を、ここで作る「滑らかな形」に替える（置き場所・数・当たりの位置は元のまま）
    /// ・主人公の見た目を、game-3dmodel の案（男の子 v2）に替え、アニメの影（ToonLit）で描く。女の子版は隣に立たせる。
    /// 元の場面・見本1は変えない。動きのない案の模型なので、主人公は立ったまま（動きは付かない）。
    /// </summary>
    public static class AnimeLookSample2Builder
    {
        public const string ScenePath = "Assets/_Project/Scenes/StartIsland_Terrain_AnimeSample2.unity";
        private const string Folder = "Assets/_Project/Terrain/StartIsland_AnimeSample2";
        // 作った部品の置き場（見本2と本番で分ける）
        private static string root = Folder;
        private static string MeshFolder => root + "/Meshes";
        private static string PrefabFolder => root + "/Prefabs";
        private static string MatFolder => root + "/Materials";
        private const string CharFolder = "Assets/_Project/Art/CharacterSample";

        [MenuItem("SkyCrossing/Terrain/Build Anime Look Sample 2 (smooth)")]
        public static void Build()
        {
            Scene scene = AnimeLookSampleBuilder.ApplyLook(Folder, out _);
            Terrain terrain = Object.FindFirstObjectByType<Terrain>();
            ApplyNature(Folder, terrain, out int treeKinds, out int detailKinds, out int rockCount);

            // ---- 主人公：見た目を案の模型に替える ----
            PlayerController player = Object.FindFirstObjectByType<PlayerController>();
            foreach (Renderer r in player.GetComponentsInChildren<Renderer>()) r.enabled = false;
            GameObject boy = Character("Hero_Beast_v2_Sample", player.transform, Vector3.zero, 1.99f);
            // 女の子は、足元に置いた入れ物（向きを変えても倒れない）の中に立たせる
            Vector3 gp = player.transform.position + player.transform.right * 1.6f;
            gp.y = terrain.SampleHeight(gp) + terrain.transform.position.y;
            var girlRoot = new GameObject("Hero_Beast_Girl_Sample_Standing");
            girlRoot.transform.SetPositionAndRotation(gp, player.transform.rotation);
            Character("Hero_Beast_Girl_v1_Sample", girlRoot.transform, Vector3.zero, 1.95f);

            AnimeLookSampleBuilder.SaveSample(scene, ScenePath);
            Debug.Log($"[AnimeSample2] 見本2を保存：{ScenePath} / 木の種類 {treeKinds} / 草花 {detailKinds} / 岩 {rockCount} / 主人公 {boy.name}");
        }

        /// <summary>木・草花・岩を、滑らかな自作の形とアニメの影に替える。folder に部品を作る。</summary>
        internal static void ApplyNature(string folder, Terrain terrain, out int treeKinds, out int detailKinds, out int rockCount)
        {
            root = folder;
            PrototypeSceneBuilder.EnsureFolder(MeshFolder);
            PrototypeSceneBuilder.EnsureFolder(PrefabFolder);
            PrototypeSceneBuilder.EnsureFolder(MatFolder);

            TerrainData td = terrain.terrainData; // 見本用の写し（ApplyLook で作った物）
            Material nature = Toon("Nature_VertexColor", Color.white, m => { m.SetFloat("_UseVertexColor", 1f); m.SetFloat("_AmbientStrength", 0.4f); m.SetColor("_ShadeTint", new Color(0.6f, 0.68f, 0.88f)); });
            Material grassMat = Toon("Grass_VertexColor", Color.white, m =>
            {
                m.SetFloat("_UseVertexColor", 1f);
                m.SetFloat("_Cull", (float)CullMode.Off);
                m.SetFloat("_RimStrength", 0f);
                m.SetFloat("_AmbientStrength", 0.35f);
                m.SetColor("_ShadeTint", new Color(0.7f, 0.78f, 0.9f));
                // 草は輪郭線を付けない（線だらけでうるさくなるため）。奥行きの下書きに入れない
                m.SetShaderPassEnabled("DepthOnly", false);
                m.SetShaderPassEnabled("DepthNormals", false);
            });

            // ---- 木：元の木と同じ高さで、滑らかな木に替える ----
            TreePrototype[] trees = td.treePrototypes;
            for (int i = 0; i < trees.Length; i++)
            {
                GameObject src = trees[i].prefab;
                float h = src.GetComponent<MeshFilter>().sharedMesh.bounds.max.y;
                bool pine = src.name.Contains("Pine");
                Mesh mesh = Save(pine ? SmoothNatureMeshes.PineTree(100 + i, h) : SmoothNatureMeshes.BroadleafTree(200 + i, h));
                trees[i] = new TreePrototype { prefab = MakePrefab(src.name.Replace("_Terrain", "") + "_Smooth", mesh, nature, true) };
            }
            td.treePrototypes = trees;

            // ---- 草花：元と同じ高さで、滑らかな草のかたまりに替える ----
            DetailPrototype[] details = td.detailPrototypes;
            Color[] flowerColors = { Color.white, Color.white, new Color(1f, 0.92f, 0.45f), new Color(1f, 0.7f, 0.82f) };
            for (int i = 0; i < details.Length; i++)
            {
                GameObject src = details[i].prototype;
                float h = Mathf.Max(0.3f, src.GetComponent<MeshFilter>().sharedMesh.bounds.size.y);
                bool flower = src.name.Contains("Flower");
                Mesh mesh = Save(SmoothNatureMeshes.GrassClump(300 + i, h, flower, flowerColors[i % flowerColors.Length]));
                details[i].prototype = MakePrefab(src.name.Replace("_Terrain", "") + "_Smooth", mesh, grassMat, false);
            }
            td.detailPrototypes = details;
            td.RefreshPrototypes();
            EditorUtility.SetDirty(td);

            // ---- 岩：同じ位置・同じ大きさで、滑らかな岩に替える（当たりも同じ形に） ----
            GameObject rocksRoot = GameObject.Find("World/Rocks");
            var rockMeshes = new Dictionary<Mesh, Mesh>();
            rockCount = 0;
            foreach (MeshFilter mf in rocksRoot.GetComponentsInChildren<MeshFilter>())
            {
                Mesh orig = mf.sharedMesh;
                if (!rockMeshes.TryGetValue(orig, out Mesh smooth))
                {
                    smooth = Save(SmoothNatureMeshes.Rock(400 + rockMeshes.Count, orig.bounds.center, orig.bounds.size));
                    rockMeshes[orig] = smooth;
                }
                mf.sharedMesh = smooth;
                mf.GetComponent<MeshRenderer>().sharedMaterials = new[] { nature };
                var mc = mf.GetComponent<MeshCollider>();
                if (mc != null) mc.sharedMesh = smooth;
                rockCount++;
            }

            treeKinds = trees.Length;
            detailKinds = details.Length;
        }

        private static Mesh Save(Mesh m)
        {
            string p = $"{MeshFolder}/{m.name}.asset";
            AssetDatabase.DeleteAsset(p);
            AssetDatabase.CreateAsset(m, p);
            return m;
        }

        private static GameObject MakePrefab(string name, Mesh mesh, Material mat, bool tree)
        {
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            if (tree)
            {
                var trunk = go.AddComponent<CapsuleCollider>();
                trunk.radius = 0.35f;
                trunk.height = 4f;
                trunk.center = new Vector3(0f, 2f, 0f);
            }
            else
            {
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabFolder}/{name}.prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }

        private static Material Toon(string name, Color color, System.Action<Material> setup)
        {
            string path = $"{MatFolder}/{name}.mat";
            var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Shaders/ToonLit.shader");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            mat.enableInstancing = true;
            mat.SetColor("_BaseColor", color);
            setup(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // game-3dmodel の案の色（concept_beast_v2.py の色の表と同じ値）
        private static readonly Dictionary<string, string> Palette = new Dictionary<string, string>
        {
            { "skin", "D8A384" }, { "lip", "C27F72" }, { "hair", "6B4A36" }, { "hairdark", "3E2A22" },
            { "fur", "8A6248" }, { "furdark", "3B2921" }, { "furlight", "E4D3B8" }, { "linen", "D9CDB4" },
            { "teal", "2C6E7C" }, { "cape", "C65A2C" }, { "pants", "3A3D47" }, { "leather", "7B4A2A" },
            { "boot", "46301F" }, { "iron", "8C9199" }, { "brass", "C49A45" }, { "eyewhite", "E9E4DE" },
            { "iris", "B0791F" }, { "pupil", "140E0C" }, { "glint", "FFFFFF" },
            // アニメ調の顔（男の子 v3・女の子 v2）で足された名前
            { "irisdark", "6E4312" }, { "irislight", "E0A834" }, { "lash", "2B1B16" }, { "brow", "4A3024" },
            { "noseline", "B87A62" }, { "mouthline", "8F4A40" },
            { "lacquer", "262A33" }, { "skyblue", "6FCBE8" },   // 盾使い・弓使いの持ち物（game-3dmodel 2026-12-28）
            { "moss", "55763F" }, { "horn", "8C7458" }, { "glow", "8CF0A0" },   // ヒーラー（Healer_v1）
        };

        // 顔の表面に置いた薄い面（目・まゆ・口の線）。影の2段分けと輪郭線を付けない（付けると顔がつぶれる）
        private static readonly HashSet<string> FaceFeatures = new HashSet<string>
        {
            "eyewhite", "irisdark", "iris", "irislight", "pupil", "glint", "lash", "brow", "noseline", "mouthline", "glow",
        };

        private static GameObject Character(string model, Transform parent, Vector3 position, float expectedHeight)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharFolder}/{model}.fbx");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;

            var renderers = go.GetComponentsInChildren<Renderer>();
            Bounds All()
            {
                Bounds bb = renderers[0].bounds;
                foreach (Renderer r in renderers) bb.Encapsulate(r.bounds);
                return bb;
            }
            Vector3 Eye()
            {
                Vector3 sum = Vector3.zero;
                int count = 0;
                foreach (Renderer r in renderers)
                {
                    Mesh mesh = r is SkinnedMeshRenderer smr ? smr.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                    if (mesh == null) continue;
                    Vector3[] verts = mesh.vertices;
                    for (int s = 0; s < mesh.subMeshCount && s < r.sharedMaterials.Length; s++)
                    {
                        if (r.sharedMaterials[s] == null || !r.sharedMaterials[s].name.StartsWith("iris")) continue;
                        foreach (int idx in mesh.GetTriangles(s).Take(300)) { sum += r.transform.TransformPoint(verts[idx]); count++; }
                    }
                }
                return count > 0 ? sum / count : All().center + Vector3.forward;
            }

            // 1) いちばん長い向きを「上」にする（読み込みで寝ていることがあるため）
            Bounds b = All();
            if (b.size.z > b.size.y && b.size.z >= b.size.x) go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f) * go.transform.rotation;
            else if (b.size.x > b.size.y) go.transform.rotation = Quaternion.Euler(0f, 0f, 90f) * go.transform.rotation;
            // 2) 目が下にあれば、上下を返す
            if (Eye().y < All().center.y) go.transform.rotation = Quaternion.Euler(180f, 0f, 0f) * go.transform.rotation;
            // 3) 大きさをそろえる
            go.transform.localScale *= expectedHeight / Mathf.Max(0.01f, All().size.y);
            // 4) 目のある側を前に向ける
            Vector3 toEye = Eye() - All().center;
            toEye.y = 0f;
            Vector3 fwd = parent != null ? parent.forward : Vector3.forward;
            if (toEye.sqrMagnitude > 1e-6f) go.transform.rotation = Quaternion.FromToRotation(toEye.normalized, fwd) * go.transform.rotation;
            // 5) 足元を置き場所に
            Bounds b2 = All();
            Vector3 feet = new Vector3(b2.center.x, b2.min.y, b2.center.z);
            Vector3 target = parent != null ? parent.position : position;
            go.transform.position += target - feet;
            Debug.Log($"[AnimeSample2] {model}：高さ {All().size.y:0.00}m / 向き {go.transform.eulerAngles}");

            ApplyToonMaterials(renderers);
            return go;
        }

        /// <summary>案の色の表の名前（skin・teal など）に合わせて、アニメの影の材質に替える。</summary>
        internal static void ApplyToonMaterials(Renderer[] renderers, string folder = null, Dictionary<string, string> hexOverride = null, string suffix = "")
        {
            if (folder != null) root = folder;
            PrototypeSceneBuilder.EnsureFolder(MatFolder);
            foreach (Renderer r in renderers)
            {
                r.shadowCastingMode = ShadowCastingMode.On;
                Material[] mats = r.sharedMaterials;
                for (int s = 0; s < mats.Length; s++)
                {
                    string key = mats[s] != null ? mats[s].name.Split(' ')[0].Split('.')[0] : "skin";
                    string hex = null;
                    if (!(hexOverride != null && hexOverride.TryGetValue(key, out hex)) && !Palette.TryGetValue(key, out hex))
                    {
                        hex = "CCCCCC";
                        Debug.LogWarning($"[AnimeSample2] 色の表に無い材質：{key}（仮に灰色）");
                    }
                    bool feature = FaceFeatures.Contains(key);
                    ColorUtility.TryParseHtmlString("#" + hex, out Color c);
                    bool face = key == "skin" || key == "lip";
                    bool eyes = key == "eyewhite" || key == "iris" || key == "pupil" || key == "glint";
                    mats[s] = Toon("Char_" + key + suffix, c, m =>
                    {
                        m.SetFloat("_UseVertexColor", 0f);
                        m.SetFloat("_Softness", face ? 0.06f : 0.03f);
                        m.SetFloat("_Threshold", face ? 0.42f : 0.5f);
                        m.SetFloat("_SecondStep", face ? 0f : 0.22f);
                        // 肌の影は赤みの暖かい色、ほかは青み
                        m.SetColor("_ShadeTint", eyes ? new Color(0.92f, 0.92f, 0.95f) : face ? new Color(0.86f, 0.68f, 0.68f) : new Color(0.6f, 0.62f, 0.82f));
                        m.SetFloat("_RimStrength", eyes ? 0f : 0.3f);
                        m.SetFloat("_AmbientStrength", 0.5f);
                        m.SetFloat("_Unlit", feature ? 1f : 0f);
                        // 目・まゆ・口の線は、輪郭線（奥行きの下書き）と影を落とす計算に入れない
                        m.SetShaderPassEnabled("DepthOnly", !feature);
                        m.SetShaderPassEnabled("DepthNormals", !feature);
                        m.SetShaderPassEnabled("ShadowCaster", !feature);
                    });
                }
                r.sharedMaterials = mats;
            }
        }
    }
}
