using System.Collections.Generic;
using System.IO;
using System.Linq;
using SkyCrossing.Combat;
using SkyCrossing.Core;
using SkyCrossing.Data;
using SkyCrossing.Dialogue;
using SkyCrossing.Enemies;
using SkyCrossing.Player;
using SkyCrossing.UI;
using SkyCrossing.World;
using Unity.AI.Navigation;
using Unity.Mathematics;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Splines;

namespace SkyCrossing.EditorTools
{
    /// <summary>
    /// 段階1の試作の場面（Assets/_Project/Scenes/Prototype.unity）を、毎回まっさらから組み立てる道具。
    /// 何度実行しても同じ結果になる（場面は作り直し、データは無ければ作る）。
    /// 外部素材から作った物（動きの写し・葉の材質）は Assets/ThirdParty/_Generated/ に置く（GitHub に載せない）。
    /// </summary>
    public static class PrototypeSceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/Prototype.unity";
        internal const string DataFolder = "Assets/_Project/ScriptableObjects";
        private const string MaterialFolder = "Assets/_Project/Materials/Prototype";
        internal const string GeneratedFolder = "Assets/ThirdParty/_Generated";
        internal const string IslandsFolder = "Assets/_Project/Models/Islands";
        internal const string Q = "Assets/ThirdParty/Quaternius";
        private const string CharacterPath = Q + "/BaseCharacters/Models/Superhero_Male_FullBody.fbx";
        // game-3dmodel の新しい人物（届いたら Assets/_Project/Models/Characters/ に置く。無ければ素体を使う）
        internal const string CharactersFolder = "Assets/_Project/Models/Characters";
        private static string HeroPath => Pick(CharactersFolder + "/Hero_v1.fbx");
        private static string SwordsmanPath => Pick(CharactersFolder + "/Enemy_Swordsman_v3.fbx"); // v1・v2 は使わない（game-3dmodel）
        private static string ArcherPath => Pick(CharactersFolder + "/Enemy_Archer_v1.fbx");
        private static string Pick(string path) => File.Exists(path) ? path : CharacterPath;
        private static bool IsCustom(string path) => path != CharacterPath;
        private const string NpcPath = Q + "/UAL2/FemaleMannequin/Mannequin_F.fbx";
        public const int CharacterLayer = GameData.CharacterLayer;

        public static readonly Vector3 IslandA = new Vector3(0f, 40f, 0f);
        public static readonly Vector3 IslandB = new Vector3(145f, 20f, 0f);
        public static readonly Vector3 IslandC = new Vector3(55f, 60f, 115f);
        public static readonly Vector3 FarIsland1 = new Vector3(600f, 80f, 4000f);
        public static readonly Vector3 FarIsland2 = new Vector3(-900f, 0f, 3900f);

        private static readonly (string fbx, string clip, bool loop)[] Clips =
        {
            (Q + "/UAL1/UAL1_Standard.fbx", "Idle_Loop", true),
            (Q + "/UAL1/UAL1_Standard.fbx", "Walk_Loop", true),
            (Q + "/UAL1/UAL1_Standard.fbx", "Jog_Fwd_Loop", true),
            (Q + "/UAL1/UAL1_Standard.fbx", "Sprint_Loop", true),
            (Q + "/UAL1/UAL1_Standard.fbx", "Jump_Start", false),
            (Q + "/UAL1/UAL1_Standard.fbx", "Jump_Loop", true),
            (Q + "/UAL1/UAL1_Standard.fbx", "Jump_Land", false),
            (Q + "/UAL1/UAL1_Standard.fbx", "Roll", false),
            (Q + "/UAL1/UAL1_Standard.fbx", "Sword_Attack", false),
            (Q + "/UAL1/UAL1_Standard.fbx", "Sword_Idle", true),
            (Q + "/UAL1/UAL1_Standard.fbx", "Hit_Chest", false),
            (Q + "/UAL1/UAL1_Standard.fbx", "Death01", false),
            (Q + "/UAL1/UAL1_Standard.fbx", "Spell_Simple_Shoot", false),
            (Q + "/UAL2/UAL2_Standard.fbx", "Sword_Regular_A", false),
            (Q + "/UAL2/UAL2_Standard.fbx", "Sword_Regular_B", false),
            (Q + "/UAL2/UAL2_Standard.fbx", "Sword_Regular_C", false),
            (Q + "/UAL2/UAL2_Standard.fbx", "OverhandThrow", false),
        };

        private static readonly Dictionary<string, Material> MaterialCache = new Dictionary<string, Material>();

