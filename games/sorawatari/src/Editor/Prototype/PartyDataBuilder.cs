using System.IO;
using SkyCrossing.Data;
using UnityEditor;
using UnityEngine;

namespace SkyCrossing.EditorTools
{
    /// <summary>
    /// 役職・武器・技の表のファイルを作る（設計図 第9版 第2章の仮の数値）。
    /// すでにあるファイルは数値を上書きせず、無い物だけを作る（調整した数値を失わないため）。
    /// 置き場：Assets/_Project/Data/Party/ と Assets/_Project/Resources/PartyDatabase.asset
    /// </summary>
    public static class PartyDataBuilder
    {
        public const string Folder = "Assets/_Project/Data/Party";
        public const string DatabasePath = "Assets/_Project/Resources/PartyDatabase.asset";
        private const string Props = "Assets/_Project/Models/Characters";

        [MenuItem("SkyCrossing/Party/Build Party Data")]
        public static void Build()
        {
            Directory.CreateDirectory(Folder);
            Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath));

            // 技
            var blade = Skill("wind_blade", "風の刃", "離れた敵を切り、押し飛ばす。崖の縁なら吹き落とす。", SkillKind.WindBlade, 25f, 3f, 20f, 0.6f, 0f, "Spell_Simple_Shoot", new Color(0.6f, 1f, 0.95f));
            var charge = Skill("charge_strike", "ためる攻撃", "力をためて強く切る。盾を崩す。", SkillKind.ChargeStrike, 0f, 4f, 35f, 1.8f, 0f, "Sword_Attack", new Color(1f, 0.7f, 0.3f));
            var gust = Skill("gust", "突風", "前の敵を打ち上げる。", SkillKind.Gust, 30f, 6f, 15f, 3f, 0f, "Spell_Simple_Shoot", new Color(0.55f, 0.8f, 1f));
            var vortex = Skill("vortex", "風の渦", "まわりの敵を巻き込んで切る。", SkillKind.Vortex, 40f, 10f, 30f, 4.5f, 0f, "OverhandThrow", new Color(0.4f, 0.6f, 1f));
            var heal = Skill("heal_wind", "癒しの風", "まわりの仲間の体力を戻す。", SkillKind.HealWind, 30f, 8f, 35f, 8f, 0f, "Spell_Simple_Shoot", new Color(0.5f, 1f, 0.55f));
            var guard = Skill("guard_wind", "守りの風", "しばらくのあいだ、仲間の受ける傷を半分にする。", SkillKind.GuardWind, 35f, 15f, 0.5f, 8f, 5f, "Spell_Simple_Shoot", new Color(0.8f, 1f, 0.6f));

            // 盾使い・弓使いの技（★読む用_12 第1章の案。風の力・待ち時間は仮の数値）
            var wall = Skill("wind_wall", "風の壁", "前に壁を出し、飛んでくる矢と弾を止める。", SkillKind.WindWall, 30f, 14f, 0f, 5f, 8f, "Shield_Bash", new Color(0.55f, 0.85f, 1f, 0.45f));
            var callVoice = Skill("call_voice", "呼びの声", "まわりの敵を、自分に向かせる。", SkillKind.CallVoice, 20f, 12f, 0f, 9f, 6f, "Shield_Guard_Loop", new Color(1f, 0.8f, 0.3f));
            var triple = Skill("triple_arrow", "三つ矢", "扇の形に、矢を3本放つ。", SkillKind.TripleArrow, 25f, 6f, 9f, 0f, 0f, "Player_Bow_Shoot", new Color(0.75f, 0.95f, 1f));
            var windStep = Skill("wind_step", "風足", "後ろへ跳んで、少しのあいだ足が速くなる。", SkillKind.WindStep, 15f, 8f, 0f, 0f, 3f, "Roll", new Color(0.6f, 0.95f, 1f));
            foreach (var s in new[] { wall, callVoice, triple, windStep })
            {
                // 動きの長さ（秒）。Shield_Bash は24コマ、Player_Bow_Shoot は27コマ（30コマ/秒）
                float time = s.kind == SkillKind.TripleArrow ? 0.9f : s.kind == SkillKind.WindStep ? 0.3f : s.kind == SkillKind.CallVoice ? 0.6f : 0.6f;
                if (!Mathf.Approximately(s.animationTime, time))
                {
                    s.animationTime = time;
                    EditorUtility.SetDirty(s);
                }
            }

