using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace SkyCrossing.EditorTools
{
    /// <summary>
    /// 見た目の見本：地形の島（StartIsland_Terrain）を写して、「アニメ調・色やや強め」に寄せた場面を作る。
    /// 元の場面・元の地形データ・元の画面設定は変えない（写しを作って、写しの方だけ変える）。
    /// 変えるもの：光（影を明るく・やわらかく）、空と空気（青を深く、遠くを青くかすませる）、色補正（鮮やかさ）、
    /// 地形の質感（凹凸を弱めて、塗った絵のように平らに・色を鮮やかに）、やわらかい輪郭線（画面全体の後処理）。
    /// </summary>
    public static class AnimeLookSampleBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/StartIsland_Terrain_AnimeSample.unity";
        private const string Folder = "Assets/_Project/Terrain/StartIsland_AnimeSample";
        private const string RendererSrc = "Assets/_Project/Settings/SkyCrossing_URP_Renderer.asset";
        private const string RendererPath = "Assets/_Project/Settings/SkyCrossing_URP_Renderer_AnimeSample.asset";
        private const string UrpPath = "Assets/_Project/Settings/SkyCrossing_URP.asset";

        [MenuItem("SkyCrossing/Terrain/Build Anime Look Sample")]
        public static void Build()
        {
            Scene scene = ApplyLook(Folder, out int rendererIndex);
            SaveSample(scene, ScenePath);
            Debug.Log($"[AnimeSample] 見本の場面を保存：{ScenePath} / 描き方の番号 {rendererIndex}");
        }

        /// <summary>地形の島を開き、色・光・空・地形の質感・輪郭線を「アニメ調」に替える（まだ保存しない）。folder に写しを作る。</summary>
        internal static Scene ApplyLook(string folder, out int rendererIndex)
        {
            // 元にするのは「写実の場面」。まだ無ければ、今の本番の場面（写実）を写して残す
            if (!File.Exists(TerrainIslandBuilder.RealisticScenePath))
            {
                if (File.Exists(TerrainIslandBuilder.ScenePath)) AssetDatabase.CopyAsset(TerrainIslandBuilder.ScenePath, TerrainIslandBuilder.RealisticScenePath);
                else { TerrainIslandBuilder.Build(); }
            }
            PrototypeSceneBuilder.EnsureFolder(folder);
            rendererIndex = EnsureRenderer();

            Scene scene = EditorSceneManager.OpenScene(TerrainIslandBuilder.RealisticScenePath, OpenSceneMode.Single);

            // ---- 光：影を明るく、やわらかく。日差しは少し強く、暖かく ----
            Light sun = RenderSettings.sun;
            sun.intensity = 1.6f;
            sun.color = new Color(1f, 0.95f, 0.86f);
            sun.shadowStrength = 0.55f;

            // 周りの光は「空・横・地面」の3色で決める（影の中が青く明るくなる）
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.74f, 0.98f);
            RenderSettings.ambientEquatorColor = new Color(0.66f, 0.70f, 0.72f);
            RenderSettings.ambientGroundColor = new Color(0.42f, 0.45f, 0.36f);

            // ---- 空と空気：青を深く。遠くは青くかすむ ----
            RenderSettings.skybox = PrototypeSceneBuilder.SaveMaterial("Sky_Procedural_AnimeSample", Shader.Find("Skybox/Procedural"), m =>
            {
                m.SetFloat("_SunSize", 0.03f);
                m.SetFloat("_SunSizeConvergence", 8f);
                m.SetFloat("_AtmosphereThickness", 0.75f);
                m.SetColor("_SkyTint", new Color(0.38f, 0.6f, 1f));
                m.SetColor("_GroundColor", new Color(0.85f, 0.9f, 0.97f));
                m.SetFloat("_Exposure", 1.35f);
            });
            RenderSettings.fogColor = new Color(0.68f, 0.81f, 0.98f);
            RenderSettings.fogDensity = 0.0011f;

            // ---- 色補正：鮮やかに、明るく。暗い所は青みに ----
            var volume = Object.FindFirstObjectByType<Volume>();
            volume.sharedProfile = BuildProfile(folder);

            // ---- 地形：写しを作り、凹凸を弱めて色を鮮やかに ----
            Terrain terrain = Object.FindFirstObjectByType<Terrain>();
            terrain.terrainData = CopyTerrainData(terrain.terrainData, folder);
            terrain.GetComponent<TerrainCollider>().terrainData = terrain.terrainData;

            // ---- カメラ：輪郭線つきの描き方を使う ----
            Camera cam = Camera.main;
            cam.GetComponent<UniversalAdditionalCameraData>().SetRenderer(rendererIndex);

            return scene;
        }

        internal static void SaveSample(Scene scene, string path)
        {
            EditorSceneManager.SaveScene(scene, path, true);
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!scenes.Exists(s => s.path == path)) scenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
        }

        private static VolumeProfile BuildProfile(string folder)
        {
            string path = folder + "/AnimeSample_Volume.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.Neutral);   // ACES より色がくすみにくい
            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.35f);
            color.contrast.Override(14f);
            color.saturation.Override(22f);
            var wb = profile.Add<WhiteBalance>(true);
            wb.temperature.Override(3f);
            var smh = profile.Add<ShadowsMidtonesHighlights>(true);
            smh.shadows.Override(new Vector4(0.92f, 0.97f, 1.15f, 0.05f));
            smh.highlights.Override(new Vector4(1.04f, 1.01f, 0.96f, 0f));
            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(0.65f);
            bloom.threshold.Override(0.95f);
            bloom.scatter.Override(0.72f);
            bloom.tint.Override(new Color(1f, 0.96f, 0.9f));
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.12f);
            vignette.smoothness.Override(0.5f);
            foreach (VolumeComponent c in profile.components)
            {
                c.name = c.GetType().Name;
                AssetDatabase.AddObjectToAsset(c, profile);
            }
            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static TerrainData CopyTerrainData(TerrainData src, string folder)
        {
            string path = folder + "/StartIsland_AnimeSample_TerrainData.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(src), path);
            var td = AssetDatabase.LoadAssetAtPath<TerrainData>(path);

            // 層ごとの色の寄せ方（掛け算）。草は明るい黄緑、土は暖かく、岩は青みのある灰色に。
            var tint = new Dictionary<string, Vector4>
            {
                { "Grass", new Vector4(0.85f, 1.3f, 0.55f, 1f) },
                { "Dirt", new Vector4(1.15f, 1.0f, 0.82f, 1f) },
                { "Cobble", new Vector4(1.08f, 1.04f, 0.98f, 1f) },
                { "Rock", new Vector4(0.98f, 1.02f, 1.12f, 1f) },
                { "Moss", new Vector4(0.75f, 1.25f, 0.55f, 1f) },
            };
            TerrainLayer[] layers = td.terrainLayers;
            var copies = new TerrainLayer[layers.Length];
            for (int i = 0; i < layers.Length; i++)
            {
                string lp = folder + "/" + layers[i].name + "_AnimeSample.terrainlayer";
                AssetDatabase.DeleteAsset(lp);
                AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(layers[i]), lp);
                TerrainLayer l = AssetDatabase.LoadAssetAtPath<TerrainLayer>(lp);
                l.normalScale = 0.25f;     // 凹凸を弱める（塗った絵のように）
                l.smoothness = 0f;
                l.metallic = 0f;
                Vector4 t = new Vector4(1f, 1f, 1f, 1f);
                foreach (var kv in tint) if (layers[i].name.Contains(kv.Key)) t = kv.Value;
                l.diffuseRemapMin = Vector4.zero;
                l.diffuseRemapMax = t;
                EditorUtility.SetDirty(l);
                copies[i] = l;
            }
            td.terrainLayers = copies;
            EditorUtility.SetDirty(td);
            return td;
        }

        /// <summary>輪郭線つきの描き方（元の描き方の写し）を作り、画面設定の一覧に足す。元の描き方（0番）はそのまま。</summary>
        private static int EnsureRenderer()
        {
            if (!File.Exists(RendererPath))
            {
                AssetDatabase.CopyAsset(RendererSrc, RendererPath);
            }
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Shaders/AnimeOutline.shader");
            Material mat = PrototypeSceneBuilder.SaveMaterial("AnimeOutline", shader, m =>
            {
                m.SetFloat("_Thickness", 1.6f);
                m.SetFloat("_DepthSens", 0.025f);
                m.SetFloat("_NormalSens", 0.3f);
                m.SetFloat("_FadeStart", 40f);
                m.SetFloat("_FadeEnd", 160f);
                m.SetColor("_LineColor", new Color(0.25f, 0.22f, 0.34f, 1f));
                m.SetFloat("_Strength", 0.9f);
            });

            if (data.rendererFeatures.Count == 0)
            {
                var feature = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
                feature.name = "AnimeOutline";
                feature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingPostProcessing;
                feature.requirements = ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal;
                feature.passMaterial = mat;
                feature.fetchColorBuffer = true;
                AssetDatabase.AddObjectToAsset(feature, data);
                AssetDatabase.SaveAssets();
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long localId);

                var so = new SerializedObject(data);
                SerializedProperty list = so.FindProperty("m_RendererFeatures");
                SerializedProperty map = so.FindProperty("m_RendererFeatureMap");
                list.arraySize++;
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = feature;
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                so.ApplyModifiedPropertiesWithoutUndo();
                data.SetDirty();
            }
            else
            {
                ((FullScreenPassRendererFeature)data.rendererFeatures[0]).passMaterial = mat;
                EditorUtility.SetDirty(data);
            }

            var urpSo = new SerializedObject(AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpPath));
            SerializedProperty renderers = urpSo.FindProperty("m_RendererDataList");
            for (int i = 0; i < renderers.arraySize; i++)
            {
                if (renderers.GetArrayElementAtIndex(i).objectReferenceValue == data) return i;
            }
            renderers.arraySize++;
            renderers.GetArrayElementAtIndex(renderers.arraySize - 1).objectReferenceValue = data;
            urpSo.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            return renderers.arraySize - 1;
        }
    }
}