        /// <summary>場面を組み立てて保存し、書き出しの一覧にも入れる。</summary>
        [MenuItem("SkyCrossing/Prototype/Build Prototype Scene")]
        public static void Build()
        {
            MaterialCache.Clear();
            EnsureFolder(DataFolder);
            EnsureFolder(MaterialFolder);
            EnsureFolder(GeneratedFolder + "/Animations");
            EnsureFolder(GeneratedFolder + "/Materials");
            EnsureFolder("Assets/_Project/Scenes");
            EnsureCharacterLayer();

            AnimatorController controller = BuildAnimatorController();
            PlayerMovementSettings moveSettings = LoadOrCreate<PlayerMovementSettings>(DataFolder + "/PlayerMovement_Default.asset", _ => { });
            EnemyDefinition swordsman = LoadOrCreate<EnemyDefinition>(DataFolder + "/Enemy_Swordsman.asset", e =>
            {
                e.displayName = "剣兵"; e.maxHealth = 40f; e.damage = 12f; e.windup = 0.6f; e.recover = 0.9f;
                e.moveSpeed = 3.5f; e.aggroRange = 18f; e.attackRange = 1.8f; e.isRanged = false;
            });
            EnemyDefinition archer = LoadOrCreate<EnemyDefinition>(DataFolder + "/Enemy_Archer.asset", e =>
            {
                e.displayName = "弓兵"; e.maxHealth = 25f; e.damage = 8f; e.windup = 1.0f; e.recover = 1.2f;
                e.moveSpeed = 3f; e.aggroRange = 28f; e.attackRange = 14f; e.isRanged = true;
                e.preferredDistance = 12f; e.projectileSpeed = 22f;
            });
            QuestDefinition quest = LoadOrCreate<QuestDefinition>(DataFolder + "/Quest_LiberateCamp.asset", q =>
            {
                q.title = "陣地を解放せよ";
                q.objective = "東の島の空賊の陣地を解放する";
                q.reportObjective = "村の長に報告する（東の島の上昇気流で戻れる）";
            });
            DialogueData intro = Dialogue("Dialogue_Elder_Intro", "村の長", new[]
            {
                "おお、旅の人。よく来てくれた。",
                "東の大きな島に、空賊が陣地を作ってしまってな。北の島へ渡る風の道が止められておる。",
                "島の端から跳んで、空中でもう一度 Space を押せば、滑空して東の島へ渡れる。",
                "剣を当てると風の力がたまる。たまったら、右クリックで風の刃を放つのじゃ。",
                "どうか、陣地を解放してくれんか。",
            });
            DialogueData waiting = Dialogue("Dialogue_Elder_Waiting", "村の長", new[]
            {
                "陣地は東の島じゃ。滑空の体力（黄色の帯）に気をつけるのじゃぞ。",
                "もし雲の下へ落ちても、灯台の光が、そなたを呼び戻してくれる。",
            });
            DialogueData report = Dialogue("Dialogue_Elder_Report", "村の長", new[]
            {
                "見事じゃ！ 陣地の旗が青く変わったのが、ここからも見えたぞ。",
                "風の道がまた流れ始めた。東の島の端の、青い風に跳びこめば、北の島へ運んでくれる。",
                "ありがとう、旅の人。",
            });
            DialogueData after = Dialogue("Dialogue_Elder_After", "村の長", new[]
            {
                "空の向こうにも、まだ島がたくさんある。いつか行ってみるとよい。",
            });

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ---- 光と空 ----
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.color = new Color(1f, 0.96f, 0.88f);
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
            RenderSettings.sun = sun;

            Material sky = SaveMaterial("Sky_Procedural", Shader.Find("Skybox/Procedural"), m =>
            {
                m.SetFloat("_SunSize", 0.04f);
                m.SetFloat("_AtmosphereThickness", 0.9f);
                m.SetColor("_SkyTint", new Color(0.45f, 0.6f, 0.85f));
                m.SetColor("_GroundColor", new Color(0.85f, 0.9f, 0.95f));
                m.SetFloat("_Exposure", 1.25f);
            });
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.72f, 0.82f, 0.93f);
            RenderSettings.fogStartDistance = 400f;
            RenderSettings.fogEndDistance = 5200f;

            // ---- 島 ----
            var world = new GameObject("World");
            Island("Island_A_v5", IslandA, world.transform);
            Island("Island_B_v5", IslandB, world.transform);
            Island("Island_C_v5", IslandC, world.transform);
            Island("FarIsland_1_v1", FarIsland1, world.transform);
            Island("FarIsland_2_v1", FarIsland2, world.transform);
            Physics.SyncTransforms();

            // 雲の海（見た目だけ。当たり判定なし。これより下 -50m に落ちると再開）
            var clouds = GameObject.CreatePrimitive(PrimitiveType.Plane);
            clouds.name = "CloudSea";
            Object.DestroyImmediate(clouds.GetComponent<Collider>());
            clouds.transform.SetParent(world.transform);
            clouds.transform.position = new Vector3(0f, -25f, 1500f);
            clouds.transform.localScale = new Vector3(1200f, 1f, 1200f);
            clouds.GetComponent<MeshRenderer>().sharedMaterial = SaveMaterial("CloudSea", Shader.Find("Universal Render Pipeline/Unlit"),
                m => m.SetColor("_BaseColor", new Color(0.93f, 0.95f, 0.98f)));
            clouds.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            Vector3 groundA = GroundAt(IslandA.x + 4f, IslandA.z + 4f, IslandA.y);
            Vector3 groundB = GroundAt(IslandB.x, IslandB.z, IslandB.y);
            Vector3 groundC = GroundAt(IslandC.x, IslandC.z, IslandC.y);

            // ---- 主人公 ----
            GameObject player = BuildPlayer(controller, moveSettings, groundA, out PlayerController playerController,
                out PlayerInputReader input, out PlayerCombat combat, out HealthComponent playerHealth);
            Vector3 toB = IslandB - IslandA;
            toB.y = 0f;
            player.transform.rotation = Quaternion.LookRotation(toB.normalized);

            // ---- カメラ ----
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 4500f;
            cam.fieldOfView = 60f;
            camGo.AddComponent<AudioListener>();
            var orbit = camGo.AddComponent<OrbitCamera>();
            orbit.Configure(player.transform, input);
            camGo.transform.position = groundA + new Vector3(0f, 3f, -5f);
            playerController.Configure(moveSettings, input, camGo.transform);

            // ---- 仕組み ----
            var systems = new GameObject("Systems");
            var respawn = systems.AddComponent<RespawnService>();
            var dialogue = systems.AddComponent<DialogueRunner>();
            dialogue.Configure(input);
            var questLog = systems.AddComponent<QuestLog>();
            var hud = systems.AddComponent<PrototypeHud>();
            hud.Configure(playerController, combat, playerHealth);
            SoundBank bank = LoadOrCreate<SoundBank>(DataFolder + "/SoundBank_Default.asset", _ => { });
            SoundBankSetup.Apply(bank); // ダウンロード済みの音を登録（無い音は無音のまま）
            systems.AddComponent<AudioService>().Configure(bank);
            systems.AddComponent<GameFeel>();
            systems.AddComponent<MusicDirector>().Configure(player.transform);
            var probe = systems.AddComponent<PerformanceProbe>();
            probe.Configure(player.transform, FarIsland1 + new Vector3(0f, 60f, -140f));

            // ---- 灯台（再開の場所）----
            Transform lighthouseA = Lighthouse("Lighthouse_A", groundA + new Vector3(-6f, 0f, -4f), player.transform.rotation, world.transform);
            Lighthouse("Lighthouse_B", GroundAt(IslandB.x - 30f, IslandB.z + 10f, IslandB.y), Quaternion.LookRotation(Vector3.right), world.transform);
            Lighthouse("Lighthouse_C", groundC + new Vector3(3f, 0f, 0f), Quaternion.identity, world.transform);
            respawn.Configure(playerController, lighthouseA);

            // ---- 村の長 ----
            Vector3 npcPos = groundA + new Vector3(3f, 0f, 3.5f);
            GameObject npc = BuildNpc(controller, npcPos, player.transform.position);
            npc.GetComponent<NpcInteractable>().Configure(intro, waiting, report, after);

