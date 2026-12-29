using System;
using SkyCrossing.Combat;
using SkyCrossing.Core;
using SkyCrossing.Data;
using SkyCrossing.Player;
using UnityEngine;

namespace SkyCrossing.Party
{
    /// <summary>
    /// 「今の組み合わせ」（役職・武器・技）を、キャラに反映する役。
    /// 数値（体力の上限・守り・速さ・攻撃の倍率）、通常の攻撃と技、手に持つ武器の見た目を、すぐ入れ替える。
    /// 装備画面は組み合わせを書き換えて Apply を呼ぶだけ（画面と遊びの中身を分ける。設計図 第9版 1-3）。
    /// </summary>
    public sealed class BuildApplier : MonoBehaviour
    {
        [SerializeField] private PartyDatabase database;
        [SerializeField] private MemberBuild build = new MemberBuild();

        private HealthComponent health;
        private PlayerController controller;
        private PlayerCombat combat;
        private GameObject weaponVisual;
        private GameObject offhandVisual;
        private GameObject backVisual;

        public MemberBuild Current => build;
        public JobDefinition Job { get; private set; }
        public WeaponDefinition Weapon { get; private set; }
        public SkillDefinition[] Skills { get; } = new SkillDefinition[2];
        public StatBlock Stats { get; private set; }
        public PartyDatabase Database => database != null ? database : (database = PartyDatabase.Load());

        /// <summary>反映したとき。</summary>
        public event Action<BuildApplier> Applied;

        public void Configure(PartyDatabase db, MemberBuild newBuild)
        {
            database = db;
            build = newBuild;
        }

        private void Awake()
        {
            health = GetComponent<HealthComponent>();
            controller = GetComponent<PlayerController>();
            combat = GetComponent<PlayerCombat>();
        }

        private void Start()
        {
            Apply(build);
        }

        /// <summary>役職だけを変える（武器と技は、その役職の最初の物にする）。</summary>
        public void ChangeJob(string jobId)
        {
            JobDefinition job = Database != null ? Database.Job(jobId) : null;
            if (job == null)
            {
                return;
            }
            var b = build.Clone();
            b.jobId = job.id;
            if (job.defaultWeapon != null)
            {
                b.weaponId = job.defaultWeapon.id;
            }
            b.skillIds = new string[2];
            for (int i = 0; i < 2; i++)
            {
                b.skillIds[i] = job.defaultSkills != null && i < job.defaultSkills.Length && job.defaultSkills[i] != null ? job.defaultSkills[i].id : null;
            }
            Apply(b);
        }

        /// <summary>組み合わせを反映する。</summary>
        public void Apply(MemberBuild newBuild)
        {
            PartyDatabase db = Database;
            if (db == null || newBuild == null)
            {
                return;
            }
            build = newBuild;
            Job = db.Job(build.jobId);
            Weapon = db.Weapon(build.weaponId);
            for (int i = 0; i < 2; i++)
            {
                Skills[i] = build.skillIds != null && i < build.skillIds.Length && !string.IsNullOrEmpty(build.skillIds[i]) ? db.Skill(build.skillIds[i]) : null;
            }
            Stats = StatBlock.Compute(Job, Weapon);
            if (health != null)
            {
                health.SetMax(Stats.MaxHealth, true);
                health.DamageTakenScale = Stats.DamageTakenScale * Core.GameSession.DamageTakenMultiplier;
            }
            if (controller != null && controller.Settings != null)
            {
                controller.SpeedScale = Stats.RunSpeed / Mathf.Max(0.1f, controller.Settings.runSpeed);
            }
            if (combat != null)
            {
                combat.SetLoadout(Job, Skills, Stats.DamageScale);
            }
            var driver = GetComponent<PlayerAnimationDriver>();
            if (driver != null)
            {
                bool staff = Weapon != null && (Weapon.kind == WeaponKind.Staff || Weapon.kind == WeaponKind.ShortStaff);
                bool shield = Weapon != null && Weapon.kind == WeaponKind.Shield;
                // 杖は「構えて待つ」、盾は「腰を落として盾を前に構えて待つ」（見分けやすくなる）
                driver.IdleState = staff ? "Staff_Idle_Loop" : shield ? "Shield_Guard_Loop" : "Idle_Loop";
            }
            SwapWeaponVisual();
            JobOutfit outfit = GetComponent<JobOutfit>();
            if (outfit == null)
            {
                outfit = gameObject.AddComponent<JobOutfit>();
            }
            outfit.Refresh();
            Applied?.Invoke(this);
        }