            // 武器（拾える装備は全部で6個ほど。設計図 第8版 第1章）
            var sword = Weapon("short_sword", "短い剣", "旅の始めに持っている剣。", WeaponKind.Sword, 0f, 0f, 0f, Props + "/Prop_HeroSword_v1.fbx", new Color(0.85f, 0.9f, 1f));
            var longSword = Weapon("long_sword", "旅の長剣", "重いが、よく切れる。", WeaponKind.Sword, 4f, 0f, -0.5f, Props + "/Prop_HeroSword_v1.fbx", new Color(0.7f, 0.75f, 0.85f));
            var windStaff = Weapon("wind_staff", "風の杖", "風の弾が強くなる。", WeaponKind.Staff, 3f, 0f, 0f, null, new Color(0.35f, 0.6f, 0.95f));
            var woodStaff = Weapon("wood_staff", "木の杖", "軽くて丈夫な杖。", WeaponKind.Staff, 1f, 2f, 0f, null, new Color(0.55f, 0.4f, 0.25f));
            var travelRod = Weapon("travel_rod", "旅の短杖", "持つと足が軽くなる。", WeaponKind.ShortStaff, 0f, 0f, 0.5f, null, new Color(0.45f, 0.75f, 0.45f));
            var healRod = Weapon("heal_rod", "癒しの短杖", "身を守る力がある。", WeaponKind.ShortStaff, 0f, 2f, 0f, null, new Color(0.75f, 0.95f, 0.6f));

            // 盾使いの槍と盾・弓使いの弓と矢筒（形は game-3dmodel。色は模型のまま＝色を「とうめい」にする）
            var spearShield = Weapon("spear_shield", "槍と盾", "大きな丸い盾と、短い槍。", WeaponKind.Shield, 0f, 0f, 0f, null, Color.clear);
            var travelBow = Weapon("travel_bow", "旅の弓", "背中の矢筒から、矢を取って放つ。", WeaponKind.Bow, 0f, 0f, 0f, null, Color.clear);
            spearShield.handBone = "hand_r";
            spearShield.model = ToonProp(Props + "/Prop_Spear_v1.fbx", "Weapon_Spear");
            spearShield.offhandModel = ToonProp(Props + "/Prop_Shield_v1.fbx", "Weapon_Shield");
            spearShield.offhandBone = "hand_l";
            spearShield.offhandColor = Color.white;
            EditorUtility.SetDirty(spearShield);
            travelBow.handBone = "hand_l";
            travelBow.model = ToonProp(Props + "/Prop_PlayerBow_v1.fbx", "Weapon_PlayerBow");
            travelBow.backModel = ToonProp(Props + "/Prop_Quiver_v1.fbx", "Weapon_Quiver");
            travelBow.backBone = "spine_03";
            EditorUtility.SetDirty(travelBow);

            // 役職
            Job("swordsman", "剣士", "近づいて切る。敵に狙われやすく、仲間を守る。", new Color(1f, 0.55f, 0.2f),
                120f, 12f, 10f, 6f, WeaponKind.Sword, BasicAttackKind.SwordCombo, PassiveKind.Taunt, blade, charge, sword,
                new[] { "Sword_Regular_A", "Sword_Regular_B", "Sword_Regular_C" }, 1.6f, 0f);
            Job("mage", "魔法使い", "離れた所から風の弾と技で攻める。風の力が早くたまる。", new Color(0.3f, 0.55f, 1f),
                80f, 15f, 5f, 5.5f, WeaponKind.Staff, BasicAttackKind.WindBolt, PassiveKind.FastEnergy, gust, vortex, windStaff,
                new[] { "Spell_Simple_Shoot" }, 11f, 6f);
            Job("healer", "ヒーラー", "仲間を回復して支える。倒れた仲間を起こせる。", new Color(0.35f, 0.85f, 0.4f),
                100f, 7f, 7f, 6.5f, WeaponKind.ShortStaff, BasicAttackKind.StaffStrike, PassiveKind.Revive, heal, guard, travelRod,
                new[] { "Sword_Regular_A" }, 7f, 4f);

