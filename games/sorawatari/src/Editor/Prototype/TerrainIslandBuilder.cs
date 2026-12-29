using System.Collections.Generic;
using System.IO;
using System.Linq;
using SkyCrossing.Combat;
using SkyCrossing.Core;
using SkyCrossing.Data;
using SkyCrossing.Player;
using SkyCrossing.UI;
using SkyCrossing.World;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace SkyCrossing.EditorTools
{
    /// <summary>
    /// 刷新 R2：始まりの島を「Unity の地形（Terrain）」で作り直した場面（Assets/_Project/Scenes/StartIsland_Terrain.unity）を、毎回まっさらから組み立てる。
    /// ・約 900m の浮き島。上の面は切れ目のない地形（なだらかな丘・北の山並み・森・草原・土の道・石畳の広場）。
    /// ・島の縁は地形に穴を開けて切り、下側の崖は自作の形（ここで作る）。
    /// ・質感の画像は、仮に「ここで作る自作の画像」（土・草・石畳・岩・苔）。CC0 の画像を作者が選んだら、差し替える。
    /// ・木・草・岩は手持ちの Quaternius（CC0）。
    /// 試作の場面（Prototype.unity）は、そのまま残す。
    /// </summary>
    public static class TerrainIslandBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/StartIsland_Terrain.unity";
        /// <summary>写実寄りの元の場面（画風をアニメ調にする前）。本番の場面（ScenePath）は、これを元にアニメ調にして作る。</summary>
        public const string RealisticScenePath = "Assets/_Project/Scenes/StartIsland_Terrain_Realistic.unity";
        private const string Folder = "Assets/_Project/Terrain/StartIsland";
        private const string TexFolder = Folder + "/Textures";
        private const string TreeFolder = PrototypeSceneBuilder.GeneratedFolder + "/TerrainPrefabs";

        public const float Size = 1024f;        // 地形の一辺（m）
        public const float MaxHeight = 220f;    // 地形の高さの幅（m）
        private const int HeightRes = 513;      // 高さの細かさ（2m ごと）
        private const int SplatRes = 512;       // 質感の塗り分けの細かさ（2m ごと）
        private const int DetailRes = 512;      // 草の細かさ（2m ごと）

        // 島の中心は原点。地形の左下は (-512, 0, -512)。
        public static readonly Vector2 Village = new Vector2(0f, -300f);
        public static readonly Vector3 NorthForest = new Vector3(-20f, 0f, 230f);

        private static readonly Vector2[][] Paths =
        {
            new[] { new Vector2(0f, -300f), new Vector2(35f, -170f), new Vector2(15f, -20f), new Vector2(-35f, 130f), new Vector2(-10f, 300f) },
            new[] { new Vector2(0f, -300f), new Vector2(140f, -270f), new Vector2(280f, -210f), new Vector2(370f, -120f) },
            new[] { new Vector2(15f, -20f), new Vector2(-140f, 30f), new Vector2(-300f, 60f), new Vector2(-380f, 90f) },
        };

        [MenuItem("SkyCrossing/Terrain/Build Start Island (Terrain)")]
        public static void Build()
        {
            PrototypeSceneBuilder.EnsureFolder(Folder);
            PrototypeSceneBuilder.EnsureFolder(TexFolder);
            PrototypeSceneBuilder.EnsureFolder(TreeFolder);
            PrototypeSceneBuilder.EnsureFolder("Assets/_Project/Scenes");
            PrototypeSceneBuilder.EnsureCharacterLayer();

            AnimatorController controller = PrototypeSceneBuilder.BuildAnimatorController();
            PlayerMovementSettings moveSettings = PrototypeSceneBuilder.LoadOrCreate<PlayerMovementSettings>(PrototypeSceneBuilder.DataFolder + "/PlayerMovement_Default.asset", _ => { });

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupLightAndAir();

            var world = new GameObject("World");
            Terrain terrain = BuildTerrain(world.transform);
            Physics.SyncTransforms();
            BuildUnderside(terrain, world.transform);
            Physics.SyncTransforms();
            PlaceRocks(terrain, world.transform);

            // 遠くに見える次の島（今の試作の島を、仮に置く）
            PrototypeSceneBuilder.FarIsland("FarIsland_1", new Vector3(250f, 120f, 1700f), world.transform);
            PrototypeSceneBuilder.FarIsland("FarIsland_2", new Vector3(-1500f, 40f, 900f), world.transform);

            var clouds = GameObject.CreatePrimitive(PrimitiveType.Plane);
            clouds.name = "CloudSea";
            Object.DestroyImmediate(clouds.GetComponent<Collider>());
            clouds.transform.SetParent(world.transform);
            clouds.transform.position = new Vector3(0f, -160f, 0f);
            clouds.transform.localScale = new Vector3(800f, 1f, 800f);
            clouds.GetComponent<MeshRenderer>().sharedMaterial = PrototypeSceneBuilder.SaveMaterial("CloudSea", Shader.Find("Universal Render Pipeline/Unlit"),
                m => m.SetColor("_BaseColor", new Color(0.93f, 0.95f, 0.98f)));
            clouds.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // ---- 主人公・カメラ・仕組み ----
            Vector3 spawn = SurfaceAt(terrain, Village.x, Village.y + 12f);
            GameObject player = PrototypeSceneBuilder.BuildPlayer(controller, moveSettings, spawn, out PlayerController playerController,
                out PlayerInputReader input, out PlayerCombat combat, out HealthComponent playerHealth);
            player.transform.rotation = Quaternion.LookRotation(Vector3.forward);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 3500f;
            cam.fieldOfView = 60f;
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camGo.AddComponent<AudioListener>();
            var orbit = camGo.AddComponent<OrbitCamera>();
            orbit.Configure(player.transform, input);
            camGo.transform.position = spawn + new Vector3(0f, 3f, -5f);
            playerController.Configure(moveSettings, input, camGo.transform);

            var systems = new GameObject("Systems");
            var respawn = systems.AddComponent<RespawnService>();
            systems.AddComponent<Dialogue.DialogueRunner>().Configure(input);
            systems.AddComponent<PrototypeHud>().Configure(playerController, combat, playerHealth);
            SoundBank bank = PrototypeSceneBuilder.LoadOrCreate<SoundBank>(PrototypeSceneBuilder.DataFolder + "/SoundBank_Default.asset", _ => { });
            systems.AddComponent<AudioService>().Configure(bank);
            systems.AddComponent<GameFeel>();
            var probe = systems.AddComponent<PerformanceProbe>();
            probe.Configure(player.transform, SurfaceAt(terrain, NorthForest.x, NorthForest.z) + Vector3.up * 2.5f, "北の森の中");

            Transform lighthouse = PrototypeSceneBuilder.Lighthouse("Lighthouse_Village", SurfaceAt(terrain, Village.x - 8f, Village.y - 6f),
                Quaternion.LookRotation(Vector3.forward), world.transform);
            respawn.Configure(playerController, lighthouse);

            BuildPostProcessing();

            EditorSceneManager.SaveScene(scene, RealisticScenePath);
            var scenes = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(PrototypeSceneBuilder.ScenePath, true) };
            scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
            TerrainData td = terrain.terrainData;
            Debug.Log($"[Terrain] 場面を保存：{RealisticScenePath} / 出発 {spawn} / 木 {td.treeInstanceCount} 本 / 草の種類 {td.detailPrototypes.Length}");
            // 本番の場面は、写実の場面を元にアニメ調にして作る（画風 第6版）
            AnimeMainBuilder.Build();
        }

        // ================= 光と空気 =================

        private static void SetupLightAndAir()
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.35f;
            sun.color = new Color(1f, 0.93f, 0.82f);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            sun.transform.rotation = Quaternion.Euler(34f, -40f, 0f);
            RenderSettings.sun = sun;

            Material sky = PrototypeSceneBuilder.SaveMaterial("Sky_Procedural_Terrain", Shader.Find("Skybox/Procedural"), m =>
            {
                m.SetFloat("_SunSize", 0.035f);
                m.SetFloat("_SunSizeConvergence", 6f);
                m.SetFloat("_AtmosphereThickness", 1.05f);
                m.SetColor("_SkyTint", new Color(0.5f, 0.62f, 0.82f));
                m.SetColor("_GroundColor", new Color(0.8f, 0.85f, 0.9f));
                m.SetFloat("_Exposure", 1.2f);
            });
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1f;
            // 遠くほど空の色に溶ける、かすみ（空気の厚み）
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.73f, 0.81f, 0.9f);
            RenderSettings.fogDensity = 0.00085f;
        }

        private static void BuildPostProcessing()
        {
            string path = Folder + "/StartIsland_Volume.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);
            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.25f);
            color.contrast.Override(10f);
            color.saturation.Override(8f);
            var wb = profile.Add<WhiteBalance>(true);
            wb.temperature.Override(6f);
            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(0.35f);
            bloom.threshold.Override(1.05f);
            bloom.scatter.Override(0.6f);
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.18f);
            vignette.smoothness.Override(0.45f);
            foreach (VolumeComponent c in profile.components)
            {
                c.name = c.GetType().Name;
                AssetDatabase.AddObjectToAsset(c, profile);
            }
            EditorUtility.SetDirty(profile);

            var go = new GameObject("PostProcess_Global");
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
        }

        // ================= 地形 =================

        /// <summary>島の縁の半径（向きで少しゆらぐ）。</summary>
        public static float EdgeRadius(float angle) =>
            440f + 70f * (Mathf.PerlinNoise(Mathf.Cos(angle) * 1.3f + 11f, Mathf.Sin(angle) * 1.3f + 11f) - 0.5f)
                 + 18f * (Mathf.PerlinNoise(Mathf.Cos(angle) * 4f + 3f, Mathf.Sin(angle) * 4f + 3f) - 0.5f);

        private static float Fbm(float x, float z, int octaves)
        {
            float sum = 0f, amp = 1f, norm = 0f, f = 1f;
            for (int i = 0; i < octaves; i++)
            {
                sum += amp * Mathf.PerlinNoise(x * f + 17.3f * i, z * f + 9.1f * i);
                norm += amp;
                amp *= 0.5f;
                f *= 2f;
            }
            return sum / norm;
        }

        /// <summary>道や村をならす前の、元の高さ（m）。</summary>
        private static float BaseHeight(float x, float z)
        {
            float h = 40f;
            h += 26f * Fbm(x / 300f + 50f, z / 300f + 50f, 4);           // 大きなうねり
            h += 7f * Fbm(x / 70f + 5f, z / 70f + 5f, 3);                // 小さな起伏
            float north = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(60f, 380f, z));
            float ridge = 1f - Mathf.Abs(Fbm(x / 160f + 20f, z / 160f + 20f, 3) * 2f - 1f);
            h += north * (35f + 55f * ridge);                              // 北の山並み
            float r = new Vector2(x, z).magnitude;
            float a = Mathf.Atan2(z, x);
            float edge = EdgeRadius(a);
            h -= 6f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(edge - 35f, edge, r)); // 縁は少し丸く下がる
            return h;
        }

        private static float PathDistance(float x, float z)
        {
            var p = new Vector2(x, z);
            float best = float.MaxValue;
            foreach (Vector2[] path in Paths)
            {
                for (int i = 0; i < path.Length - 1; i++)
                {
                    Vector2 a = path[i], b = path[i + 1];
                    Vector2 ab = b - a;
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                    // 道をゆるく曲げる
                    Vector2 q = a + ab * t;
                    Vector2 n = new Vector2(-ab.y, ab.x).normalized;
                    q += n * Mathf.Sin(t * Mathf.PI * 2f + i) * 9f * Mathf.Sin(t * Mathf.PI);
                    best = Mathf.Min(best, Vector2.Distance(p, q));
                }
            }
            return best;
        }

        private static float ForestValue(float x, float z) =>
            Mathf.PerlinNoise(x / 170f + 3.3f, z / 170f + 7.7f) * 0.8f + Mathf.PerlinNoise(x / 45f + 1.1f, z / 45f + 2.2f) * 0.2f
            + 0.12f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 250f, z)); // 北ほど森が多い

        private static Terrain BuildTerrain(Transform parent)
        {
            string tdPath = Folder + "/StartIsland_TerrainData.asset";
            AssetDatabase.DeleteAsset(tdPath);
            var td = new TerrainData { heightmapResolution = HeightRes };
            td.size = new Vector3(Size, MaxHeight, Size);
            td.alphamapResolution = SplatRes;
            td.baseMapResolution = 1024;
            td.SetDetailScatterMode(DetailScatterMode.InstanceCountMode); // 草の値を「本数」として読む（標準は「覆う割合」）
            td.SetDetailResolution(DetailRes, 32);
            AssetDatabase.CreateAsset(td, tdPath);

            float half = Size * 0.5f;
            float step = Size / (HeightRes - 1);

            // 1) 元の高さ＋村の広場をならす
            var h0 = new float[HeightRes, HeightRes];
            float village = BaseHeight(Village.x, Village.y);
            for (int iz = 0; iz < HeightRes; iz++)
            {
                for (int ix = 0; ix < HeightRes; ix++)
                {
                    float x = ix * step - half, z = iz * step - half;
                    float h = BaseHeight(x, z);
                    float dv = Vector2.Distance(new Vector2(x, z), Village);
                    h = Mathf.Lerp(village, h, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(38f, 75f, dv)));
                    h0[iz, ix] = h;
                }
            }
            // 2) 道：周りをなめらかにして、少しだけ低くする
            float[,] blurred = Blur(h0, 6);
            var heights = new float[HeightRes, HeightRes];
            for (int iz = 0; iz < HeightRes; iz++)
            {
                for (int ix = 0; ix < HeightRes; ix++)
                {
                    float x = ix * step - half, z = iz * step - half;
                    float w = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3f, 9f, PathDistance(x, z)));
                    float h = Mathf.Lerp(h0[iz, ix], blurred[iz, ix] - 0.35f, w);
                    heights[iz, ix] = Mathf.Clamp01(h / MaxHeight);
                }
            }
            td.SetHeights(0, 0, heights);

            // 3) 島の外に穴を開ける（縁で切れる）
            int holeRes = td.holesResolution;
            var solid = new bool[holeRes, holeRes];
            float hstep = Size / holeRes;
            for (int iz = 0; iz < holeRes; iz++)
            {
                for (int ix = 0; ix < holeRes; ix++)
                {
                    float x = (ix + 0.5f) * hstep - half, z = (iz + 0.5f) * hstep - half;
                    solid[iz, ix] = new Vector2(x, z).magnitude < EdgeRadius(Mathf.Atan2(z, x));
                }
            }
            td.SetHoles(0, 0, solid);

            // 4) 質感（土・草・石畳・岩・苔）
            td.terrainLayers = new[]
            {
                Layer("Grass", 7f, 0.08f, TexKind.Grass),
                Layer("Dirt", 5f, 0.12f, TexKind.Dirt),
                Layer("Cobble", 3.2f, 0.2f, TexKind.Cobble),
                Layer("Rock", 9f, 0.15f, TexKind.Rock),
                Layer("Moss", 6f, 0.05f, TexKind.Moss),
            };
            var splat = new float[SplatRes, SplatRes, 5];
            float sstep = Size / SplatRes;
            for (int iz = 0; iz < SplatRes; iz++)
            {
                for (int ix = 0; ix < SplatRes; ix++)
                {
                    float x = (ix + 0.5f) * sstep - half, z = (iz + 0.5f) * sstep - half;
                    float nx = (ix + 0.5f) / SplatRes, nz = (iz + 0.5f) / SplatRes;
                    float steep = td.GetSteepness(nx, nz);
                    float pathD = PathDistance(x, z);
                    float villageD = Vector2.Distance(new Vector2(x, z), Village);
                    float forest = ForestValue(x, z);

                    float rock = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(26f, 40f, steep));
                    float cobble = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(20f, 27f, villageD));
                    float dirt = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.2f, 4.5f, pathD));
                    dirt = Mathf.Max(dirt, 0.6f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.72f, 0.8f, Mathf.PerlinNoise(x / 35f + 8f, z / 35f + 8f))));
                    dirt = Mathf.Max(dirt, 0.5f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(27f, 40f, villageD))));
                    float moss = 0.85f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 0.68f, forest)) * (1f - rock);
                    // 優先：石畳 ＞ 道 ＞ 岩 ＞ 苔 ＞ 草
                    float rest = 1f;
                    float wC = cobble * rest; rest -= wC;
                    float wD = dirt * rest; rest -= wD;
                    float wR = rock * rest; rest -= wR;
                    float wM = moss * rest; rest -= wM;
                    splat[iz, ix, 0] = rest;
                    splat[iz, ix, 1] = wD;
                    splat[iz, ix, 2] = wC;
                    splat[iz, ix, 3] = wR;
                    splat[iz, ix, 4] = wM;
                }
            }
            td.SetAlphamaps(0, 0, splat);

            // 5) 木
            var treePrefabs = new[]
            {
                SinglePrefab("CommonTree_1", true), SinglePrefab("CommonTree_2", true), SinglePrefab("CommonTree_3", true),
                SinglePrefab("CommonTree_4", true), SinglePrefab("Pine_1", true), SinglePrefab("Pine_2", true), SinglePrefab("Pine_3", true),
            };
            td.treePrototypes = treePrefabs.Select(p => new TreePrototype { prefab = p }).ToArray();
            var trees = new List<TreeInstance>();
            var rng = new System.Random(7);
            const float spacing = 7.5f;
            for (float z = -half + 4f; z < half; z += spacing)
            {
                for (float x = -half + 4f; x < half; x += spacing)
                {
                    float px = x + (float)(rng.NextDouble() - 0.5) * spacing * 0.9f;
                    float pz = z + (float)(rng.NextDouble() - 0.5) * spacing * 0.9f;
                    float forest = ForestValue(px, pz);
                    bool lone = rng.NextDouble() < 0.004; // 草原の一本木
                    if (forest < 0.6f && !lone)
                    {
                        continue;
                    }
                    if (new Vector2(px, pz).magnitude > EdgeRadius(Mathf.Atan2(pz, px)) - 22f
                        || PathDistance(px, pz) < 7f || Vector2.Distance(new Vector2(px, pz), Village) < 75f)
                    {
                        continue;
                    }
                    float nx = (px + half) / Size, nz = (pz + half) / Size;
                    if (td.GetSteepness(nx, nz) > 27f)
                    {
                        continue;
                    }
                    float height = td.GetInterpolatedHeight(nx, nz);
                    bool pine = height > 95f || rng.NextDouble() < 0.25;
                    int proto = pine ? 4 + rng.Next(3) : rng.Next(4);
                    float s = 1.3f + (float)rng.NextDouble() * 0.8f;
                    trees.Add(new TreeInstance
                    {
                        position = new Vector3(nx, height / MaxHeight, nz),
                        prototypeIndex = proto,
                        widthScale = s,
                        heightScale = s * (0.9f + (float)rng.NextDouble() * 0.25f),
                        rotation = (float)(rng.NextDouble() * Mathf.PI * 2.0),
                        color = Color.Lerp(new Color(0.85f, 0.88f, 0.8f), Color.white, (float)rng.NextDouble()),
                        lightmapColor = Color.white,
                    });
                }
            }
            td.SetTreeInstances(trees.ToArray(), true);

            // 6) 草花（草原に多く、森と道と岩には少なく）
            td.detailPrototypes = new[]
            {
                Detail(SinglePrefab("Grass_Common_Tall", false), 0.9f, 1.4f),
                Detail(SinglePrefab("Grass_Wispy_Short", false), 0.9f, 1.3f),
                Detail(SinglePrefab("Flower_3_Group", false), 0.8f, 1.2f),
                Detail(SinglePrefab("Flower_4_Group", false), 0.8f, 1.2f),
            };
            var grassA = new int[DetailRes, DetailRes];
            var grassB = new int[DetailRes, DetailRes];
            var flowerA = new int[DetailRes, DetailRes];
            var flowerB = new int[DetailRes, DetailRes];
            for (int iz = 0; iz < DetailRes; iz++)
            {
                for (int ix = 0; ix < DetailRes; ix++)
                {
                    float grass = splat[iz * SplatRes / DetailRes, ix * SplatRes / DetailRes, 0];
                    if (grass < 0.5f)
                    {
                        continue;
                    }
                    float x = (ix + 0.5f) * sstep - half, z = (iz + 0.5f) * sstep - half;
                    float meadow = Mathf.PerlinNoise(x / 25f + 40f, z / 25f + 40f);
                    grassA[iz, ix] = grass > 0.8f ? 4 + (meadow > 0.5f ? 2 : 0) : 2;
                    grassB[iz, ix] = meadow < 0.45f ? 4 : 2;
                    float fl = Mathf.PerlinNoise(x / 18f + 70f, z / 18f + 70f);
                    flowerA[iz, ix] = fl > 0.66f ? 2 : 0;
                    flowerB[iz, ix] = fl < 0.28f ? 2 : 0;
                }
            }
            td.SetDetailLayer(0, 0, 0, grassA);
            td.SetDetailLayer(0, 0, 1, grassB);
            td.SetDetailLayer(0, 0, 2, flowerA);
            td.SetDetailLayer(0, 0, 3, flowerB);
            EditorUtility.SetDirty(td);

            GameObject go = Terrain.CreateTerrainGameObject(td);
            go.name = "Terrain_StartIsland";
            go.transform.SetParent(parent);
            go.transform.position = new Vector3(-half, 0f, -half);
            go.isStatic = true;
            Terrain terrain = go.GetComponent<Terrain>();
            terrain.materialTemplate = PrototypeSceneBuilder.SaveMaterial("Terrain_URP_Lit", Shader.Find("Universal Render Pipeline/Terrain/Lit"), _ => { });
            terrain.drawInstanced = true;
            terrain.heightmapPixelError = 4f;
            terrain.basemapDistance = 350f;
            terrain.treeDistance = 650f;
            terrain.treeBillboardDistance = 120f;
            terrain.treeMaximumFullLODCount = 400;
            terrain.detailObjectDistance = 90f;
            terrain.detailObjectDensity = 1f;
            terrain.shadowCastingMode = ShadowCastingMode.TwoSided;
            return terrain;
        }

        private static float[,] Blur(float[,] src, int radius)
        {
            int n = src.GetLength(0);
            var tmp = new float[n, n];
            var dst = new float[n, n];
            for (int z = 0; z < n; z++)
            {
                for (int x = 0; x < n; x++)
                {
                    float s = 0f; int c = 0;
                    for (int k = -radius; k <= radius; k++)
                    {
                        int xx = Mathf.Clamp(x + k, 0, n - 1);
                        s += src[z, xx]; c++;
                    }
                    tmp[z, x] = s / c;
                }
            }
            for (int z = 0; z < n; z++)
            {
                for (int x = 0; x < n; x++)
                {
                    float s = 0f; int c = 0;
                    for (int k = -radius; k <= radius; k++)
                    {
                        int zz = Mathf.Clamp(z + k, 0, n - 1);
                        s += tmp[zz, x]; c++;
                    }
                    dst[z, x] = s / c;
                }
            }
            return dst;
        }

        public static Vector3 SurfaceAt(Terrain terrain, float x, float z)
        {
            var p = new Vector3(x, 0f, z);
            p.y = terrain.SampleHeight(p) + terrain.transform.position.y;
            return p;
        }

        // ================= 島の下（崖） =================

        private static void BuildUnderside(Terrain terrain, Transform parent)
        {
            const int Around = 240;
            const int Rings = 14;
            const float Depth = 170f;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            var rng = new System.Random(11);
            for (int k = 0; k <= Rings; k++)
            {
                float t = k / (float)Rings;
                for (int i = 0; i <= Around; i++)
                {
                    float a = (i % Around) / (float)Around * Mathf.PI * 2f;
                    float edge = EdgeRadius(a) + 2.5f;
                    Vector3 top = SurfaceAt(terrain, Mathf.Cos(a) * (edge - 3.5f), Mathf.Sin(a) * (edge - 3.5f));
                    float jitter = k == 0 ? 0f : (Mathf.PerlinNoise(a * 6f + k * 0.7f, k * 0.37f) - 0.5f) * 18f * Mathf.Sin(t * Mathf.PI);
                    // 上の 2 段は、ほぼまっすぐ下がる崖。その下は、下へ細くなる岩の根
                    float radius = k == 0 ? edge : k == 1 ? edge + 3f : edge * (1f - 0.9f * Mathf.Pow((t - 1f / Rings) / (1f - 1f / Rings), 1.4f)) + jitter;
                    float y = k == 0 ? top.y - 0.6f : top.y - 4f - (Depth + 40f * (Mathf.PerlinNoise(a * 2f, 3f) - 0.5f)) * Mathf.Pow(t, 0.85f);
                    verts.Add(new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius));
                    uvs.Add(new Vector2(i / (float)Around * 70f, y / 9f));
                }
            }
            int row = Around + 1;
            for (int k = 0; k < Rings; k++)
            {
                for (int i = 0; i < Around; i++)
                {
                    int a = k * row + i, b = a + 1, c = a + row, d = c + 1;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(b); tris.Add(d); tris.Add(c);
                }
            }
            // いちばん下の先をふさぐ
            int tip = verts.Count;
            verts.Add(new Vector3(0f, verts[Rings * row].y - 30f, 0f));
            uvs.Add(new Vector2(0f, 0f));
            for (int i = 0; i < Around; i++)
            {
                int a = Rings * row + i;
                tris.Add(a); tris.Add(a + 1); tris.Add(tip);
            }
            var mesh = new Mesh { name = "StartIsland_Underside", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            // 外向きになっているかを確かめ、内向きなら裏返す
            if (Vector3.Dot(mesh.normals[row + Around / 4], verts[row + Around / 4].normalized) < 0f)
            {
                for (int i = 0; i < tris.Count; i += 3)
                {
                    (tris[i + 1], tris[i + 2]) = (tris[i + 2], tris[i + 1]);
                }
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
            }
            string meshPath = Folder + "/StartIsland_Underside.asset";
            AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(mesh, meshPath);

            var go = new GameObject("Island_Underside");
            go.transform.SetParent(parent);
            go.isStatic = true;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            Texture2D rock = MakeTexture("Rock", TexKind.Rock, out Texture2D rockNormal);
            go.AddComponent<MeshRenderer>().sharedMaterial = PrototypeSceneBuilder.SaveMaterial("Underside_Rock", Shader.Find("Universal Render Pipeline/Lit"), m =>
            {
                m.SetTexture("_BaseMap", rock);
                m.SetColor("_BaseColor", new Color(0.82f, 0.78f, 0.72f));
                m.SetTexture("_BumpMap", rockNormal);
                m.EnableKeyword("_NORMALMAP");
                m.SetFloat("_Smoothness", 0.12f);
            });
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        // ================= 岩 =================

        private static void PlaceRocks(Terrain terrain, Transform parent)
        {
            var root = new GameObject("Rocks");
            root.transform.SetParent(parent);
            var rng = new System.Random(5);
            string[] names = { "Rock_Medium_1", "Rock_Medium_2", "Rock_Medium_3" };
            int placed = 0;
            for (int i = 0; i < 3000 && placed < 160; i++)
            {
                float x = (float)(rng.NextDouble() * 2 - 1) * 450f, z = (float)(rng.NextDouble() * 2 - 1) * 450f;
                if (new Vector2(x, z).magnitude > EdgeRadius(Mathf.Atan2(z, x)) - 8f || PathDistance(x, z) < 5f
                    || Vector2.Distance(new Vector2(x, z), Village) < 45f)
                {
                    continue;
                }
                float steep = terrain.terrainData.GetSteepness((x + Size * 0.5f) / Size, (z + Size * 0.5f) / Size);
                // 斜面と森の縁に多く、草原にはまばらに
                if (steep < 12f && rng.NextDouble() > 0.15)
                {
                    continue;
                }
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrototypeSceneBuilder.Q}/NatureMegaKit/Models/{names[rng.Next(names.Length)]}.fbx");
                if (prefab == null)
                {
                    continue;
                }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                Vector3 p = SurfaceAt(terrain, x, z);
                float s = 1.4f + (float)rng.NextDouble() * 2.6f;
                go.transform.position = p - Vector3.up * s * 0.25f; // 少し埋めて、置いた感じを消す
                go.transform.rotation = Quaternion.Euler((float)rng.NextDouble() * 20f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 20f);
                go.transform.localScale = Vector3.one * s;
                foreach (Transform t in go.GetComponentsInChildren<Transform>())
                {
                    t.gameObject.isStatic = true;
                }
                foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>())
                {
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    mc.convex = true;
                }
                placed++;
            }
        }

        // ================= 木・草の部品 =================

        /// <summary>
        /// 地形の木と草は「いちばん上に形と見た目がある部品」でないと描けないので、模型の形を1つにまとめた部品を作る。
        /// 葉は透ける所を切り抜く材質に差し替える。木には幹の当たりを付ける。
        /// </summary>
        private static GameObject SinglePrefab(string model, bool tree)
        {
            string path = $"{TreeFolder}/{model}_Terrain.prefab";
            var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrototypeSceneBuilder.Q}/NatureMegaKit/Models/{model}.fbx");
            var temp = (GameObject)PrefabUtility.InstantiatePrefab(src);
            temp.transform.position = Vector3.zero;
            temp.transform.rotation = Quaternion.identity;
            temp.transform.localScale = Vector3.one;
            var combines = new List<CombineInstance>();
            var mats = new List<Material>();
            foreach (MeshFilter mf in temp.GetComponentsInChildren<MeshFilter>())
            {
                var r = mf.GetComponent<MeshRenderer>();
                for (int s = 0; s < mf.sharedMesh.subMeshCount; s++)
                {
                    combines.Add(new CombineInstance { mesh = mf.sharedMesh, subMeshIndex = s, transform = mf.transform.localToWorldMatrix });
                    Material m = PrototypeSceneBuilder.LeafSafe(r.sharedMaterials[Mathf.Min(s, r.sharedMaterials.Length - 1)]);
                    m.enableInstancing = true;
                    mats.Add(m);
                }
            }
            Object.DestroyImmediate(temp);

            var mesh = new Mesh { name = model + "_Terrain" };
            mesh.CombineMeshes(combines.ToArray(), false, true);
            // 同じ材質の部分をまとめる
            var groups = mats.Select((m, i) => (m, i)).GroupBy(p => p.m).ToList();
            if (groups.Count < mats.Count)
            {
                var merged = new Mesh { name = mesh.name };
                merged.SetVertices(mesh.vertices);
                merged.SetNormals(mesh.normals);
                if (mesh.uv.Length > 0) merged.SetUVs(0, mesh.uv);
                if (mesh.colors.Length > 0) merged.SetColors(mesh.colors);
                merged.subMeshCount = groups.Count;
                for (int g = 0; g < groups.Count; g++)
                {
                    merged.SetTriangles(groups[g].SelectMany(p => mesh.GetTriangles(p.i)).ToArray(), g);
                }
                merged.RecalculateBounds();
                mesh = merged;
                mats = groups.Select(g => g.Key).ToList();
            }
            string meshPath = $"{TreeFolder}/{model}_Terrain_Mesh.asset";
            AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(mesh, meshPath);

            var go = new GameObject(model + "_Terrain");
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats.ToArray();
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
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        private static DetailPrototype Detail(GameObject prefab, float min, float max) => new DetailPrototype
        {
            prototype = prefab,
            usePrototypeMesh = true,
            renderMode = DetailRenderMode.VertexLit,
            useInstancing = true,
            minWidth = min, maxWidth = max, minHeight = min, maxHeight = max,
            healthyColor = Color.white,
            dryColor = new Color(0.9f, 0.86f, 0.7f),
            noiseSpread = 0.3f,
        };

        // ================= 仮の質感の画像（自作） =================

        private enum TexKind { Grass, Dirt, Cobble, Rock, Moss }

        private static TerrainLayer Layer(string name, float tile, float smooth, TexKind kind)
        {
            string path = $"{Folder}/Layer_{name}.terrainlayer";
            AssetDatabase.DeleteAsset(path);
            Texture2D diffuse = MakeTexture(name, kind, out Texture2D normal);
            var layer = new TerrainLayer
            {
                diffuseTexture = diffuse,
                normalMapTexture = normal,
                tileSize = new Vector2(tile, tile),
                smoothness = smooth,
                metallic = 0f,
                normalScale = 1f,
            };
            AssetDatabase.CreateAsset(layer, path);
            return layer;
        }

        private static Texture2D MakeTexture(string name, TexKind kind, out Texture2D normal)
        {
            const int N = 512;
            string colPath = $"{TexFolder}/T_{name}_Color.png";
            string nrmPath = $"{TexFolder}/T_{name}_Normal.png";
            var height = new float[N, N];
            var col = new Color[N * N];
            var rng = new System.Random(name.GetHashCode());
            // 石畳の石の中心（つなぎ目が切れないよう、端をまたいで繰り返す）
            var cells = new List<Vector2>();
            for (int gy = 0; gy < 6; gy++)
            {
                for (int gx = 0; gx < 6; gx++)
                {
                    cells.Add(new Vector2((gx + 0.2f + 0.6f * (float)rng.NextDouble()) / 6f, (gy + 0.2f + 0.6f * (float)rng.NextDouble()) / 6f));
                }
            }
            for (int y = 0; y < N; y++)
            {
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N, v = y / (float)N;
                    float n1 = Tile(u, v, 8f, 1f), n2 = Tile(u, v, 32f, 2f), n3 = Tile(u, v, 96f, 3f);
                    float h; Color c;
                    switch (kind)
                    {
                        case TexKind.Grass:
                            h = 0.5f * n2 + 0.5f * n3;
                            c = Color.Lerp(new Color(0.24f, 0.36f, 0.13f), new Color(0.42f, 0.52f, 0.2f), n1 * 0.7f + n3 * 0.3f);
                            c = Color.Lerp(c, new Color(0.5f, 0.48f, 0.26f), Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 0.75f, n2)) * 0.5f);
                            break;
                        case TexKind.Dirt:
                            h = 0.6f * n2 + 0.4f * n3;
                            c = Color.Lerp(new Color(0.33f, 0.24f, 0.16f), new Color(0.52f, 0.41f, 0.29f), n1 * 0.5f + n3 * 0.5f);
                            if (n3 > 0.72f) { c = Color.Lerp(c, new Color(0.6f, 0.57f, 0.52f), 0.6f); h += 0.3f; } // 小石
                            break;
                        case TexKind.Cobble:
                        {
                            float d1 = 9f, d2 = 9f; int id = 0;
                            for (int i = 0; i < cells.Count; i++)
                            {
                                for (int oy = -1; oy <= 1; oy++)
                                {
                                    for (int ox = -1; ox <= 1; ox++)
                                    {
                                        float d = Vector2.Distance(new Vector2(u, v), cells[i] + new Vector2(ox, oy));
                                        if (d < d1) { d2 = d1; d1 = d; id = i; }
                                        else if (d < d2) { d2 = d; }
                                    }
                                }
                            }
                            float edge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.005f, 0.03f, d2 - d1));
                            float tone = (id * 37 % 11) / 11f;
                            h = edge * (0.7f + 0.3f * n3);
                            c = Color.Lerp(new Color(0.42f, 0.4f, 0.37f), new Color(0.62f, 0.6f, 0.55f), tone * 0.6f + n3 * 0.4f);
                            c = Color.Lerp(new Color(0.33f, 0.31f, 0.26f), c, edge);
                            break;
                        }
                        case TexKind.Rock:
                            h = 0.5f * n1 + 0.3f * n2 + 0.2f * n3;
                            float strata = Mathf.Abs(Mathf.Sin((v * 6f + n1 * 1.5f) * Mathf.PI * 2f));
                            c = Color.Lerp(new Color(0.36f, 0.35f, 0.33f), new Color(0.6f, 0.58f, 0.54f), n2 * 0.6f + strata * 0.4f);
                            h += strata * 0.2f;
                            break;
                        default:
                            h = 0.4f * n2 + 0.6f * n3;
                            c = Color.Lerp(new Color(0.16f, 0.25f, 0.1f), new Color(0.3f, 0.4f, 0.16f), n2 * 0.5f + n3 * 0.5f);
                            break;
                    }
                    height[y, x] = h;
                    c.a = 0.25f;
                    col[y * N + x] = c;
                }
            }
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true);
            tex.SetPixels(col);
            tex.Apply();
            File.WriteAllBytes(colPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            var nrm = new Color[N * N];
            float strength = kind == TexKind.Cobble ? 4f : 3f;
            for (int y = 0; y < N; y++)
            {
                for (int x = 0; x < N; x++)
                {
                    float dx = height[y, (x + 1) % N] - height[y, (x + N - 1) % N];
                    float dy = height[(y + 1) % N, x] - height[(y + N - 1) % N, x];
                    Vector3 n = new Vector3(-dx * strength, -dy * strength, 1f).normalized;
                    nrm[y * N + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }
            var ntex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            ntex.SetPixels(nrm);
            ntex.Apply();
            File.WriteAllBytes(nrmPath, ntex.EncodeToPNG());
            Object.DestroyImmediate(ntex);

            AssetDatabase.ImportAsset(colPath);
            AssetDatabase.ImportAsset(nrmPath);
            var ci = (TextureImporter)AssetImporter.GetAtPath(colPath);
            ci.wrapMode = TextureWrapMode.Repeat;
            ci.sRGBTexture = true;
            ci.SaveAndReimport();
            var ni = (TextureImporter)AssetImporter.GetAtPath(nrmPath);
            ni.textureType = TextureImporterType.NormalMap;
            ni.wrapMode = TextureWrapMode.Repeat;
            ni.SaveAndReimport();
            normal = AssetDatabase.LoadAssetAtPath<Texture2D>(nrmPath);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(colPath);
        }

        /// <summary>端と端がつながる（くり返しても継ぎ目が出ない）ゆらぎ。</summary>
        private static float Tile(float u, float v, float freq, float seed)
        {
            float a = u * Mathf.PI * 2f, b = v * Mathf.PI * 2f;
            float r = freq / (Mathf.PI * 2f);
            // 円の上をたどる 2 つの座標で、ゆらぎを継ぎ目なしにする
            float x = Mathf.Cos(a) * r + seed * 13f, y = Mathf.Sin(a) * r + seed * 7f;
            float z = Mathf.Cos(b) * r + seed * 5f, w = Mathf.Sin(b) * r + seed * 3f;
            return (Mathf.PerlinNoise(x + z, y + w) + Mathf.PerlinNoise(x - w, z + y)) * 0.5f;
        }
    }
}