        /// <summary>右手の武器の見た目を入れ替える（形が無い杖は、色つきの棒で代わりにする）。</summary>
        private void SwapWeaponVisual()
        {
            // 前に付けた持ち物を、両手と背中のすべてから外す（場面を組む道具が付けた最初の剣 Prop_… も）
            foreach (string boneName in new[] { "hand_r", "hand_l", "spine_03" })
            {
                Transform b = FindDeep(transform, boneName);
                if (b == null)
                {
                    continue;
                }
                for (int i = b.childCount - 1; i >= 0; i--)
                {
                    Transform c = b.GetChild(i);
                    if (c.name.StartsWith("Prop_") || c.name.StartsWith("Weapon_") || c.name.StartsWith("Offhand_") || c.name.StartsWith("Back_"))
                    {
                        c.gameObject.SetActive(false);
                        Destroy(c.gameObject);
                    }
                }
            }
            Transform hand = FindDeep(transform, Weapon != null ? Weapon.handBone : "hand_r");
            if (hand == null || Weapon == null)
            {
                return;
            }
            Vector3 forward = transform.forward;
            AttachExtra(ref offhandVisual, Weapon.offhandModel, Weapon.offhandBone, "Offhand_" + Weapon.id, Weapon.offhandColor, forward, false);
            AttachExtra(ref backVisual, Weapon.backModel, Weapon.backBone, "Back_" + Weapon.id, Color.white, forward, true);
            if (Weapon.model != null)
            {
                weaponVisual = Instantiate(Weapon.model);
                weaponVisual.transform.SetPositionAndRotation(hand.position, HandRotation(Weapon.handBone, forward));
                if (Weapon.color.a > 0f)
                {
                    Tint(weaponVisual, Weapon.color);   // 色が「とうめい」の武器は、模型の色のまま（槍・弓など、色がいくつもある物）
                }
            }
            else
            {
                // 杖：長さ 1.4m（魔法使い）／0.9m（短杖）の棒＋先の玉
                float len = Weapon.kind == WeaponKind.ShortStaff ? 0.9f : 1.1f;
                weaponVisual = new GameObject();
                var rod = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(rod.GetComponent<Collider>());
                rod.transform.SetParent(weaponVisual.transform, false);
                rod.transform.localScale = new Vector3(0.05f, len * 0.5f, 0.05f);
                rod.transform.localPosition = new Vector3(0f, len * 0.25f, 0f);
                var tip = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(tip.GetComponent<Collider>());
                tip.transform.SetParent(weaponVisual.transform, false);
                tip.transform.localScale = Vector3.one * 0.14f;
                tip.transform.localPosition = new Vector3(0f, len * 0.75f, 0f);
                FxMaterial.Apply(weaponVisual);
                Tint(rod, Weapon.color * 0.7f);
                Tint(tip, Weapon.color);
                weaponVisual.transform.SetPositionAndRotation(hand.position, HandRotation(Weapon.handBone, forward));
            }
            weaponVisual.name = "Weapon_" + Weapon.id;
            foreach (Collider c in weaponVisual.GetComponentsInChildren<Collider>())
            {
                Destroy(c);
            }
            weaponVisual.transform.SetParent(hand, true);
            SetLayer(weaponVisual, gameObject.layer);
            // 持ち物の向きを立てる：杖は縦（魔法使い）、弓は上下を縦（弓使い）
            if (Weapon.model == null && Weapon.kind == WeaponKind.Staff)
            {
                weaponVisual.AddComponent<KeepUpright>().Configure(transform, KeepUpright.Mode.Staff, 8f);
            }
            else if (Weapon.kind == WeaponKind.Bow)
            {
                weaponVisual.AddComponent<KeepUpright>().Configure(transform, KeepUpright.Mode.Bow);
            }
        }

        /// <summary>
        /// 手に持たせる向き。右手（剣・槍）は、刃・穂先（+Z）を前へ。
        /// 左手（盾・弓）は、上下（+Z）を上へ、表・弦の側（Y）を体の前後に合わせる（敵の弓・game-3dmodel の持ち物と同じ決まり）。
        /// </summary>
        private static Quaternion HandRotation(string bone, Vector3 forward)
        {
            return bone == "hand_l" ? Quaternion.LookRotation(Vector3.up, forward) : Quaternion.LookRotation(forward, Vector3.up);
        }

        /// <summary>反対の手（盾）や背中（矢筒）に、形を付ける。無ければ何もしない。</summary>
        private void AttachExtra(ref GameObject slot, GameObject model, string bone, string objectName, Color tint, Vector3 forward, bool onBack)
        {
            slot = null;
            if (model == null)
            {
                return;
            }
            Transform b = FindDeep(transform, bone);
            if (b == null)
            {
                return;
            }
            slot = Instantiate(model);
            if (onBack)
            {
                // 背中の後ろ。右肩から矢が出るように、約28度、右へ傾ける（game-3dmodel の決まり）
                Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
                slot.transform.SetPositionAndRotation(b.position - forward * 0.2f,
                    Quaternion.AngleAxis(-28f, forward) * Quaternion.LookRotation(forward, Vector3.up));
                _ = right;
            }
            else
            {
                slot.transform.SetPositionAndRotation(b.position, HandRotation(bone, forward));
                if (tint.a > 0f && tint != Color.white)
                {
                    Tint(slot, tint);
                }
            }
            slot.name = objectName;
            foreach (Collider c in slot.GetComponentsInChildren<Collider>())
            {
                Destroy(c);
            }
            foreach (Renderer r in slot.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            slot.transform.SetParent(b, true);
            SetLayer(slot, gameObject.layer);
        }

        private static void Tint(GameObject go, Color color)
        {
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
            {
                r.SetPropertyBlock(block);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private static void SetLayer(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform t in go.transform)
            {
                SetLayer(t.gameObject, layer);
            }
        }

        public static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name)
            {
                return root;
            }
            foreach (Transform t in root)
            {
                Transform found = FindDeep(t, name);
                if (found != null)
                {
                    return found;
                }
            }
            return null;
        }
    }
}