            // 数値は ★読む用_12 第1章の表：体力／攻撃／守り／足の速さ
            Job("shieldbearer", "盾使い", "前に立って仲間を守る。盾で押して、敵の構えを崩す。", new Color(0.85f, 0.7f, 0.25f),
                150f, 9f, 16f, 5.5f, WeaponKind.Shield, BasicAttackKind.ShieldBash, PassiveKind.Taunt, wall, callVoice, spearShield,
                new[] { "Shield_Bash" }, 1.4f, 0f);
            Job("archer", "弓使い", "遠くから狙い、身軽に動く。長押しで、つらぬく矢。", new Color(0.35f, 0.75f, 0.9f),
                90f, 13f, 6f, 7f, WeaponKind.Bow, BasicAttackKind.ArrowShot, PassiveKind.None, triple, windStep, travelBow,
                new[] { "Player_Bow_Shoot" }, 9f, 4f);

            // 役職ごとに、技の枠に入れられる技（空のときだけ入れる）
            var learn = new System.Collections.Generic.Dictionary<string, SkillDefinition[]>
            {
                { "swordsman", new[] { blade, charge, gust } },
                { "mage", new[] { gust, vortex, blade } },
                { "healer", new[] { heal, guard, gust } },
                { "shieldbearer", new[] { wall, callVoice, gust } },
                { "archer", new[] { triple, windStep, blade } },
            };
            foreach (string guid in AssetDatabase.FindAssets("t:JobDefinition"))
            {
                var job = AssetDatabase.LoadAssetAtPath<JobDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (job != null && (job.learnableSkills == null || job.learnableSkills.Length == 0) && learn.TryGetValue(job.id, out SkillDefinition[] list))
                {
                    job.learnableSkills = list;
                    EditorUtility.SetDirty(job);
                }
            }

            // 見分けの色（2026-12-28：同じ服の2人が同じ人に見えたため。毎回入れ直す）
            var outfit = new System.Collections.Generic.Dictionary<string, (string cape, string cloth)>
            {
                { "swordsman", ("#C8442C", "#2F7280") },
                { "mage", ("#3A4CC4", "#5B3790") },
                { "shieldbearer", ("#C9A227", "#7A7F87") },
                { "archer", ("#1E2128", "#6FCBE8") },
            };
            foreach (string guid in AssetDatabase.FindAssets("t:JobDefinition"))
            {
                var job = AssetDatabase.LoadAssetAtPath<JobDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (job != null && outfit.TryGetValue(job.id, out var c))
                {
                    ColorUtility.TryParseHtmlString(c.cape, out job.outfitCape);
                    ColorUtility.TryParseHtmlString(c.cloth, out job.outfitCloth);
                    EditorUtility.SetDirty(job);
                }
            }

            // 形が無かった短杖に、game-3dmodel の癒しの杖を入れる（空のときだけ。数値は変えない）
            string healStaff = Props + "/Prop_HealStaff_v1.fbx";
            foreach (var w in new[] { travelRod, healRod })
            {
                if (w.model == null && File.Exists(healStaff))
                {
                    w.model = AssetDatabase.LoadAssetAtPath<GameObject>(healStaff);
                    EditorUtility.SetDirty(w);
                }
            }

            // 回復・守りの技は「祈る」動き（game-3dmodel の Pray、24コマ＝0.8秒）。仮の動きのままなら替える
            foreach (var sk in new[] { heal, guard })
            {
                if (sk.animation == "Spell_Simple_Shoot")
                {
                    sk.animation = "Pray";
                    sk.animationTime = 0.8f;
                    EditorUtility.SetDirty(sk);
                }
            }

            // 実行中に作る形の材質（書き出した版で紫にならないように）
            const string fxPath = "Assets/_Project/Resources/FxUnlit.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(fxPath) == null)
            {
                var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                mat.SetColor("_BaseColor", Color.white);
                mat.enableInstancing = true;
                AssetDatabase.CreateAsset(mat, fxPath);
            }