            // ---- 上昇気流 ----
            Vector3 toC = (IslandC - IslandA);
            toC.y = 0f;
            Vector3 edgeAtoC = EdgeTowards(IslandA, toC.normalized, IslandA.y);
            UpdraftZone("Updraft_A_to_C", edgeAtoC + toC.normalized * 8f + Vector3.down * 10f, 6f, 85f, world.transform);
            Vector3 toA = IslandA - IslandB;
            toA.y = 0f;
            Vector3 edgeBtoA = EdgeTowards(IslandB, toA.normalized, IslandB.y);
            UpdraftZone("Updraft_B_to_A", edgeBtoA + toA.normalized * 8f + Vector3.down * 10f, 6f, 70f, world.transform);

            // ---- 風の道（B → C。陣地を解放すると動く）----
            Vector3 toCfromB = IslandC - IslandB;
            toCfromB.y = 0f;
            Vector3 windStart = EdgeTowards(IslandB, toCfromB.normalized, IslandB.y) - toCfromB.normalized * 4f + Vector3.up * 2.5f;
            Vector3 windEnd = groundC + Vector3.up * 8f;
            WindCurrent wind = WindPath("WindCurrent_B_to_C", windStart, windEnd, world.transform);

            // ---- 敵の陣地（島B）----
            Vector3 campCenter = groundB + new Vector3(10f, 0f, -8f);
            campCenter = GroundAt(campCenter.x, campCenter.z, IslandB.y);
            var campGo = new GameObject("Camp_B");
            campGo.transform.position = campCenter;
            Renderer flag = CampProps(campGo.transform, campCenter);
            var enemies = new List<EnemyBrain>
            {
                BuildEnemy(controller, swordsman, "Swordsman_1", campCenter + new Vector3(-4f, 0f, -3f), new Color(0.85f, 0.45f, 0.4f), campGo.transform),
                BuildEnemy(controller, swordsman, "Swordsman_2", campCenter + new Vector3(4f, 0f, -3f), new Color(0.85f, 0.45f, 0.4f), campGo.transform),
                BuildEnemy(controller, swordsman, "Swordsman_3", campCenter + new Vector3(0f, 0f, 4f), new Color(0.85f, 0.45f, 0.4f), campGo.transform),
                BuildEnemy(controller, archer, "Archer_1", campCenter + new Vector3(-7f, 0f, 7f), new Color(0.5f, 0.75f, 0.45f), campGo.transform),
                BuildEnemy(controller, archer, "Archer_2", campCenter + new Vector3(7f, 0f, 7f), new Color(0.5f, 0.75f, 0.45f), campGo.transform),
            };
            var camp = campGo.AddComponent<CampController>();
            camp.Configure(enemies, wind, flag);
            questLog.Configure(quest, camp);

            // ---- 植物（葉は Alpha Clipping の材質に差し替え）----
            Scatter(world.transform, groundA, 16f, IslandA.y, 21, 10f); // 始まりの場所の近くは、視界をふさがないよう空ける
            Scatter(world.transform, groundB, 45f, IslandB.y, 42);
            Scatter(world.transform, groundC, 15f, IslandC.y, 63);

