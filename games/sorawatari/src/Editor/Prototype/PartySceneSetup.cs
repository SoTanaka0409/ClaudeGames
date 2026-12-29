using System.Collections.Generic;
using SkyCrossing.Data;
using SkyCrossing.Party;
using SkyCrossing.Player;
using SkyCrossing.World;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace SkyCrossing.EditorTools
{
    /// <summary>
    /// 本番の場面の主人公に「仲間の部品」（PartyMember・BuildApplier）を付ける（設計図 第9版 P2）。
    /// 主人公は剣士・短い剣・風の刃・ためる攻撃で始まる。
    /// </summary>
    public static class PartySceneSetup
    {
        public static PartyDatabase Database()
        {
            var db = AssetDatabase.LoadAssetAtPath<PartyDatabase>(PartyDataBuilder.DatabasePath);
            if (db == null)
            {
                PartyDataBuilder.Build();
                db = AssetDatabase.LoadAssetAtPath<PartyDatabase>(PartyDataBuilder.DatabasePath);
            }
            return db;
        }

        public static MemberBuild DefaultBuild(PartyDatabase db, string memberId, string jobId)
        {
            JobDefinition job = db.Job(jobId);
            return new MemberBuild
            {
                memberId = memberId,
                jobId = jobId,
                weaponId = job.defaultWeapon != null ? job.defaultWeapon.id : null,
                skillIds = new[] { job.defaultSkills[0] != null ? job.defaultSkills[0].id : null, job.defaultSkills[1] != null ? job.defaultSkills[1].id : null },
            };
        }

        // Healer_v1 は立つだけで上着から脚が突き抜けたため v2（game-3dmodel）。v1 の FBX も残す。
        public const string HealerPath = PrototypeSceneBuilder.CharactersFolder + "/Healer_v2_Anime.fbx";

        /// <summary>
        /// 3人の仲間を置く（設計図 第9版 P3）。主人公を写して、見た目・役職だけを替える
        /// （当たり・動き・壁や地形のすり抜け防止は、主人公と同じ部品のまま）。
        /// 仲間1：女の子 v2（魔法使い）、仲間2：Healer_v1（ヒーラー）。
        /// </summary>
        public static void SetupParty(PlayerController pc, string materialFolder)
        {
            SetupHero(pc);
            PartyDatabase db = Database();
            AnimeMainBuilder.SetupImporter(HealerPath);
            AssetDatabase.ImportAsset(HealerPath);
            var sharedController = (AnimatorController)pc.transform.Find("Visual").GetComponent<Animator>().runtimeAnimatorController;
            ExtraAnimations.Install(sharedController);

            foreach (string n in new[] { "Companion_mage", "Companion_healer" })
            {
                GameObject old = GameObject.Find(n);
                if (old != null)
                {
                    Object.DestroyImmediate(old);
                }
            }

            var members = new List<PartyMember> { pc.GetComponent<PartyMember>() };
            var brainHero = pc.GetComponent<CompanionBrain>() ?? pc.gameObject.AddComponent<CompanionBrain>();
            brainHero.Configure(0);

            (string id, string name, string job, string model, float side)[] plan =
            {
                ("mage", "風見の見習い", "mage", AnimeMainBuilder.GirlPath, 2.7f),
                ("healer", "旅の癒し手", "healer", HealerPath, -2.7f),
            };
            for (int i = 0; i < plan.Length; i++)
            {
                var p = plan[i];
                GameObject clone = Object.Instantiate(pc.gameObject, pc.transform.parent);
                clone.name = "Companion_" + p.id;
                Vector3 pos = pc.transform.position - pc.transform.forward * 3.2f + pc.transform.right * p.side;
                clone.transform.SetPositionAndRotation(GroundAt(pos, pc.transform.position.y), pc.transform.rotation);

                Transform oldVisual = clone.transform.Find("Visual");
                var controller = (UnityEditor.Animations.AnimatorController)oldVisual.GetComponent<Animator>().runtimeAnimatorController;
                Object.DestroyImmediate(oldVisual.gameObject);
                GameObject visual = PrototypeSceneBuilder.Character(p.model, controller, clone.transform, "Visual");
                AnimeLookSample2Builder.ApplyToonMaterials(visual.GetComponentsInChildren<Renderer>(), materialFolder);
                clone.GetComponent<CharacterAnimator>().Configure(visual.GetComponent<Animator>());
                visual.AddComponent<SpringBones>();

                clone.GetComponent<PartyMember>().Configure(p.id, p.name);
                clone.GetComponent<BuildApplier>().Configure(db, DefaultBuild(db, p.id, p.job));
                clone.GetComponent<CompanionBrain>().Configure(i + 1);
                members.Add(clone.GetComponent<PartyMember>());
            }

            GameObject systems = Object.FindFirstObjectByType<SkyCrossing.World.RespawnService>().gameObject;
            var manager = systems.GetComponent<PartyManager>() ?? systems.AddComponent<PartyManager>();
            manager.Configure(members, Object.FindFirstObjectByType<OrbitCamera>(), Object.FindFirstObjectByType<SkyCrossing.UI.PrototypeHud>(),
                Object.FindFirstObjectByType<SkyCrossing.Dialogue.DialogueRunner>());
            if (systems.GetComponent<SkyCrossing.UI.TitleScreen>() == null)
            {
                systems.AddComponent<SkyCrossing.UI.TitleScreen>();
            }
            if (systems.GetComponent<SkyCrossing.UI.EquipmentScreen>() == null)
            {
                systems.AddComponent<SkyCrossing.UI.EquipmentScreen>();
            }
            if (systems.GetComponent<PartyHud>() == null)
            {
                systems.AddComponent<PartyHud>();
            }
            // 迷わない工夫（A-3）：画面の上のコンパスの帯と、G キーの光の道案内
            if (systems.GetComponent<SkyCrossing.UI.CompassBar>() == null)
            {
                systems.AddComponent<SkyCrossing.UI.CompassBar>();
            }
            if (systems.GetComponent<SkyCrossing.UI.GuideTrail>() == null)
            {
                systems.AddComponent<SkyCrossing.UI.GuideTrail>();
            }
            if (systems.GetComponent<SkyCrossing.UI.DamageNumbers>() == null)
            {
                systems.AddComponent<SkyCrossing.UI.DamageNumbers>();
            }
            if (systems.GetComponent<SkyCrossing.UI.PauseScreen>() == null)
            {
                systems.AddComponent<SkyCrossing.UI.PauseScreen>();
            }
            if (systems.GetComponent<SkyCrossing.UI.ObjectiveBeacon>() == null)
            {
                systems.AddComponent<SkyCrossing.UI.ObjectiveBeacon>();
            }
            if (systems.GetComponent<SkyCrossing.UI.MiniMap>() == null)
            {
                systems.AddComponent<SkyCrossing.UI.MiniMap>();
            }
            SetupTown();
            SetupCampAndStorm(pc);
            Transform practiceRoot = SetupPractice(pc);
            SetupRoadAndForest(pc);
            SetupObjectives(systems, practiceRoot);
            SetupUpdrafts(practiceRoot);
            EditorUtility.SetDirty(systems);
            Debug.Log($"[Party] 仲間 {members.Count} 人を置いた（{string.Join(" / ", members.ConvertAll(m => m.name))}）");
        }

        /// <summary>
        /// 上昇気流7か所（設計案14）。目印の位置と地形の高さから場所を決め、家や柵と重ならないようにずらす。
        /// 敵の近く（25m 以内）には置かない。7つ目（嵐の島の下）は、陣地を落としたあとに動く。
        /// </summary>
        private static void SetupUpdrafts(Transform practiceRoot)
        {
            GameObject old = GameObject.Find("Updrafts");
            if (old != null) Object.DestroyImmediate(old);
            Terrain terrain = Object.FindFirstObjectByType<Terrain>();
            if (terrain == null) return;
            float TY(float x, float z) => terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y;
            var root = new GameObject("Updrafts");
            var enemies = Object.FindObjectsByType<SkyCrossing.Enemies.EnemyBrain>(FindObjectsInactive.Include);
            Physics.SyncTransforms();

            bool Free(Vector3 p, float enemyDistance = 25f)
            {
                foreach (var e in enemies)
                {
                    Vector3 d = e.transform.position - p;
                    d.y = 0f;
                    if (d.sqrMagnitude < enemyDistance * enemyDistance) return false;
                }
                foreach (Collider c in Physics.OverlapSphere(p + Vector3.up * 4f, 8f, ~(1 << GameData.CharacterLayer), QueryTriggerInteraction.Ignore))
                {
                    if (c is TerrainCollider) continue;
                    return false;
                }
                return true;
            }
            Vector3 Spot(Vector3 want, float enemyDistance = 25f, System.Func<Vector3, bool> extra = null)
            {
                for (int ring = 0; ring <= 8; ring++)
                {
                    int dirs = ring == 0 ? 1 : 12;
                    for (int k = 0; k < dirs; k++)
                    {
                        float a = k * Mathf.PI * 2f / dirs;
                        Vector3 p = want + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (ring * 5f);
                        p.y = TY(p.x, p.z);
                        if (Free(p, enemyDistance) && (extra == null || extra(p))) return p;
                    }
                }
                want.y = TY(want.x, want.z);
                return want;
            }

            Vector3 c0 = Vector3.zero;
            var cp = Object.FindFirstObjectByType<SkyCrossing.World.Checkpoint>();
            if (cp != null) c0 = cp.transform.position;
            Vector3 forest = new Vector3(-20f, 0f, 200f);
            Vector3 toTown = new Vector3(c0.x - forest.x, 0f, c0.z - forest.z).normalized;
            GameObject campGo = GameObject.Find("Camp_East");
            GameObject stormGo = GameObject.Find("StormIsland");

            // 最高点の丘：地形を 20m おきに調べる（島の風の帯の内側だけ）
            Vector3 hill = c0;
            float hillY = float.MinValue;
            Vector3 tp = terrain.transform.position;
            Vector3 ts = terrain.terrainData.size;
            for (float x = tp.x; x < tp.x + ts.x; x += 20f)
            {
                for (float z = tp.z; z < tp.z + ts.z; z += 20f)
                {
                    var flat = new Vector2(x, z);
                    if (flat.magnitude > SkyCrossing.World.IslandBoundary.SoftRadius(flat) - 40f) continue;
                    float y = TY(x, z);
                    if (y > hillY) { hillY = y; hill = new Vector3(x, y, z); }
                }
            }
            Vector2 westDir = new Vector2(-1f, 0.2f).normalized;
            Vector3 view = new Vector3(westDir.x, 0f, westDir.y) * (SkyCrossing.World.IslandBoundary.SoftRadius(westDir) - 30f);

            (string name, Vector3 want, float height)[] plan =
            {
                ("Updraft_1_Town", c0 + new Vector3(24f, 0f, 26f), 30f),
                ("Updraft_2_Practice", practiceRoot.position + new Vector3(45f, 0f, 0f), 25f),
                ("Updraft_3_Forest", forest + toTown * 30f, 35f),
                ("Updraft_4_Hill", hill, 40f),
                ("Updraft_5_Camp", (campGo != null ? campGo.transform.position : c0) + new Vector3(-40f, 0f, 0f), 30f),
                ("Updraft_6_Viewpoint", view, 30f),
            };
            var made = new List<string>();
            foreach (var u in plan)
            {
                Vector3 p = Spot(u.want);
                PrototypeSceneBuilder.UpdraftTower(u.name, p, 6f, u.height, root.transform);
                made.Add($"{u.name}@{p.x:0},{p.y:0},{p.z:0}");
            }

            // 7つ目：嵐の島の真下の外側（陣地を落としたあとに動く）。上面＋15m まで届く
            if (stormGo != null)
            {
                float ext = 30f;
                foreach (Collider sc in stormGo.GetComponentsInChildren<Collider>())
                {
                    if (sc is MeshCollider || sc is BoxCollider)
                    {
                        Bounds bb = sc.bounds;
                        ext = Mathf.Max(ext, Mathf.Max(Mathf.Abs(bb.max.x - stormGo.transform.position.x), Mathf.Abs(bb.min.x - stormGo.transform.position.x), Mathf.Abs(bb.max.z - stormGo.transform.position.z), Mathf.Abs(bb.min.z - stormGo.transform.position.z)));
                    }
                }
                Vector3 sp = stormGo.transform.position;
                Vector3 outDir = (campGo != null ? campGo.transform.position : sp + Vector3.back) - sp;
                outDir.y = 0f;
                outDir = outDir.sqrMagnitude > 0.01f ? outDir.normalized : Vector3.back;
                Vector3 want = sp + outDir * (ext * 1.15f + 10f);
                // 陣地の道具と重ならない所へ（敵からは 8m 以上・島の真下は避ける）
                want = Spot(want, 8f, q => new Vector2(q.x - sp.x, q.z - sp.z).magnitude >= ext + 8f);
                want.y = TY(want.x, want.z);
                float top = sp.y + 15f;
                Updraft storm = PrototypeSceneBuilder.UpdraftTower("Updraft_7_ToStorm", want, 6f, top - want.y, root.transform);
                made.Add($"Updraft_7_ToStorm@{want.x:0},{want.y:0},{want.z:0}（高さ {top - want.y:0}m）");
                if (campGo != null)
                {
                    var cc = campGo.GetComponent<SkyCrossing.Enemies.CampController>();
                    if (cc != null)
                    {
                        cc.SetUnlockUpdraft(storm);
                        EditorUtility.SetDirty(cc);
                    }
                }
            }
            Debug.Log("[Party] 上昇気流 " + made.Count + " か所：" + string.Join(" / ", made));
        }

        public static readonly Vector2 PracticeField = new Vector2(0f, -245f);
        private const string PracticeNavPath = "Assets/_Project/Scenes/StartIsland_Practice_NavMesh.asset";

        /// <summary>
        /// 村の北の「稽古の原っぱ」：剣兵2・弓兵1（仲間と一緒に戦う手ざわりの確認用。G2 の陣地ができたら移す）。
        /// 敵の歩ける場所は、この原っぱのまわり（100m 四方）だけ作って保存する（島全体だと重いため）。
        /// </summary>
        private static Transform SetupPractice(PlayerController pc)
        {
            GameObject old = GameObject.Find("PracticeField");
            if (old != null)
            {
                Object.DestroyImmediate(old);
            }
            var root = new GameObject("PracticeField");
            float y = pc.transform.position.y;
            Vector3 center = GroundAt(new Vector3(PracticeField.x, y, PracticeField.y), y);
            root.transform.position = center;

            var controller = (AnimatorController)pc.transform.Find("Visual").GetComponent<Animator>().runtimeAnimatorController;
            var sword = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(PrototypeSceneBuilder.DataFolder + "/Enemy_Swordsman.asset");
            var archer = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(PrototypeSceneBuilder.DataFolder + "/Enemy_Archer.asset");
            if (sword != null)
            {
                PrototypeSceneBuilder.BuildEnemy(controller, sword, "Practice_Swordsman_1", GroundAt(center + new Vector3(-4f, 0f, 6f), y + 5f), new Color(0.75f, 0.45f, 0.4f), root.transform);
                PrototypeSceneBuilder.BuildEnemy(controller, sword, "Practice_Swordsman_2", GroundAt(center + new Vector3(4f, 0f, 6f), y + 5f), new Color(0.75f, 0.45f, 0.4f), root.transform);
            }
            if (archer != null)
            {
                PrototypeSceneBuilder.BuildEnemy(controller, archer, "Practice_Archer", GroundAt(center + new Vector3(-6f, 0f, 16f), y + 5f), new Color(0.5f, 0.55f, 0.75f), root.transform);
                PrototypeSceneBuilder.BuildEnemy(controller, archer, "Practice_Archer_2", GroundAt(center + new Vector3(6f, 0f, 18f), y + 5f), new Color(0.5f, 0.55f, 0.75f), root.transform);
            }

            var nav = new GameObject("PracticeNavigation");
            nav.transform.SetParent(root.transform);
            nav.transform.position = center;
            var surface = nav.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Volume;
            surface.size = new Vector3(100f, 40f, 100f);
            surface.center = Vector3.zero;
            surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = ~(1 << GameData.CharacterLayer);
            nav.AddComponent<NavMeshBootstrap>().Configure(surface);
            Physics.SyncTransforms();
            surface.BuildNavMesh();
            AssetDatabase.DeleteAsset(PracticeNavPath);
            AssetDatabase.CreateAsset(surface.navMeshData, PracticeNavPath);
            var navSo = new SerializedObject(surface);
            navSo.FindProperty("m_NavMeshData").objectReferenceValue = surface.navMeshData;
            navSo.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log($"[Party] 稽古の原っぱ：{center} / 敵 {root.GetComponentsInChildren<SkyCrossing.Enemies.EnemyBrain>().Length}");
            return root.transform;
        }

        /// <summary>
        /// 今の目的の掲示板（A-3）。依頼の表（P5）ができるまでの、つなぎの3段：
        /// 稽古の原っぱの敵を倒す → 北の森へ行く → 村の灯台へもどる。そのあとは自由に探検。
        /// </summary>
        private static void SetupObjectives(GameObject systems, Transform practiceRoot)
        {
            var board = systems.GetComponent<SkyCrossing.World.ObjectiveBoard>() ?? systems.AddComponent<SkyCrossing.World.ObjectiveBoard>();
            Terrain terrain = Object.FindFirstObjectByType<Terrain>();
            var forest = new Vector3(-20f, 0f, 200f);
            forest.y = terrain != null ? terrain.SampleHeight(forest) + terrain.transform.position.y : 56f;
            Vector3 campPos = GameObject.Find("Camp_East") != null ? GameObject.Find("Camp_East").transform.position : forest;
            Vector3 stormPos = GameObject.Find("StormIsland") != null ? GameObject.Find("StormIsland").transform.position : forest;
            Vector3 lighthouse = Vector3.zero;
            var cp = Object.FindFirstObjectByType<SkyCrossing.World.Checkpoint>();
            if (cp != null)
            {
                lighthouse = cp.transform.position;
            }
            // クエストの表（P5）：1つずつ「段階の並び」で書く。ここから今の目的が出る。
            const string folder = "Assets/_Project/Data/Quests";
            System.IO.Directory.CreateDirectory(folder);
            var talk = AssetDatabase.LoadAssetAtPath<SkyCrossing.Data.DialogueData>(folder + "/Dialogue_PracticeDone.asset");
            if (talk == null)
            {
                talk = ScriptableObject.CreateInstance<SkyCrossing.Data.DialogueData>();
                talk.speaker = "見張り番の見習い";
                talk.lines = new[] { "おつかれさま！ 3人で戦うと、ずいぶん楽だね。", "北の森にも、気になる気配があるんだ。ようすを見に行こう。" };
                AssetDatabase.CreateAsset(talk, folder + "/Dialogue_PracticeDone.asset");
            }
            var table = AssetDatabase.LoadAssetAtPath<SkyCrossing.Data.QuestTable>(folder + "/QuestTable_Prototype.asset");
            if (table == null)
            {
                table = ScriptableObject.CreateInstance<SkyCrossing.Data.QuestTable>();
                AssetDatabase.CreateAsset(table, folder + "/QuestTable_Prototype.asset");
            }
            table.quests = new List<SkyCrossing.Data.QuestEntry>
            {
                new SkyCrossing.Data.QuestEntry
                {
                    id = "main_prologue", title = "はじまりの島を知る", isMain = true,
                    steps = new List<SkyCrossing.Data.QuestStepData>
                    {
                        new SkyCrossing.Data.QuestStepData { text = "北の稽古の原っぱで、敵4体と戦ってみよう", label = "稽古の原っぱ", position = practiceRoot.position, radius = 10f, enemyRootName = "PracticeField", dialogueOnDone = talk, flagOnDone = "practice_done" },
                        new SkyCrossing.Data.QuestStepData { text = "北の森の敵を倒そう（大弓兵に注意）", label = "北の森", position = forest, radius = 30f, enemyRootName = "NorthForest", flagOnDone = "forest_reached" },
                        new SkyCrossing.Data.QuestStepData { text = "東の空賊の陣地を落とそう（敵をぜんぶ倒す）", label = "空賊の陣地", position = campPos, radius = 20f, enemyRootName = "Camp_East", flagOnDone = "camp_liberated" },
                        new SkyCrossing.Data.QuestStepData { text = "風の道に乗って、嵐の島の空賊の頭を倒そう", label = "嵐の島", position = stormPos, radius = 25f, enemyRootName = "StormIsland", flagOnDone = "boss_defeated" },
                        new SkyCrossing.Data.QuestStepData { text = "村の灯台にもどろう", label = "灯台", position = lighthouse, radius = 12f, flagOnDone = "prologue_done" },
                        new SkyCrossing.Data.QuestStepData { text = "島を自由にたんけんしよう", label = "", noTarget = true },
                    },
                },
                new SkyCrossing.Data.QuestEntry
                {
                    id = "side_traveler_load", title = "寄り道：落とし物の荷", isMain = false,
                    steps = new List<SkyCrossing.Data.QuestStepData>
                    {
                        new SkyCrossing.Data.QuestStepData { text = "道ばたの旅人の荷物を探そう", label = "荷物", position = forest, radius = 15f, flagOnDone = "side_load_found" },
                        new SkyCrossing.Data.QuestStepData { text = "荷物を旅人にとどけよう", label = "旅人", position = lighthouse, radius = 10f },
                    },
                },
            };
            EditorUtility.SetDirty(table);
            AssetDatabase.SaveAssets();
            board.Configure(table);
        }

        /// <summary>
        /// 町（G1）：灯台のまわりに、家5軒・井戸・町の人3人。島の見た目を作り込むのは G5 より後。ここは「歩ける町」の最小の形。
        /// 町の人：村の長（依頼のきっかけ）、整備士（装備の話）、見張りの子（稽古場の話）。
        /// </summary>
        private static void SetupTown()
        {
            GameObject old = GameObject.Find("Town");
            if (old != null)
            {
                Object.DestroyImmediate(old);
            }
            var lighthouse = Object.FindFirstObjectByType<SkyCrossing.World.Checkpoint>();
            if (lighthouse == null)
            {
                return;
            }
            var root = new GameObject("Town");
            Vector3 c = lighthouse.transform.position;
            root.transform.position = c;
            float y = c.y;
            Quaternion Face(Vector3 from, Vector3 to) { Vector3 d = to - from; d.y = 0f; return Quaternion.LookRotation(d.sqrMagnitude > 0.01f ? d : Vector3.forward); }
            Vector3 P(float x, float z) => GroundAt(c + new Vector3(x, 0f, z), y + 6f);
            Vector3 plaza = c;
            // 広場（灯台のまわり）と大通り（南北）。家は大通りの両側に、扉を通りへ向けて並べる
            (string file, float x, float z, string roof)[] houses =
            {
                ("House_M_v1", -17f, 14f, "4C8DB8"), ("House_S_v1", -16f, -3f, "C0604A"), ("House_2F_v1", 17f, 15f, "C0604A"),
                ("House_S_v1", 16f, -2f, "4C8DB8"), ("House_M_v1", 18f, -18f, "5E9A6A"), ("House_S_v1", -18f, -20f, "E0A64B"),
            };
            foreach (var h in houses)
            {
                Vector3 p = P(h.x, h.z);
                TownBuilder.Place(h.file, p, Face(p, new Vector3(c.x, p.y, p.z)), root.transform, h.roof);
            }
            Vector3 wp = P(7f, 7f);
            TownBuilder.Place("Well_v1", wp, Quaternion.identity, root.transform);
            Vector3 wsp = P(-6f, -16f);
            TownBuilder.Place("Workshop_v1", wsp, Face(wsp, plaza), root.transform);
            Vector3 wmp = P(30f, 4f);
            GameObject windmill = TownBuilder.Place("Windmill_v1", wmp, Face(wmp, plaza), root.transform);
            Transform sails = windmill != null ? windmill.transform.Find("Sails") : null;
            if (sails == null && windmill != null)
            {
                foreach (Transform t in windmill.GetComponentsInChildren<Transform>()) if (t.name.StartsWith("Sails") && !t.name.Contains("LOD")) sails = t;
            }
            if (sails != null) sails.gameObject.AddComponent<SkyCrossing.World.Spin>().Configure(Vector3.forward, 20f);

            // 灯台：仮の柱と球を、模型に入れ替える（灯りの色の切り替えは、模型の Lamp につなぎ直す）
            Transform lhRoot = lighthouse.transform;
            foreach (string n in new[] { "Pillar", "Lamp" })
            {
                Transform old2 = lhRoot.Find(n);
                if (old2 != null) Object.DestroyImmediate(old2.gameObject);
            }
            GameObject lhModel = TownBuilder.Place("Lighthouse_v1", lhRoot.position, lhRoot.rotation, lhRoot);
            if (lhModel != null)
            {
                Transform lampT = lhModel.transform.Find("Lamp");
                var lampR = lampT != null ? lampT.GetComponent<Renderer>() : null;
                var so = new SerializedObject(lighthouse);
                so.FindProperty("lamp").objectReferenceValue = lampR;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            Vector3 gp = P(0f, 40f);
            TownBuilder.Place("TownGate_v1", gp, Quaternion.Euler(0f, 180f, 0f), root.transform);
            Vector3 sp = P(4f, 34f);
            TownBuilder.Place("Signpost_v1", sp, Face(sp, plaza), root.transform);
            // 街灯（広場のまわり）とベンチ
            foreach (var l in new[] { new Vector2(-6f, 6f), new Vector2(6f, -6f), new Vector2(-6f, -6f), new Vector2(0f, 22f) })
            {
                TownBuilder.Place("StreetLamp_v1", P(l.x, l.y), Quaternion.identity, root.transform);
            }
            Vector3 bp = P(-8f, 3f);
            TownBuilder.Place("Bench_v1", bp, Face(bp, plaza), root.transform);
            // 柵（町の東西のはしを2mずつ）
            for (int i = 0; i < 9; i++)
            {
                TownBuilder.Place("Fence_v1", P(-26f, 30f - i * 2f), Quaternion.Euler(0f, 90f, 0f), root.transform);
                TownBuilder.Place("Fence_v1", P(26f, 30f - i * 2f), Quaternion.Euler(0f, 90f, 0f), root.transform);
            }
            // 作業小屋のまわりの小物
            Vector3 cr = P(-1f, -14f);
            TownBuilder.Place("Crate_v1", cr, Quaternion.Euler(0f, 20f, 0f), root.transform);
            TownBuilder.Place("Barrel_v1", P(1f, -13.5f), Quaternion.identity, root.transform);
            TownBuilder.Place("Cart_v1", P(-12f, -10f), Quaternion.Euler(0f, 70f, 0f), root.transform);

            const string folder = "Assets/_Project/Data/Quests";
            System.IO.Directory.CreateDirectory(folder);
            Vector3 elderP = P(5f, 5f), mechP = P(-5f, -11f), watchP = P(0f, 29f);
            TownBuilder.Folk("村の長", "村の長", "Folk_Elder_v1", "Elder", "Folk_Staff_Idle_Loop", "Folk_Staff_Talk_Loop", elderP, Face(elderP, c), root.transform,
                new[] { "よく来たね、旅の人。この島は、風の道で空の島々とつながっておる。", "まずは北の稽古の原っぱで、仲間と力試しをしてみなさい。" }, "met_elder", folder + "/Dialogue_Elder.asset", 1f, TownBuilder.ElderHex, true);
            TownBuilder.Folk("整備士", "風の整備士", "Folk_Mechanic_v1", "Mechanic", "Folk_Idle_Loop", "Folk_Talk_Loop", mechP, Face(mechP, c), root.transform,
                new[] { "風の刃の手入れは任せな。装備は、I キーの画面でいつでも変えられるよ。", "役職ごとに、得意な技が違うからね。" }, "met_mechanic", folder + "/Dialogue_Mechanic.asset", 1f, TownBuilder.MechanicHex, false);
            TownBuilder.Folk("見張りの子", "見張りの子", "Folk_Watcher_v1", "Watcher", "Folk_Idle_Loop", "Folk_Talk_Loop", watchP, Face(watchP, c), root.transform,
                new[] { "北の稽古の原っぱには、手ごわい敵がいるんだって。", "地図は M キーで大きくなるよ。" }, "met_watch", folder + "/Dialogue_Watch.asset", 0.8f, TownBuilder.WatcherHex, false);
            Debug.Log("[Party] 町を置いた：模型の建物・小物 " + root.transform.childCount + " 個・町の人 3 人");
        }

        private static void MakeFolk(Transform parent, Vector3 pos, float y, string objName, string displayName, string[] lines, string flag, string assetPath, Color color)
        {
            var data = AssetDatabase.LoadAssetAtPath<SkyCrossing.Data.DialogueData>(assetPath);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<SkyCrossing.Data.DialogueData>();
                AssetDatabase.CreateAsset(data, assetPath);
            }
            data.speaker = displayName;
            data.lines = lines;
            EditorUtility.SetDirty(data);
            var go = new GameObject("Folk_" + objName);
            go.transform.SetParent(parent);
            go.transform.position = GroundAt(pos, y + 6f);
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(go.transform, false);
            body.transform.localPosition = new Vector3(0f, 1f, 0f);
            body.GetComponent<Renderer>().sharedMaterial = PrototypeSceneBuilder.Lit("Folk_" + objName, color);
            go.AddComponent<SkyCrossing.Dialogue.TownFolk>().Configure(displayName, data, flag);
        }

        public static readonly Vector2 CampXZ = new Vector2(150f, -120f);
        private const string CampNavPath = "Assets/_Project/Scenes/StartIsland_Camp_NavMesh.asset";
        private const string StormNavPath = "Assets/_Project/Scenes/StartIsland_Storm_NavMesh.asset";

        private static void BuildLocalNav(Transform parent, string name, Vector3 center, string assetPath)
        {
            var nav = new GameObject(name);
            nav.transform.SetParent(parent);
            nav.transform.position = center;
            var surface = nav.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Volume;
            surface.size = new Vector3(100f, 40f, 100f);
            surface.center = Vector3.zero;
            surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = ~(1 << GameData.CharacterLayer);
            nav.AddComponent<NavMeshBootstrap>().Configure(surface);
            Physics.SyncTransforms();
            surface.BuildNavMesh();
            AssetDatabase.DeleteAsset(assetPath);
            AssetDatabase.CreateAsset(surface.navMeshData, assetPath);
            var navSo = new SerializedObject(surface);
            navSo.FindProperty("m_NavMeshData").objectReferenceValue = surface.navMeshData;
            navSo.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// G2：東の空賊の陣地（敵5・旗・柵・テント）。落とすと、嵐の島への風の道が開く。
        /// G3：宙に浮かぶ嵐の島（平らな足場）と、空賊の頭（体力の大きい敵。半分を切ると嵐＝StormBoss）。
        /// </summary>
        private static void SetupCampAndStorm(PlayerController pc)
        {
            foreach (string n in new[] { "Camp_East", "StormIsland", "WindCurrent_Camp_to_Storm" })
            {
                GameObject old = GameObject.Find(n);
                if (old != null) Object.DestroyImmediate(old);
            }
            Terrain terrain = Object.FindFirstObjectByType<Terrain>();
            float baseY = terrain != null ? terrain.transform.position.y : 0f;
            float h(float x, float z) => terrain != null ? terrain.SampleHeight(new Vector3(x, 0f, z)) + baseY : pc.transform.position.y;
            Vector3 campC = new Vector3(CampXZ.x, h(CampXZ.x, CampXZ.y) + 0.1f, CampXZ.y);

            var controller = (AnimatorController)pc.transform.Find("Visual").GetComponent<Animator>().runtimeAnimatorController;
            var sword = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(PrototypeSceneBuilder.DataFolder + "/Enemy_Swordsman.asset");
            var archer = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(PrototypeSceneBuilder.DataFolder + "/Enemy_Archer.asset");
            var bossDef = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(PrototypeSceneBuilder.DataFolder + "/Enemy_StormBoss.asset");
            if (bossDef == null)
            {
                bossDef = ScriptableObject.CreateInstance<EnemyDefinition>();
                AssetDatabase.CreateAsset(bossDef, PrototypeSceneBuilder.DataFolder + "/Enemy_StormBoss.asset");
            }
            bossDef.displayName = "空賊の頭";
            bossDef.maxHealth = 480f;
            bossDef.damage = 22f;
            bossDef.moveSpeed = 4.2f;
            bossDef.aggroRange = 60f;
            bossDef.attackRange = 2.8f;
            bossDef.windup = 0.55f;
            bossDef.recover = 0.7f;
            EditorUtility.SetDirty(bossDef);

            // ---- 陣地 ----
            var camp = new GameObject("Camp_East");
            camp.transform.position = campC;
            Renderer flag = CampBuilder.HasModels ? CampBuilder.BuildCamp(camp.transform, campC, h) : null;
            if (flag == null) flag = PrototypeSceneBuilder.CampProps(camp.transform, campC);
            Vector3[] offs = { new Vector3(-4f, 0f, -3f), new Vector3(4f, 0f, -3f), new Vector3(0f, 0f, 4f), new Vector3(-7f, 0f, 7f), new Vector3(7f, 0f, 7f), new Vector3(0f, 0f, -9f) };
            var list = new List<SkyCrossing.Enemies.EnemyBrain>();
            for (int i = 0; i < offs.Length; i++)
            {
                bool isArcher = i == 3 || i == 4;
                Vector3 p = campC + offs[i];
                p.y = h(p.x, p.z) + 1f;
                list.Add(PrototypeSceneBuilder.BuildEnemy(controller, isArcher ? archer : sword, (isArcher ? "Archer_" : "Swordsman_") + (i + 1), p,
                    isArcher ? new Color(0.5f, 0.75f, 0.45f) : new Color(0.85f, 0.45f, 0.4f), camp.transform));
            }
            {
                // 中ボス「陣地の番長」
                Vector3 cp0 = campC + new Vector3(-11f, 0f, 1f);
                cp0.y = h(cp0.x, cp0.z) + 1f;
                SkyCrossing.Enemies.EnemyBrain cap = PrototypeSceneBuilder.BuildEnemy(controller, MiniDef("Enemy_Captain", "陣地の番長", sword, 160f, 16f, 3.8f), "MiniBoss_Captain", cp0, new Color(0.55f, 0.15f, 0.12f), camp.transform);
                cap.transform.localScale = Vector3.one * 1.3f;
                cap.gameObject.AddComponent<SkyCrossing.Enemies.MiniBoss>().Configure(SkyCrossing.Enemies.MiniBoss.Kind.Captain, 40f);
                list.Add(cap);
            }
            Physics.SyncTransforms();
            BuildLocalNav(camp.transform, "CampNavigation", campC, CampNavPath);

            // ---- 嵐の島 ----
            var storm = new GameObject("StormIsland");
            Vector3 stormC = campC + new Vector3(30f, 75f, 50f);
            storm.transform.position = stormC;
            if (!(CampBuilder.HasModels && CampBuilder.BuildStormIsland(storm.transform) != null))
            {
                var plat = GameObject.CreatePrimitive(PrimitiveType.Cube);
                plat.name = "Platform";
                plat.transform.SetParent(storm.transform, false);
                plat.transform.localPosition = new Vector3(0f, -1.5f, 0f);
                plat.transform.localScale = new Vector3(60f, 3f, 60f);
                plat.GetComponent<Renderer>().sharedMaterial = PrototypeSceneBuilder.Lit("Storm_Rock", new Color(0.42f, 0.4f, 0.5f));
                plat.isStatic = true;
                var cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cap.name = "Underside";
                Object.DestroyImmediate(cap.GetComponent<Collider>());
                cap.transform.SetParent(storm.transform, false);
                cap.transform.localPosition = new Vector3(0f, -6f, 0f);
                cap.transform.localScale = new Vector3(36f, 8f, 36f);
                cap.GetComponent<Renderer>().sharedMaterial = PrototypeSceneBuilder.Lit("Storm_Rock", new Color(0.42f, 0.4f, 0.5f));
            }
            Physics.SyncTransforms();
            BuildLocalNav(storm.transform, "StormNavigation", stormC, StormNavPath);
            SkyCrossing.Enemies.EnemyBrain boss = PrototypeSceneBuilder.BuildEnemy(controller, bossDef, "SkyPirateBoss", stormC + new Vector3(0f, 1f, 12f), new Color(0.9f, 0.5f, 0.9f), storm.transform, PrototypeSceneBuilder.BossModelPath);
            boss.transform.localScale = Vector3.one * 1.6f;
            var stormBoss = boss.gameObject.AddComponent<SkyCrossing.Enemies.StormBoss>();
            for (int i = 0; i < 2; i++)
            {
                // はじめから居る手下2体
                PrototypeSceneBuilder.BuildEnemy(controller, sword, "Minion_" + (i + 1), stormC + new Vector3(i == 0 ? -8f : 8f, 1f, 4f), new Color(0.6f, 0.4f, 0.8f), storm.transform);
            }
            var reserve = new List<GameObject>();
            for (int i = 0; i < 2; i++)
            {
                SkyCrossing.Enemies.EnemyBrain m = PrototypeSceneBuilder.BuildEnemy(controller, sword, "Reserve_Swordsman_" + (i + 1), stormC + new Vector3(i == 0 ? -7f : 7f, 1f, 15f), new Color(0.6f, 0.4f, 0.8f), storm.transform);
                m.gameObject.SetActive(false);
                reserve.Add(m.gameObject);
            }
            stormBoss.SetReserve(reserve.ToArray());

            // ---- 風の道（陣地 → 嵐の島。陣地を落とすと開く）----
            Vector3 windStart = campC + new Vector3(0f, 2.5f, -6f);
            // 道すじ（2026-12-29 作り直し）：島の縁の外 → 島の上を越える → 足場へ降りる。
            // 島の当たり（岩・柱）の広がりと高さを測って、その外・上を通す。風に乗っている間は当たり判定を切るので、岩には止められない。
            float ext = 30f;
            float topMax = stormC.y;
            foreach (Collider sc in storm.GetComponentsInChildren<Collider>())
            {
                if (sc is MeshCollider || sc is BoxCollider)
                {
                    Bounds bb = sc.bounds;
                    ext = Mathf.Max(ext, Mathf.Max(Mathf.Abs(bb.max.x - stormC.x), Mathf.Abs(bb.min.x - stormC.x), Mathf.Abs(bb.max.z - stormC.z), Mathf.Abs(bb.min.z - stormC.z)));
                    topMax = Mathf.Max(topMax, bb.max.y);
                }
            }
            Vector3 outDir = campC - stormC;
            outDir.y = 0f;
            outDir = outDir.sqrMagnitude > 0.01f ? outDir.normalized : Vector3.back;
            Vector3 edgeOut = stormC + outDir * (ext * 1.15f + 6f);
            edgeOut.y = topMax + 12f;
            Vector3 landing = stormC + new Vector3(0f, 3f, -12f);              // 着地点（足場の中心から南へ12m。頭は北12mに居る）
            Vector3 overIsland = new Vector3(landing.x, Mathf.Max(topMax + 3f, stormC.y + 9f), landing.z);
            Vector3 midPoint = Vector3.Lerp(windStart, edgeOut, 0.5f);
            WindCurrent wind = PrototypeSceneBuilder.WindPath("WindCurrent_Camp_to_Storm", new[] { windStart, midPoint, edgeOut, overIsland, landing }, null);
            wind.SetLandAtEnd(true);
            Debug.Log($"[Party] 風の道：島の広がり {ext:0.0}m・いちばん高い当たり {topMax:0.0}m・縁の外 {edgeOut}・着地点 {landing}");
            var cc = camp.AddComponent<SkyCrossing.Enemies.CampController>();
            cc.Configure(list, wind, flag);
            Debug.Log($"[Party] 陣地 {campC} 敵 {list.Count} ／ 嵐の島 {stormC}（頭の体力 {bossDef.maxHealth}）");
        }

        private static EnemyDefinition MiniDef(string file, string display, EnemyDefinition basis, float hp, float dmg, float speed)
        {
            string path = PrototypeSceneBuilder.DataFolder + "/" + file + ".asset";
            var d = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(path);
            if (d == null)
            {
                d = ScriptableObject.CreateInstance<EnemyDefinition>();
                AssetDatabase.CreateAsset(d, path);
            }
            d.displayName = display;
            d.maxHealth = hp;
            d.damage = dmg;
            d.moveSpeed = speed;
            d.aggroRange = 35f;
            d.attackRange = basis.attackRange;
            d.windup = basis.windup;
            d.recover = basis.recover;
            d.isRanged = basis.isRanged;
            d.preferredDistance = basis.preferredDistance;
            d.projectileSpeed = basis.projectileSpeed;
            EditorUtility.SetDirty(d);
            return d;
        }

        private const string RoadNavFormat = "Assets/_Project/Scenes/StartIsland_Road{0}_NavMesh.asset";
        private const string ForestNavPath = "Assets/_Project/Scenes/StartIsland_Forest_NavMesh.asset";

        /// <summary>
        /// 道ぞいの見回り3組（3+2+2）と、北の森（2＋中ボス「森の大弓兵」）。2026-12-29 設計案14。
        /// 組ごとに、まわり100m四方の歩ける場所を作る。
        /// </summary>
        private static void SetupRoadAndForest(PlayerController pc)
        {
            foreach (string n in new[] { "Road_Patrols", "NorthForest" })
            {
                GameObject old = GameObject.Find(n);
                if (old != null) Object.DestroyImmediate(old);
            }
            Terrain terrain = Object.FindFirstObjectByType<Terrain>();
            float baseY = terrain != null ? terrain.transform.position.y : 0f;
            float h(float x, float z) => terrain != null ? terrain.SampleHeight(new Vector3(x, 0f, z)) + baseY : pc.transform.position.y;
            var controller = (AnimatorController)pc.transform.Find("Visual").GetComponent<Animator>().runtimeAnimatorController;
            var sword = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(PrototypeSceneBuilder.DataFolder + "/Enemy_Swordsman.asset");
            var archer = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(PrototypeSceneBuilder.DataFolder + "/Enemy_Archer.asset");
            Color swordCol = new Color(0.85f, 0.5f, 0.4f), archerCol = new Color(0.5f, 0.7f, 0.5f);

            var road = new GameObject("Road_Patrols");
            (Vector2 c, int swords, int archers)[] groups = { (new Vector2(10f, -170f), 2, 1), (new Vector2(0f, -20f), 1, 1), (new Vector2(-30f, 95f), 1, 1) };
            for (int g = 0; g < groups.Length; g++)
            {
                var grp = new GameObject("Patrol_" + (g + 1));
                grp.transform.SetParent(road.transform);
                Vector3 c = new Vector3(groups[g].c.x, h(groups[g].c.x, groups[g].c.y), groups[g].c.y);
                grp.transform.position = c;
                int n = 0;
                for (int i = 0; i < groups[g].swords + groups[g].archers; i++)
                {
                    bool isArcher = i >= groups[g].swords;
                    Vector3 p = c + new Vector3((i - 1) * 4.5f, 0f, (isArcher ? 5f : 0f));
                    p.y = h(p.x, p.z) + 1f;
                    PrototypeSceneBuilder.BuildEnemy(controller, isArcher ? archer : sword, (isArcher ? "Archer_" : "Swordsman_") + (++n), p, isArcher ? archerCol : swordCol, grp.transform);
                }
                Physics.SyncTransforms();
                BuildLocalNav(grp.transform, "PatrolNavigation", c, string.Format(RoadNavFormat, g + 1));
            }

            var forest = new GameObject("NorthForest");
            Vector3 fc = new Vector3(-20f, h(-20f, 200f), 200f);
            forest.transform.position = fc;
            for (int i = 0; i < 2; i++)
            {
                Vector3 p = fc + new Vector3(i == 0 ? -9f : 9f, 0f, -6f);
                p.y = h(p.x, p.z) + 1f;
                PrototypeSceneBuilder.BuildEnemy(controller, i == 0 ? sword : archer, i == 0 ? "Swordsman_1" : "Archer_1", p, i == 0 ? swordCol : archerCol, forest.transform);
            }
            {
                Vector3 p = fc + new Vector3(0f, 0f, 8f);
                p.y = h(p.x, p.z) + 1f;
                SkyCrossing.Enemies.EnemyBrain big = PrototypeSceneBuilder.BuildEnemy(controller, MiniDef("Enemy_ForestArcher", "森の大弓兵", archer, 120f, 10f, 3.6f), "MiniBoss_ForestArcher", p, new Color(0.15f, 0.4f, 0.2f), forest.transform);
                big.transform.localScale = Vector3.one * 1.4f;
                big.gameObject.AddComponent<SkyCrossing.Enemies.MiniBoss>().Configure(SkyCrossing.Enemies.MiniBoss.Kind.ForestArcher, 30f);
            }
            Physics.SyncTransforms();
            BuildLocalNav(forest.transform, "ForestNavigation", fc, ForestNavPath);
            AssetDatabase.SaveAssets();
        }

        private static Vector3 GroundAt(Vector3 p, float y)
        {
            if (Physics.Raycast(new Vector3(p.x, y + 10f, p.z), Vector3.down, out RaycastHit hit, 40f, ~(1 << GameData.CharacterLayer), QueryTriggerInteraction.Ignore))
            {
                return hit.point + Vector3.up * 0.05f;
            }
            return new Vector3(p.x, y, p.z);
        }

        public static void SetupHero(PlayerController pc)
        {
            PartyDatabase db = Database();
            var member = pc.GetComponent<PartyMember>() ?? pc.gameObject.AddComponent<PartyMember>();
            member.Configure("hero", "旅人");
            var applier = pc.GetComponent<BuildApplier>() ?? pc.gameObject.AddComponent<BuildApplier>();
            applier.Configure(db, DefaultBuild(db, "hero", "swordsman"));
            EditorUtility.SetDirty(pc.gameObject);
        }
    }
}