            var db = AssetDatabase.LoadAssetAtPath<PartyDatabase>(DatabasePath);
            if (db == null)
            {
                db = ScriptableObject.CreateInstance<PartyDatabase>();
                AssetDatabase.CreateAsset(db, DatabasePath);
            }
            db.jobs.Clear();
            db.weapons.Clear();
            db.skills.Clear();
            foreach (string guid in AssetDatabase.FindAssets("t:JobDefinition", new[] { Folder })) db.jobs.Add(AssetDatabase.LoadAssetAtPath<JobDefinition>(AssetDatabase.GUIDToAssetPath(guid)));
            foreach (string guid in AssetDatabase.FindAssets("t:WeaponDefinition", new[] { Folder })) db.weapons.Add(AssetDatabase.LoadAssetAtPath<WeaponDefinition>(AssetDatabase.GUIDToAssetPath(guid)));
            foreach (string guid in AssetDatabase.FindAssets("t:SkillDefinition", new[] { Folder })) db.skills.Add(AssetDatabase.LoadAssetAtPath<SkillDefinition>(AssetDatabase.GUIDToAssetPath(guid)));
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
            Debug.Log($"[PartyData] 役職 {db.jobs.Count} / 武器 {db.weapons.Count} / 技 {db.skills.Count} → {DatabasePath}");
        }

        /// <summary>
        /// 持ち物の模型（FBX）に、キャラと同じアニメ調の材質（色の表）を付けた入れ物（プレハブ）を作って返す。
        /// 元の FBX は読むだけ。すでにあれば作り直して上書きする（私たちが作った入れ物だけ）。
        /// </summary>
        private static GameObject ToonProp(string fbxPath, string name)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (src == null)
            {
                Debug.LogWarning($"[PartyData] 持ち物の模型が無い：{fbxPath}");
                return null;
            }
            const string dir = "Assets/_Project/Prefabs/Props";
            Directory.CreateDirectory(dir);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
            AnimeLookSample2Builder.ApplyToonMaterials(inst.GetComponentsInChildren<Renderer>(), "Assets/_Project/Terrain/StartIsland_Anime");
            string path = dir + "/" + name + ".prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(inst, path);
            Object.DestroyImmediate(inst);
            return prefab;
        }

        private static T LoadOrNew<T>(string file, out bool isNew) where T : ScriptableObject
        {
            string path = Folder + "/" + file + ".asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            isNew = asset == null;
            if (isNew)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }
            return asset;
        }

        private static SkillDefinition Skill(string id, string name, string desc, SkillKind kind, float cost, float cd, float power, float radius, float duration, string anim, Color color)
        {
            var s = LoadOrNew<SkillDefinition>("Skill_" + id, out bool isNew);
            if (isNew)
            {
                s.id = id; s.displayName = name; s.description = desc; s.kind = kind; s.energyCost = cost; s.cooldown = cd;
                s.power = power; s.radius = radius; s.duration = duration; s.animation = anim; s.color = color;
                EditorUtility.SetDirty(s);
            }
            return s;
        }

        private static WeaponDefinition Weapon(string id, string name, string desc, WeaponKind kind, float atk, float def, float spd, string model, Color color)
        {
            var w = LoadOrNew<WeaponDefinition>("Weapon_" + id, out bool isNew);
            if (isNew)
            {
                w.id = id; w.displayName = name; w.description = desc; w.kind = kind; w.attackBonus = atk; w.defenseBonus = def; w.speedBonus = spd;
                w.model = model != null && File.Exists(model) ? AssetDatabase.LoadAssetAtPath<GameObject>(model) : null;
                w.color = color;
                EditorUtility.SetDirty(w);
            }
            return w;
        }

        private static void Job(string id, string name, string desc, Color color, float hp, float atk, float def, float spd, WeaponKind weapon,
            BasicAttackKind basic, PassiveKind passive, SkillDefinition s1, SkillDefinition s2, WeaponDefinition defaultWeapon, string[] anims, float range, float retreat)
        {
            var j = LoadOrNew<JobDefinition>("Job_" + id, out bool isNew);
            if (isNew)
            {
                j.id = id; j.displayName = name; j.description = desc; j.color = color; j.maxHealth = hp; j.attack = atk; j.defense = def; j.runSpeed = spd;
                j.preferredWeapon = weapon; j.basicAttack = basic; j.passive = passive; j.defaultSkills = new[] { s1, s2 }; j.defaultWeapon = defaultWeapon;
                j.basicAnimations = anims; j.preferredRange = range; j.retreatRange = retreat;
                EditorUtility.SetDirty(j);
            }
        }
    }
}