            // ---- 敵の歩ける場所（始まったときに作る）----
            var nav = new GameObject("Navigation");
            var surface = nav.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = ~(1 << CharacterLayer);
            nav.AddComponent<NavMeshBootstrap>().Configure(surface);
            // 書き出した版では、模型の形を実行中に読めないため、ここ（編集のとき）で作って保存しておく。
            Physics.SyncTransforms();
            surface.BuildNavMesh();
            string navPath = "Assets/_Project/Scenes/Prototype_NavMesh.asset";
            AssetDatabase.DeleteAsset(navPath);
            AssetDatabase.CreateAsset(surface.navMeshData, navPath);
            var navSo = new SerializedObject(surface);
            navSo.FindProperty("m_NavMeshData").objectReferenceValue = surface.navMeshData;
            navSo.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = File.Exists(TerrainIslandBuilder.ScenePath)
                ? new[] { new EditorBuildSettingsScene(ScenePath, true), new EditorBuildSettingsScene(TerrainIslandBuilder.ScenePath, true) }
                : new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log($"[Prototype] 場面を保存：{ScenePath} / 島Aの地面 {groundA} / 島B {groundB} / 島C {groundC} / 陣地 {campCenter} / 風の道 {windStart}→{windEnd}");
        }

        // ================= 部品づくり =================

        internal static GameObject BuildPlayer(AnimatorController controller, PlayerMovementSettings settings, Vector3 position,
            out PlayerController pc, out PlayerInputReader input, out PlayerCombat combat, out HealthComponent health)
        {
            var root = new GameObject("Player");
            root.layer = CharacterLayer;
            root.transform.position = position + Vector3.up * 0.05f;
            var body = root.AddComponent<CharacterController>();
            body.height = 1.85f;
            body.radius = 0.35f;
            body.center = new Vector3(0f, 0.95f, 0f);
            body.stepOffset = 0.35f;
            body.slopeLimit = 50f;
            body.skinWidth = 0.04f;
            body.minMoveDistance = 0f;

            health = root.AddComponent<HealthComponent>();
            health.Configure(Team.Player, 100f);
            input = root.AddComponent<PlayerInputReader>();
            pc = root.AddComponent<PlayerController>();
            pc.Configure(settings, input, null);

            GameObject visual = Character(HeroPath, controller, root.transform, "Visual");
            var anim = root.AddComponent<CharacterAnimator>();
            anim.Configure(visual.GetComponent<Animator>());
            var driver = root.AddComponent<PlayerAnimationDriver>();
            driver.Configure(pc, anim);
            combat = root.AddComponent<PlayerCombat>();
            combat.Configure(pc, driver);

            AttachProp(visual, "hand_r", CharactersFolder + "/Prop_HeroSword_v1.fbx", new Color(0.85f, 0.9f, 1f));
            return root;
        }

        internal static GameObject BuildNpc(AnimatorController controller, Vector3 position, Vector3 lookAt)
        {
            var root = new GameObject("NPC_Elder");
            root.transform.position = position;
            Vector3 dir = lookAt - position;
            dir.y = 0f;
            root.transform.rotation = Quaternion.LookRotation(dir.normalized);
            var col = root.AddComponent<CapsuleCollider>();
            col.height = 1.8f;
            col.radius = 0.3f;
            col.center = new Vector3(0f, 0.9f, 0f);
            root.layer = CharacterLayer;
            GameObject visual = Character(File.Exists(NpcPath) ? NpcPath : CharacterPath, controller, root.transform, "Visual");
            Tint(visual, new Color(0.95f, 0.85f, 0.6f));
            root.AddComponent<NpcInteractable>();
            return root;
        }

        internal const string BossModelPath = "Assets/_Project/Models/Boss/Boss_SkyPirate_v1.fbx";
        internal const string BossCutlassPath = "Assets/_Project/Models/Boss/Prop_BossCutlass_v1.fbx";
        private static readonly System.Collections.Generic.Dictionary<string, string> BossHex = new System.Collections.Generic.Dictionary<string, string>
        {
            { "bone", "E4D8BC" }, { "boot", "2E2420" }, { "brow", "2A2228" }, { "cape", "B03A2A" }, { "coal", "33313A" }, { "coat", "4A1F28" }, { "darkiron", "5B5E66" },
            { "eyewhite", "E9E4DE" }, { "fur", "7A5A44" }, { "furdark", "3B2921" }, { "glint", "FFFFFF" }, { "gold", "C99B46" }, { "hair", "2E2A33" }, { "hairdark", "1E1B22" },
            { "horn", "D8CDB0" }, { "iris", "C9892A" }, { "irisdark", "7A4A12" }, { "irislight", "F0C060" }, { "lash", "1E1B22" }, { "leather", "5A3A24" }, { "mouthline", "5A2A2A" },
            { "noseline", "8A5A44" }, { "pants", "2F2E38" }, { "pupil", "140E0C" }, { "skin", "C08A68" }, { "iron", "8C9199" },
        };

        internal static EnemyBrain BuildEnemy(AnimatorController controller, EnemyDefinition def, string name, Vector3 position, Color tint, Transform parent, string modelOverride = null)
        {
            Vector3 ground = GroundAt(position.x, position.z, position.y);
            var root = new GameObject(name);
            root.layer = CharacterLayer;
            root.transform.SetParent(parent);
            root.transform.position = ground;
            root.transform.rotation = Quaternion.LookRotation(Vector3.left);
            var col = root.AddComponent<CapsuleCollider>();
            col.height = 1.85f;
            col.radius = 0.4f;
            col.center = new Vector3(0f, 0.92f, 0f);
            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.4f;
            agent.height = 1.85f;
            agent.acceleration = 20f;
            agent.angularSpeed = 540f;
            agent.enabled = false;
            var health = root.AddComponent<HealthComponent>();
            health.Configure(Team.Enemy, def.maxHealth);

            string modelPath = def.isRanged ? ArcherPath : SwordsmanPath;
            bool bossModel = modelOverride != null && File.Exists(modelOverride);
            if (bossModel)
            {
                modelPath = modelOverride;
                AnimeMainBuilder.SetupImporter(modelPath);
            }
            GameObject visual = Character(modelPath, controller, root.transform, "Visual");
            if (IsCustom(modelPath))
            {
                tint = Color.white; // 自前の色がある模型は、色をかけない（攻撃の予告の光だけ使う）
            }
            var anim = root.AddComponent<CharacterAnimator>();
            anim.Configure(visual.GetComponent<Animator>());
            var brain = root.AddComponent<EnemyBrain>();
            Renderer[] renderers = visual.GetComponentsInChildren<Renderer>();
            if (bossModel)
            {
                // 材質ごとの色をそのまま使う（まとめて色をかけない）。当たったときの色の点滅は無し。
                brain.Configure(def, anim, new Renderer[0], Color.white);
                AnimeLookSample2Builder.ApplyToonMaterials(renderers, null, BossHex, "_Boss");
                AttachProp(visual, "hand_r", BossCutlassPath, null);
                Renderer[] cut = visual.GetComponentsInChildren<Renderer>();
                foreach (Renderer r in cut)
                {
                    if (!r.transform.IsChildOf(FindDeep(visual.transform, "hand_r") ?? visual.transform)) continue;
                    Material[] ms = r.sharedMaterials;
                    for (int i = 0; i < ms.Length; i++) ms[i] = Lit("BossCutlass_" + (ms[i] != null ? ms[i].name.Split(' ')[0].Split('.')[0] : "iron"), CutlassColor(ms[i] != null ? ms[i].name : "iron"));
                    r.sharedMaterials = ms;
                }
                return brain;
            }
            brain.Configure(def, anim, renderers, tint);
            Tint(visual, tint);
            if (def.isRanged)
            {
                AttachProp(visual, "hand_l", CharactersFolder + "/Prop_Bow_v1.fbx", null);
            }
            else
            {
                AttachProp(visual, "hand_r", CharactersFolder + "/Prop_EnemySword_v1.fbx", new Color(0.5f, 0.45f, 0.4f));
            }
            return brain;
        }

        private static Color CutlassColor(string n)
        {
            n = n.Split(' ')[0].Split('.')[0];
            string hex = n == "darkiron" ? "5B5E66" : n == "gold" ? "C99B46" : n == "leather" ? "5A3A24" : n == "cape" ? "B03A2A" : "B9C0C8";
            ColorUtility.TryParseHtmlString("#" + hex, out Color c);
            return c;
        }

        /// <summary>人物の模型を置き、骨の向きから前向きを確かめて、+Z が前になるよう回す。</summary>
        internal static GameObject Character(string path, AnimatorController controller, Transform parent, string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            SetLayer(go, CharacterLayer);

            Transform foot = FindDeep(go.transform, "foot_r");
            Transform ball = FindDeep(go.transform, "ball_r");
            if (foot != null && ball != null)
            {
                Vector3 f = ball.position - foot.position;
                f.y = 0f;
                if (f.sqrMagnitude > 0.0001f)
                {
                    Vector3 localF = parent.InverseTransformDirection(f.normalized);
                    float angle = Mathf.Atan2(localF.x, localF.z) * Mathf.Rad2Deg;
                    float snapped = Mathf.Round(angle / 90f) * 90f;
                    go.transform.localRotation = Quaternion.Euler(0f, -snapped, 0f);
                }
            }

            var animator = go.GetComponent<Animator>();
            if (animator == null)
            {
                animator = go.AddComponent<Animator>();
            }
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                r.updateWhenOffscreen = false;
            }
            return go;
        }

        /// <summary>
        /// 持ち物を手に付ける。模型（にぎる所が原点・刃が +Z）があればそれを、無ければ仮の板（color が null なら付けない）。
        /// 向きは体の前向きに合わせてから手の子にする（骨の向きに頼らない）。
        /// </summary>
        internal static void AttachProp(GameObject visual, string bone, string propPath, Color? fallback)
        {
            var prefab = File.Exists(propPath) ? AssetDatabase.LoadAssetAtPath<GameObject>(propPath) : null;
            if (prefab == null)
            {
                if (fallback.HasValue && bone == "hand_r")
                {
                    AttachSword(visual, fallback.Value);
                }
                return;
            }
            Transform hand = FindDeep(visual.transform, bone);
            if (hand == null)
            {
                return;
            }
            var prop = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(prop, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            prop.name = "Prop_" + Path.GetFileNameWithoutExtension(propPath);
            Vector3 forward = visual.transform.forward;
            prop.transform.position = hand.position;
            // 剣：刃(+Z)を前へ。弓：上下(+Z)を上へ、弦(-Y)を体の側へ。
            prop.transform.rotation = bone == "hand_l" ? Quaternion.LookRotation(Vector3.up, forward) : Quaternion.LookRotation(forward, Vector3.up);
            prop.transform.SetParent(hand, true);
            foreach (Collider c in prop.GetComponentsInChildren<Collider>())
            {
                Object.DestroyImmediate(c);
            }
            SetLayer(prop, CharacterLayer);
        }

        private static void AttachSword(GameObject visual, Color color)
        {
            Transform hand = FindDeep(visual.transform, "hand_r");
            if (hand == null)
            {
                return;
            }
            var sword = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sword.name = "Sword_Placeholder";
            Object.DestroyImmediate(sword.GetComponent<Collider>());
            sword.GetComponent<MeshRenderer>().sharedMaterial = Lit("Sword_" + ColorUtility.ToHtmlStringRGB(color), color);
            // 刃は、体の前向きに向けて、手の位置に置いてから手の子にする（骨の向きに頼らない）。
            Vector3 forward = visual.transform.forward;
            sword.transform.position = hand.position + forward * 0.5f;
            sword.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
            sword.transform.localScale = new Vector3(0.05f, 0.08f, 0.95f);
            sword.transform.SetParent(hand, true);
            sword.layer = CharacterLayer;
        }

        /// <summary>遠景の島。なめらかな第2版があればそれを使い、遠く（900m以上）は軽い形（LOD1）だけにする。</summary>
        internal static void FarIsland(string baseName, Vector3 position, Transform parent)
        {
            string v2 = baseName + "_v2";
            if (AssetDatabase.LoadAssetAtPath<GameObject>($"{IslandsFolder}/{v2}.fbx") == null)
            {
                Island(baseName + "_v1", position, parent);
                return;
            }
            Island(v2, position, parent);
            Transform t = parent.Find(v2);
            if (t == null) return;
            var near = new System.Collections.Generic.List<Renderer>();
            var far = new System.Collections.Generic.List<Renderer>();
            foreach (MeshRenderer r in t.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.name.EndsWith("_LOD0")) near.Add(r);
                else if (r.name.EndsWith("_LOD1")) { far.Add(r); r.enabled = false; }
            }
            if (near.Count > 0 && far.Count > 0)
            {
                // 自動で付いた LODGroup は外す（DistanceDetail と二重になって、ある距離帯で何も描かれなくなるため）
                foreach (LODGroup lg in t.GetComponentsInChildren<LODGroup>(true))
                {
                    Object.DestroyImmediate(lg);
                }
                t.gameObject.AddComponent<SkyCrossing.World.DistanceDetail>().Configure(near.ToArray(), far.ToArray(), 900f);
            }
        }

        internal static void Island(string name, Vector3 position, Transform parent)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{IslandsFolder}/{name}.fbx");
            if (prefab == null)
            {
                Debug.LogWarning("[Prototype] 島が見つかりません：" + name);
                return;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.position = position;
            go.name = name;
            go.isStatic = true;
            foreach (Transform t in go.GetComponentsInChildren<Transform>())
            {
                t.gameObject.isStatic = true;
            }
            UseVisualAsCollision(go);
        }

        /// <summary>
        /// すり抜け対策（2026-12-28 の調べ）：島の当たり判定（_Col）は見た目より低く、岩や家に当たりが無かった。
        /// 当たり判定を「いちばん細かい見た目（LOD0）」と同じ形にし、家・旗などの部品にも当たりをつける。遠くの島も同じ。
        /// </summary>
        private static void UseVisualAsCollision(GameObject island)
        {
            foreach (MeshFilter mf in island.GetComponentsInChildren<MeshFilter>())
            {
                string n = mf.name;
                if (n.EndsWith("_Col"))
                {
                    foreach (Collider c in mf.GetComponents<Collider>())
                    {
                        Object.DestroyImmediate(c);
                    }
                    var r = mf.GetComponent<Renderer>();
                    if (r != null)
                    {
                        r.enabled = false;
                    }
                    continue;
                }
                if (n.Contains("_LOD") && !n.EndsWith("_LOD0"))
                {
                    continue;
                }
                if (mf.GetComponent<Collider>() == null && mf.sharedMesh != null)
                {
                    mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                }
            }
        }

        internal static Transform Lighthouse(string name, Vector3 ground, Quaternion facing, Transform parent)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent);
            root.transform.position = ground;
            var pillar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pillar.name = "Pillar";
            pillar.transform.SetParent(root.transform, false);
            pillar.transform.localPosition = new Vector3(0f, 2f, 0f);
            pillar.transform.localScale = new Vector3(1.2f, 2f, 1.2f);
            pillar.GetComponent<MeshRenderer>().sharedMaterial = Lit("Lighthouse", new Color(0.92f, 0.9f, 0.85f));
            var lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            lamp.name = "Lamp";
            Object.DestroyImmediate(lamp.GetComponent<Collider>());
            lamp.transform.SetParent(root.transform, false);
            lamp.transform.localPosition = new Vector3(0f, 4.5f, 0f);
            lamp.GetComponent<MeshRenderer>().sharedMaterial = Unlit("LighthouseLamp", new Color(1f, 0.92f, 0.6f));
            var spawn = new GameObject("SpawnPoint").transform;
            spawn.SetParent(root.transform, false);
            spawn.position = ground + facing * Vector3.forward * 2.5f + Vector3.up * 0.3f;
            spawn.rotation = facing;
            root.AddComponent<Checkpoint>().Configure(spawn, lamp.GetComponent<MeshRenderer>(), 6f);
            return spawn;
        }

        /// <summary>
        /// 上昇気流（設計案14）：渦の柱（らせんの帯がゆっくり回る）・上へ流れる粒・地面の光の輪・遠くから見える光の柱。
        /// 明かりは足さない・影は落とさない・材質は使い回す。粒と柱の出し入れは UpdraftFx が距離で行う。
        /// </summary>
        internal static Updraft UpdraftTower(string name, Vector3 basePos, float radius, float height, Transform parent)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent);
            root.transform.position = basePos;
            var updraft = root.AddComponent<Updraft>();
            updraft.Configure(radius, height);
            Material soft = Transparent("UpdraftSoft", new Color(0.65f, 0.95f, 1f, 0.16f));
            Material bright = Transparent("UpdraftBright", new Color(0.8f, 1f, 1f, 0.38f));
            Material beamMat = Transparent("UpdraftBeam", new Color(0.7f, 0.95f, 1f, 0.22f));

            // 渦の柱：らせんの帯を2本（1つのメッシュ）。ゆっくり回す
            var vortex = new GameObject("Vortex");
            vortex.transform.SetParent(root.transform, false);
            var mf = vortex.AddComponent<MeshFilter>();
            mf.sharedMesh = HelixMesh(radius * 0.92f, height, 2, 1.6f, 0.9f);
            var vr = vortex.AddComponent<MeshRenderer>();
            vr.sharedMaterial = soft;
            vr.shadowCastingMode = ShadowCastingMode.Off;
            vr.receiveShadows = false;
            vortex.AddComponent<Spin>().Configure(Vector3.up, 28f);
            var core = new GameObject("VortexCore");
            core.transform.SetParent(root.transform, false);
            core.AddComponent<MeshFilter>().sharedMesh = HelixMesh(radius * 0.5f, height, 1, 2.4f, 0.5f);
            var cr = core.AddComponent<MeshRenderer>();
            cr.sharedMaterial = bright;
            cr.shadowCastingMode = ShadowCastingMode.Off;
            cr.receiveShadows = false;
            core.AddComponent<Spin>().Configure(Vector3.up, -45f);
            vortex.transform.SetParent(root.transform, false);
            core.transform.SetParent(vortex.transform, false);   // 距離で、いっしょに出し入れする

            // 上へ流れる粒（最大 40 粒）
            var ps = new GameObject("Motes");
            ps.transform.SetParent(root.transform, false);
            ps.transform.localPosition = new Vector3(0f, 0.3f, 0f);
            ps.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var system = ps.AddComponent<ParticleSystem>();
            var main = system.main;
            main.loop = true;
            main.duration = 5f;
            main.startLifetime = Mathf.Min(height / 8f, 6f);
            main.startSpeed = 0f;
            main.startSize = 0.35f;
            main.startColor = new Color(0.85f, 1f, 1f, 0.9f);
            main.maxParticles = 40;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            var emission = system.emission;
            emission.rateOverTime = 40f / main.startLifetime.constant;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius * 0.85f;
            var vel = system.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.z = 8f;   // 上向き（粒の入れ物は -90 度回してあるので、ローカルの z が上）
            var pr = ps.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = bright;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            pr.receiveShadows = false;

            // 地面の光の輪（ゆっくり大きく・小さく）
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "GroundRing";
            Object.DestroyImmediate(ring.GetComponent<Collider>());
            ring.transform.SetParent(root.transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.15f, 0f);
            ring.transform.localScale = new Vector3(radius * 2f, 0.03f, radius * 2f);
            var rr = ring.GetComponent<MeshRenderer>();
            rr.sharedMaterial = bright;
            rr.shadowCastingMode = ShadowCastingMode.Off;
            rr.receiveShadows = false;

            // 遠くから見える光の柱（高さ＝上がる高さ＋20m）
            var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beam.name = "Beam";
            Object.DestroyImmediate(beam.GetComponent<Collider>());
            beam.transform.SetParent(root.transform, false);
            float bh = height + 20f;
            beam.transform.localPosition = new Vector3(0f, bh * 0.5f, 0f);
            beam.transform.localScale = new Vector3(1.6f, bh * 0.5f, 1.6f);
            var br = beam.GetComponent<MeshRenderer>();
            br.sharedMaterial = beamMat;
            br.shadowCastingMode = ShadowCastingMode.Off;
            br.receiveShadows = false;

            var fx = root.AddComponent<UpdraftFx>();
            fx.Configure(system, beam, vortex, ring.transform);
            return updraft;
        }

        /// <summary>らせんの帯を、1つのメッシュで作る（strands 本・巻き数 turns・帯の高さ band）。両面から見える。</summary>
        private static Mesh HelixMesh(float radius, float height, int strands, float turns, float band)
        {
            int segs = Mathf.Clamp(Mathf.RoundToInt(height / 2.5f), 12, 40);
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int s = 0; s < strands; s++)
            {
                float phase = s * Mathf.PI * 2f / strands;
                int baseIndex = verts.Count;
                for (int i = 0; i <= segs; i++)
                {
                    float t = i / (float)segs;
                    float a = phase + t * turns * Mathf.PI * 2f;
                    float y = t * height;
                    Vector3 p = new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius);
                    verts.Add(p);
                    verts.Add(p + Vector3.up * band);
                }
                for (int i = 0; i < segs; i++)
                {
                    int i0 = baseIndex + i * 2;
                    tris.AddRange(new[] { i0, i0 + 1, i0 + 2, i0 + 1, i0 + 3, i0 + 2 });
                    tris.AddRange(new[] { i0, i0 + 2, i0 + 1, i0 + 1, i0 + 2, i0 + 3 });
                }
            }
            var mesh = new Mesh { name = "UpdraftHelix" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
            return mesh;
        }

        private static void UpdraftZone(string name, Vector3 basePos, float radius, float height, Transform parent)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent);
            root.transform.position = basePos;
            root.AddComponent<Updraft>().Configure(radius, height);
            var column = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            column.name = "Visual";
            Object.DestroyImmediate(column.GetComponent<Collider>());
            column.transform.SetParent(root.transform, false);
            column.transform.localPosition = new Vector3(0f, height * 0.5f, 0f);
            column.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            var r = column.GetComponent<MeshRenderer>();
            r.sharedMaterial = Transparent("UpdraftColumn", new Color(0.7f, 0.95f, 1f, 0.18f));
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        internal static WindCurrent WindPath(string name, Vector3 start, Vector3 end, Transform parent)
        {
            Vector3 mid = Vector3.Lerp(start, end, 0.5f) + Vector3.up * 18f;
            return WindPath(name, new[] { start, mid, end }, parent);
        }

        /// <summary>通る点を並べて、風の道を作る。</summary>
        internal static WindCurrent WindPath(string name, Vector3[] points, Transform parent)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent);
            root.transform.position = Vector3.zero;
            var container = root.AddComponent<SplineContainer>();
            Spline spline = container.Spline;
            spline.Clear();
            foreach (Vector3 pt in points)
            {
                spline.Add(new BezierKnot((float3)pt));
            }
            spline.SetTangentMode(TangentMode.AutoSmooth);
            var wind = root.AddComponent<WindCurrent>();
            wind.Configure(true, 7f);

            // 見た目：道すじに沿った輪（動いているときだけ見える）
            var visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);
            float length = container.CalculateLength();
            int rings = Mathf.Max(6, Mathf.RoundToInt(length / 10f));
            Material ringMat = Transparent("WindRing", new Color(0.55f, 0.95f, 1f, 0.35f));
            for (int i = 0; i <= rings; i++)
            {
                float t = i / (float)rings;
                Vector3 p = (Vector3)container.EvaluatePosition(t);
                Vector3 tan = ((Vector3)container.EvaluateTangent(t)).normalized;
                var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                ring.name = "Ring" + i;
                Object.DestroyImmediate(ring.GetComponent<Collider>());
                ring.transform.SetParent(visual.transform, true);
                ring.transform.position = p;
                ring.transform.rotation = Quaternion.FromToRotation(Vector3.up, tan);
                ring.transform.localScale = new Vector3(i == 0 ? 10f : 5f, 0.05f, i == 0 ? 10f : 5f);
                var r = ring.GetComponent<MeshRenderer>();
                r.sharedMaterial = ringMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            var so = new SerializedObject(wind);
            so.FindProperty("visual").objectReferenceValue = visual;
            so.ApplyModifiedPropertiesWithoutUndo();
            return wind;
        }

        internal static Renderer CampProps(Transform parent, Vector3 center)
        {
            Material wood = Lit("CampWood", new Color(0.45f, 0.32f, 0.2f));
            void Box(string n, Vector3 offset, Vector3 scale, Material m)
            {
                var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                b.name = n;
                b.transform.SetParent(parent, true);
                b.transform.position = center + offset;
                b.transform.localScale = scale;
                b.GetComponent<MeshRenderer>().sharedMaterial = m;
                b.isStatic = true;
            }
            Box("Fence_W", new Vector3(-11f, 0.6f, 0f), new Vector3(0.4f, 1.2f, 10f), wood);
            Box("Fence_E", new Vector3(11f, 0.6f, 2f), new Vector3(0.4f, 1.2f, 8f), wood);
            Box("Crate_1", new Vector3(-2f, 0.5f, 9f), new Vector3(1f, 1f, 1f), wood);
            Box("Crate_2", new Vector3(2.5f, 0.5f, 9.5f), new Vector3(1.2f, 1f, 1.2f), wood);
            Box("Tent", new Vector3(0f, 1.2f, 11f), new Vector3(5f, 2.4f, 3f), Lit("CampTent", new Color(0.55f, 0.2f, 0.2f)));

            var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.name = "FlagPole";
            pole.transform.SetParent(parent, true);
            pole.transform.position = center + new Vector3(0f, 3f, 0f);
            pole.transform.localScale = new Vector3(0.15f, 3f, 0.15f);
            pole.GetComponent<MeshRenderer>().sharedMaterial = wood;
            var flag = GameObject.CreatePrimitive(PrimitiveType.Cube);
            flag.name = "Flag";
            Object.DestroyImmediate(flag.GetComponent<Collider>());
            flag.transform.SetParent(parent, true);
            flag.transform.position = center + new Vector3(0.9f, 5.3f, 0f);
            flag.transform.localScale = new Vector3(1.8f, 1.1f, 0.05f);
            flag.GetComponent<MeshRenderer>().sharedMaterial = Lit("CampFlag", Color.white);
            return flag.GetComponent<MeshRenderer>();
        }

        private static readonly string[] Plants =
        {
            "CommonTree_1", "CommonTree_2", "CommonTree_3", "Pine_1", "Pine_2", "TwistedTree_1",
            "Bush_Common", "Bush_Common_Flowers", "Fern_1", "Grass_Common_Tall", "Grass_Wispy_Short", "Flower_3_Group",
            "Rock_Medium_1", "Rock_Medium_2", "Plant_1",
        };

        private static void Scatter(Transform parent, Vector3 center, float radius, float islandY, int seed, float minDistance = 5f)
        {
            var root = new GameObject("Plants_" + seed);
            root.transform.SetParent(parent);
            var rng = new System.Random(seed);
            int placed = 0;
            for (int i = 0; i < 80 && placed < 22; i++)
            {
                float a = (float)(rng.NextDouble() * Mathf.PI * 2.0);
                float d = minDistance + (float)rng.NextDouble() * radius;
                Vector3 p = center + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                if (!Physics.Raycast(new Vector3(p.x, islandY + 200f, p.z), Vector3.down, out RaycastHit hit, 400f))
                {
                    continue;
                }
                if (hit.normal.y < 0.85f || Mathf.Abs(hit.point.y - center.y) > 6f)
                {
                    continue;
                }
                string name = Plants[rng.Next(Plants.Length)];
                bool isTree = name.Contains("Tree") || name.Contains("Pine");
                // 木は、人の通り道（中心から8m以内）には置かない
                if (isTree && d < 9f)
                {
                    continue;
                }
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Q}/NatureMegaKit/Models/{name}.fbx");
                if (prefab == null)
                {
                    continue;
                }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                go.transform.position = hit.point;
                go.transform.rotation = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
                float s = 0.8f + (float)rng.NextDouble() * 0.5f;
                go.transform.localScale = Vector3.one * s;
                foreach (Transform t in go.GetComponentsInChildren<Transform>())
                {
                    t.gameObject.isStatic = true;
                }
                foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>())
                {
                    r.sharedMaterials = r.sharedMaterials.Select(LeafSafe).ToArray();
                }
                if (name.StartsWith("Rock"))
                {
                    // 岩にも当たりをつける（前は無くて、すり抜けた）
                    foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>())
                    {
                        var mc = mf.gameObject.AddComponent<MeshCollider>();
                        mc.sharedMesh = mf.sharedMesh;
                        mc.convex = true;
                    }
                }
                if (isTree)
                {
                    var trunk = go.AddComponent<CapsuleCollider>();
                    trunk.radius = 0.35f;
                    trunk.height = 4f;
                    trunk.center = new Vector3(0f, 2f, 0f);
                }
                placed++;
            }
        }

        /// <summary>葉・草・花の材質を、Alpha Clipping（透ける所を切り抜く）の写しに差し替える。</summary>
        internal static Material LeafSafe(Material source)
        {
            if (source == null)
            {
                return null;
            }
            Texture tex = source.HasProperty("_BaseMap") ? source.GetTexture("_BaseMap") : source.mainTexture;
            string texName = tex != null ? tex.name : string.Empty;
            string key = source.name + "|" + texName;
            bool leafy = new[] { "Leaf", "Leaves", "Grass", "Flower", "Fern", "Plant", "Bush", "Clover" }
                .Any(w => texName.Contains(w) || source.name.Contains(w));
            if (!leafy)
            {
                return source;
            }
            if (MaterialCache.TryGetValue(key, out Material cached))
            {
                return cached;
            }
            string path = $"{GeneratedFolder}/Materials/{Sanitize(source.name)}_AlphaClip.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(source);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.CopyPropertiesFromMaterial(source);
                mat.shader = source.shader;
            }
            mat.SetFloat("_AlphaClip", 1f);
            mat.SetFloat("_Cutoff", 0.5f);
            mat.SetFloat("_Cull", 0f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.renderQueue = (int)RenderQueue.AlphaTest;
            mat.SetOverrideTag("RenderType", "TransparentCutout");
            mat.doubleSidedGI = true;
            EditorUtility.SetDirty(mat);
            MaterialCache[key] = mat;
            return mat;
        }

        // ================= 動き =================

        internal static AnimatorController BuildAnimatorController()
        {
            string controllerPath = GeneratedFolder + "/Animations/Character_Prototype.controller";
            AssetDatabase.DeleteAsset(controllerPath);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState first = null;
            foreach (var (fbx, clipName, loop) in Clips)
            {
                AnimationClip clip = CopyClip(fbx, clipName, loop);
                if (clip == null)
                {
                    Debug.LogWarning($"[Prototype] 動きが見つかりません：{clipName}");
                    continue;
                }
                AnimatorState state = sm.AddState(clipName);
                state.motion = clip;
                state.writeDefaultValues = true;
                if (first == null || clipName == "Idle_Loop")
                {
                    first = state;
                }
            }
            if (first != null)
            {
                sm.defaultState = first;
            }
            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static AnimationClip CopyClip(string fbx, string clipName, bool loop)
        {
            AnimationClip src = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>()
                .FirstOrDefault(c => c.name == "Armature|" + clipName || c.name == clipName);
            if (src == null)
            {
                return null;
            }
            string path = $"{GeneratedFolder}/Animations/{clipName}.anim";
            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (existing != null)
            {
                return existing;
            }
            var copy = Object.Instantiate(src);
            copy.name = clipName;
            AnimationClipSettings s = AnimationUtility.GetAnimationClipSettings(copy);
            s.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(copy, s);
            AssetDatabase.CreateAsset(copy, path);
            return copy;
        }

        // ================= 小さな道具 =================

        internal static Vector3 GroundAt(float x, float z, float islandY)
        {
            if (Physics.Raycast(new Vector3(x, islandY + 300f, z), Vector3.down, out RaycastHit hit, 600f, ~(1 << CharacterLayer), QueryTriggerInteraction.Ignore))
            {
                return hit.point;
            }
            Debug.LogWarning($"[Prototype] 地面が見つかりません：{x},{z}");
            return new Vector3(x, islandY, z);
        }

        /// <summary>島の中心から、ある向きに進んで、最後に地面があった所（島の端）を返す。</summary>
        private static Vector3 EdgeTowards(Vector3 islandCenter, Vector3 dir, float islandY)
        {
            Vector3 last = GroundAt(islandCenter.x, islandCenter.z, islandY);
            for (float d = 2f; d < 120f; d += 1f)
            {
                Vector3 p = islandCenter + dir * d;
                if (!Physics.Raycast(new Vector3(p.x, islandY + 300f, p.z), Vector3.down, out RaycastHit hit, 600f, ~(1 << CharacterLayer), QueryTriggerInteraction.Ignore)
                    || hit.point.y < islandY - 15f)
                {
                    break;
                }
                last = hit.point;
            }
            return last;
        }

        internal static DialogueData Dialogue(string file, string speaker, string[] lines)
        {
            return LoadOrCreate<DialogueData>($"{DataFolder}/{file}.asset", d =>
            {
                d.speaker = speaker;
                d.lines = lines;
            });
        }

        internal static T LoadOrCreate<T>(string path, System.Action<T> init) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
            {
                return asset;
            }
            if (File.Exists(path))
            {
                // この道具が前に作った、読めなくなったデータ（型のファイル名が違っていた時のもの）だけを作り直す。
                AssetDatabase.DeleteAsset(path);
            }
            asset = ScriptableObject.CreateInstance<T>();
            init(asset);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        internal static Material SaveMaterial(string name, Shader shader, System.Action<Material> setup)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            setup(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        internal static Material Lit(string name, Color color) =>
            SaveMaterial(name, Shader.Find("Universal Render Pipeline/Lit"), m =>
            {
                m.SetColor("_BaseColor", color);
                m.SetFloat("_Smoothness", 0.2f);
            });

        internal static Material Unlit(string name, Color color) =>
            SaveMaterial(name, Shader.Find("Universal Render Pipeline/Unlit"), m => m.SetColor("_BaseColor", color));

        private static Material Transparent(string name, Color color) =>
            SaveMaterial(name, Shader.Find("Universal Render Pipeline/Unlit"), m =>
            {
                m.SetColor("_BaseColor", color);
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.SetFloat("_Cull", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetOverrideTag("RenderType", "Transparent");
                m.renderQueue = (int)RenderQueue.Transparent;
            });

        private static void Tint(GameObject go, Color color)
        {
            var block = new MaterialPropertyBlock();
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
            {
                if (r.name.StartsWith("Sword"))
                {
                    continue;
                }
                r.GetPropertyBlock(block);
                block.SetColor("_BaseColor", color);
                r.SetPropertyBlock(block);
            }
        }

        private static Transform FindDeep(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name)
                {
                    return t;
                }
            }
            return null;
        }

        private static void SetLayer(GameObject go, int layer)
        {
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = layer;
            }
        }

        private static string Sanitize(string s) => string.Concat(s.Select(c => Path.GetInvalidFileNameChars().Contains(c) || c == '|' ? '_' : c));

        internal static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        /// <summary>8番の層を「Character」にする（敵の歩ける場所を作るとき、人物を除くため）。</summary>
        internal static void EnsureCharacterLayer()
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            SerializedProperty layers = tagManager.FindProperty("layers");
            SerializedProperty slot = layers.GetArrayElementAtIndex(CharacterLayer);
            if (slot.stringValue != "Character")
            {
                if (!string.IsNullOrEmpty(slot.stringValue))
                {
                    Debug.LogWarning($"[Prototype] 層 {CharacterLayer} は「{slot.stringValue}」として使われています。上書きしません。");
                    return;
                }
                slot.stringValue = "Character";
                tagManager.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
