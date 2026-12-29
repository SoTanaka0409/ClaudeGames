using System;
using SkyCrossing.Core;
using SkyCrossing.Data;
using SkyCrossing.Player;
using UnityEngine;

namespace SkyCrossing.Combat
{
    /// <summary>
    /// 主人公の戦い：剣の3連撃と、能力「風の刃」。
    /// 剣を当てると風の力がたまり、風の刃で使う。
    /// 数値は仕様書 第5章（剣 10/10/18、受付 0.35秒、風の力 上限100・1回 +8）。
    /// </summary>
    public sealed class PlayerCombat : MonoBehaviour
    {
        [Serializable]
        private struct ComboStep
        {
            public string animation;
            public float damage;
            public float hitDelay;
            public float duration;
        }

        [SerializeField] private PlayerController controller;
        [SerializeField] private PlayerAnimationDriver animDriver;

        [Header("剣")]
        [SerializeField] private float comboWindow = 0.35f;
        [SerializeField] private float hitRadius = 1.3f;
        [SerializeField] private float hitReach = 1.4f;
        [SerializeField] private ComboStep[] combo =
        {
            new ComboStep { animation = "Sword_Regular_A", damage = 10f, hitDelay = 0.18f, duration = 0.45f },
            new ComboStep { animation = "Sword_Regular_B", damage = 10f, hitDelay = 0.18f, duration = 0.45f },
            new ComboStep { animation = "Sword_Regular_C", damage = 18f, hitDelay = 0.25f, duration = 0.65f },
        };

        [Header("ため攻撃（仕様書：0.8秒ためて 35）")]
        [SerializeField] private float chargeTime = 0.8f;
        [SerializeField] private float chargeDamage = 35f;
        [SerializeField] private float chargeRadius = 1.8f;

        [Header("風の力")]
        [SerializeField] private float maxEnergy = 100f;
        [SerializeField] private float energyPerHit = 8f;

        [Header("風の刃")]
        [SerializeField] private float bladeCost = 25f;
        [SerializeField] private float bladeDamage = 20f;
        [SerializeField] private float bladeSpeed = 30f;
        [SerializeField] private float bladeCooldown = 0.6f;

        private int comboIndex = -1;
        private float stepStart;
        private float stepEnd;
        private bool hitDone;
        private bool queued;
        private float nextBladeTime;
        private Transform aimCamera;
        private bool charging;
        private float chargeStart;
        private bool chargeAttack;

        /// <summary>剣が敵に当たったとき（回数の確認用）。</summary>
        public event Action<IDamageable> HitLanded;

        // ---- 必殺技（R）：敵に当てるとたまる「大技ゲージ」。たまったら、まわりに風の大爆発 ----
        public const float UltimateMax = 100f;
        public const float UltimatePerHit = 8f;
        public float UltimateGauge { get; private set; }
        public bool UltimateReady => UltimateGauge >= UltimateMax;
        public event Action Ultimate;

        private void OnEnable() => HitLanded += OnHitGainUltimate;
        private void OnDisable() => HitLanded -= OnHitGainUltimate;
        private void OnHitGainUltimate(IDamageable _) => AddUltimate(UltimatePerHit);

        /// <summary>大技ゲージを足す（試験用にも使う）。</summary>
        public void AddUltimate(float amount) => UltimateGauge = Mathf.Clamp(UltimateGauge + amount, 0f, UltimateMax);

        /// <summary>必殺技を使う。ゲージが満タンで、動けるときだけ。仲間のAIからも呼ぶ。</summary>
        public bool TryUseUltimate()
        {
            if (!UltimateReady || !CanAct || comboIndex >= 0)
            {
                return false;
            }
            UltimateGauge = 0f;
            float atk = (job != null ? job.attack : 12f) * damageScale;
            Color color = job != null ? job.color : new Color(0.6f, 1f, 0.95f);
            controller.LockMovement(0.8f);
            if (animDriver != null)
            {
                SkillDefinition s0 = SkillAt(0);
                animDriver.PlayAction(s0 != null ? s0.animation : "Spell_Simple_Shoot", 0.8f);
            }
            // 8m まわりの敵に大きな傷＋吹き飛ばし。味方は少し回復して、1秒だけ傷を受けない
            AreaHit(transform.position, 8f, atk * 4f, Vector3.up * 10f, color);
            foreach (HealthComponent h in AlliesNear(10f))
            {
                h.Heal(h.Max * 0.25f);
            }
            var own = GetComponent<HealthComponent>();
            if (own != null)
            {
                own.SetInvulnerable(1.2f);
            }
            SkillVfx.Ring(transform.position, 8f, color, 0.9f);
            GameFeel.HitStop(0.12f);
            GameFeel.Shake(0.35f, 0.3f);
            GameFeel.FovKick(-8f, 0.5f);
            AudioService.Play(SoundId.WindBlade, transform.position);
            PlayVoiceLine(VoiceScene.Special);
            Ultimate?.Invoke();
            return true;
        }

        /// <summary>技を使ったとき（枠の番号 0/1, 技）。</summary>
        public event Action<int, SkillDefinition> SkillUsed;

        // ── 役職に合わせた中身（設計図 第9版 第2章）。job が無いときは、今までどおり剣＋風の刃 ──
        private JobDefinition job;
        private readonly SkillDefinition[] skills = new SkillDefinition[2];
        private readonly float[] skillReadyAt = new float[2];
        private float damageScale = 1f;
        private float energyGainScale = 1f;
        private float nextBoltTime;
        private int boltChain;

        public JobDefinition Job => job;

        private string JobId => job != null ? job.id : "swordsman";

        /// <summary>会心のくじを引き、当たれば量に倍率をかける。</summary>
        private float RollCrit(float damage, bool force, out bool crit)
        {
            crit = CritRoll.Roll(JobId, force);
            return crit ? damage * CritRoll.Multiplier(JobId) : damage;
        }

        /// <summary>飛び道具に会心のくじを引く。</summary>
        private void CritProjectile(Projectile p)
        {
            if (p != null && CritRoll.Roll(JobId, false)) p.MakeCrit(CritRoll.Multiplier(JobId));
        }

        /// <summary>会心の見た目：白い星の光（短い）・輪の衝撃波・強めの止めとゆれ。</summary>
        internal static void CritFlash(Vector3 point)
        {
            SkillVfx.Ring(point, 1.4f, new Color(1f, 0.95f, 0.7f), 0.25f);
            SkillVfx.Ring(point + Vector3.up * 0.1f, 0.7f, Color.white, 0.12f);
        }
        public SkillDefinition SkillAt(int slot) => slot >= 0 && slot < 2 ? skills[slot] : null;

        /// <summary>技の残りの待ち時間（秒）。</summary>
        public float CooldownLeft(int slot) => slot >= 0 && slot < 2 ? Mathf.Max(0f, skillReadyAt[slot] - Time.time) : 0f;

        /// <summary>役職・技・攻撃の倍率を入れる（BuildApplier から）。</summary>
        public void SetLoadout(JobDefinition newJob, SkillDefinition[] newSkills, float newDamageScale)
        {
            job = newJob;
            for (int i = 0; i < 2; i++)
            {
                skills[i] = newSkills != null && i < newSkills.Length ? newSkills[i] : null;
            }
            damageScale = Mathf.Max(0.1f, newDamageScale);
            energyGainScale = job != null && job.passive == PassiveKind.FastEnergy ? 1.5f : 1f;
            ApplyComboFor(job);
            comboIndex = -1;
            charging = false;
            arrowCharging = false;
            EndSpeedBoost();
        }

        /// <summary>役職に合わせて、連続攻撃の中身（動き・傷・当たる時刻）を決める。シーンに保存された古い値に頼らない。</summary>
        private void ApplyComboFor(JobDefinition j)
        {
            if (j != null && j.basicAttack == BasicAttackKind.ShieldBash)
            {
                // Shield_Bash は24コマ（30コマ/秒）で、当たりは10コマ目＝0.33秒
                string anim = j.basicAnimations != null && j.basicAnimations.Length > 0 ? j.basicAnimations[0] : "Shield_Bash";
                combo[0] = new ComboStep { animation = anim, damage = 9f, hitDelay = 0.33f, duration = 0.8f };
                combo[1] = new ComboStep { animation = anim, damage = 12f, hitDelay = 0.33f, duration = 0.8f };
                combo[2] = combo[1];
                return;
            }
            // 新しい剣の動き（A・B は5コマ目＝0.17秒、C は8コマ目＝0.27秒で当たる）
            combo[0] = new ComboStep { animation = "Sword_Combo_A_v2", damage = 10f, hitDelay = 0.17f, duration = 0.45f };
            combo[1] = new ComboStep { animation = "Sword_Combo_B_v2", damage = 10f, hitDelay = 0.17f, duration = 0.45f };
            combo[2] = new ComboStep { animation = "Sword_Combo_C_v2", damage = 18f, hitDelay = 0.27f, duration = 0.65f };
            if (j != null && j.basicAnimations != null && j.basicAnimations.Length >= combo.Length && j.basicAttack == BasicAttackKind.SwordCombo)
            {
                for (int i = 0; i < combo.Length; i++)
                {
                    combo[i].animation = j.basicAnimations[i];
                }
            }
        }

        /// <summary>つながる段の数（剣は3、盾は2）。</summary>
        private int ComboLength => BasicKind == BasicAttackKind.ShieldBash ? 2 : combo.Length;

        private BasicAttackKind BasicKind => job != null ? job.basicAttack : BasicAttackKind.SwordCombo;

        public float Energy { get; private set; }
        public float MaxEnergy => maxEnergy;
        public float BladeCost => bladeCost;
        public bool IsAttacking => comboIndex >= 0;
        public int ComboIndex => comboIndex;
        public bool IsCharging => charging;
        /// <summary>ためた割合（0〜1。1でため攻撃になる）。</summary>
        public float ChargeRatio => charging ? Mathf.Clamp01((Time.time - chargeStart) / chargeTime) : 0f;

        public void Configure(PlayerController newController, PlayerAnimationDriver newDriver)
        {
            controller = newController;
            animDriver = newDriver;
        }

        private void Start()
        {
            if (Camera.main != null)
            {
                aimCamera = Camera.main.transform;
            }
        }

        /// <summary>試験用：風の力を足す。</summary>
        public void AddEnergy(float amount)
        {
            Energy = Mathf.Clamp(Energy + amount, 0f, maxEnergy);
        }

        private void GainEnergy(float amount) => AddEnergy(amount * energyGainScale);

        private bool CanAct => controller != null && (controller.State == MoveState.Ground || controller.State == MoveState.Air);

        private void Update()
        {
            if (controller == null)
            {
                return;
            }
            PlayerInputReader input = controller.Input;

            if (arrowCharging)
            {
                UpdateArrowCharge(input);
            }
            if (speedBoostUntil > 0f && Time.time >= speedBoostUntil)
            {
                EndSpeedBoost();
            }

            if (comboIndex >= 0)
            {
                UpdateCombo(input);
            }
            else if (arrowCharging)
            {
                // 弓を引いている間は、ほかの攻撃を始めない
            }
            else if (charging)
            {
                // 押している間はためる。離したとき、0.8秒に届いていればため攻撃、届かなければ1段目。
                if (!CanAct)
                {
                    charging = false;
                }
                else if (input.AttackHeld && ChargeRatio > 0.2f && animDriver != null)
                {
                    animDriver.PlayLoopIfExists("Hero_Charge_Loop");
                }
                else if (!input.AttackHeld)
                {
                    charging = false;
                    if (Time.time - chargeStart >= chargeTime)
                    {
                        StartCharge();
                    }
                    else
                    {
                        StartStep(0);
                    }
                }
            }
            else if (input.AttackPressed && CanAct)
            {
                switch (BasicKind)
                {
                    case BasicAttackKind.WindBolt:
                        FireBolt();
                        break;
                    case BasicAttackKind.StaffStrike:
                    case BasicAttackKind.ShieldBash:
                        StartStep(0);
                        break;
                    case BasicAttackKind.ArrowShot:
                        arrowCharging = true;
                        arrowChargeStart = Time.time;
                        break;
                    default:
                        charging = true;
                        chargeStart = Time.time;
                        break;
                }
            }

            if (input.AbilityPressed && CanAct && comboIndex < 0)
            {
                if (job == null)
                {
                    TryWindBlade();
                }
                else
                {
                    TryUseSkill(0);
                }
            }
            if (input.UltimatePressed)
            {
                TryUseUltimate();
            }
            if (input.Skill2Pressed && CanAct && comboIndex < 0 && job != null)
            {
                TryUseSkill(1);
            }
        }

        /// <summary>技を使う（風の力と待ち時間を見て）。使えたら true。仲間のAIからも呼ぶ。</summary>
        public bool TryUseSkill(int slot)
        {
            SkillDefinition skill = SkillAt(slot);
            if (skill == null || Time.time < skillReadyAt[slot] || Energy < skill.energyCost || !CanAct || comboIndex >= 0)
            {
                return false;
            }
            Energy -= skill.energyCost;
            skillReadyAt[slot] = Time.time + skill.cooldown;
            Vector3 dir = AimDirection();
            FaceTowards(dir);
            bool support = skill.kind == SkillKind.HealWind || skill.kind == SkillKind.GuardWind || skill.kind == SkillKind.WindWall
                || skill.kind == SkillKind.CallVoice || skill.kind == SkillKind.WindStep;
            float power = skill.power * (support ? 1f : damageScale);
            switch (skill.kind)
            {
                case SkillKind.WindBlade:
                    FireWindBlade(dir, power, skill.color);
                    break;
                case SkillKind.ChargeStrike:
                    StartCharge();
                    chargePower = power;
                    break;
                case SkillKind.Gust:
                    AreaHit(transform.position + dir * 2f, skill.radius, power, dir * 3f + Vector3.up * 11f, skill.color);
                    break;
                case SkillKind.Vortex:
                    AreaHit(transform.position, skill.radius, power, Vector3.up * 4f, skill.color);
                    break;
                case SkillKind.HealWind:
                    foreach (HealthComponent h in AlliesNear(skill.radius))
                    {
                        h.Heal(power);
                    }
                    SkillVfx.Ring(transform.position, skill.radius, skill.color, 0.6f);
                    break;
                case SkillKind.GuardWind:
                    foreach (HealthComponent h in AlliesNear(skill.radius))
                    {
                        h.SetGuard(1f - Mathf.Clamp01(skill.power), skill.duration);
                    }
                    SkillVfx.Ring(transform.position, skill.radius, skill.color, 0.6f);
                    break;
                case SkillKind.WindWall:
                    // 前 2.5m に、幅 5m・高さ 3m の壁（効く時間は skill.duration）
                    WindWall.Spawn(transform.position + new Vector3(dir.x, 0f, dir.z).normalized * 2.5f, dir, Team.Player, skill.duration, skill.radius, 3f, skill.color);
                    SkillVfx.Ring(transform.position + dir * 2.5f, 1.5f, skill.color, 0.5f);
                    break;
                case SkillKind.CallVoice:
                    CallVoice(skill);
                    break;
                case SkillKind.TripleArrow:
                    StartCoroutine(ReleaseArrowsAfter(skill.animationTime * 0.55f, dir, power, 3, 12f, false, skill.color));
                    break;
                case SkillKind.WindStep:
                    StartCoroutine(HopBack(dir, skill));
                    break;
            }
            if (skill.kind != SkillKind.ChargeStrike)
            {
                controller.LockMovement(skill.animationTime * 0.8f);
                if (animDriver != null)
                {
                    animDriver.PlayAction(skill.animation, skill.animationTime);
                }
                AudioService.Play(SoundId.WindBlade, transform.position);
                PlayVoiceLine(skill.kind == SkillKind.HealWind ? VoiceScene.Heal : VoiceScene.Skill);
            }
            SkillUsed?.Invoke(slot, skill);
            return true;
        }

        private float chargePower = -1f;

        /// <summary>狙う向き：AIはAIの向き、人はカメラの向き。</summary>
        private Vector3 AimDirection()
        {
            PlayerInputReader input = controller.Input;
            if (input != null && input.IsVirtual)
            {
                if (input.VirtualAim.HasValue && input.VirtualAim.Value.sqrMagnitude > 0.01f)
                {
                    return input.VirtualAim.Value.normalized;
                }
                return transform.forward;
            }
            if (aimCamera != null)
            {
                Vector3 camFlat = aimCamera.forward;
                camFlat.y = Mathf.Clamp(camFlat.y, -0.3f, 0.3f);
                return camFlat.normalized;
            }
            return transform.forward;
        }

        private void FaceTowards(Vector3 dir)
        {
            Vector3 face = new Vector3(dir.x, 0f, dir.z);
            if (face.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(face);
            }
        }

        private void FireWindBlade(Vector3 dir, float damage, Color color)
        {
            Projectile p = Projectile.Spawn(transform.position + Vector3.up * 1.2f + dir * 0.8f, dir, Team.Player, damage,
                bladeSpeed, 0.6f, 2f, true, color, new Vector3(2.2f, 0.15f, 0.8f));
            p.OnHit = PushOnHit(dir);
            CritProjectile(p);
        }

        /// <summary>風の刃：当たった敵を押し飛ばす（崖の縁なら落ちる＝吹き落とし）。</summary>
        private static Action<IDamageable> PushOnHit(Vector3 dir)
        {
            Vector3 flat = new Vector3(dir.x, 0f, dir.z).normalized;
            return target =>
            {
                if (target is Component c && c.TryGetComponent(out Enemies.EnemyBrain brain))
                {
                    brain.Launch(flat * 7f + Vector3.up * 4f);
                }
            };
        }

        /// <summary>魔法使いの通常の攻撃：風の弾（3発まで連続、そのあと少し休む）。</summary>
        private void FireBolt()
        {
            if (Time.time < nextBoltTime)
            {
                return;
            }
            boltChain = Time.time - nextBoltTime < 0.4f ? boltChain + 1 : 1;
            nextBoltTime = Time.time + (boltChain >= 3 ? 0.9f : 0.28f);
            if (boltChain >= 3)
            {
                boltChain = 0;
            }
            Vector3 dir = AimDirection();
            FaceTowards(dir);
            controller.LockMovement(0.2f);
            if (animDriver != null)
            {
                animDriver.PlayAction(job != null && job.basicAnimations.Length > 0 ? job.basicAnimations[0] : "Spell_Simple_Shoot", 0.3f);
            }
            AudioService.Play(SoundId.WindBlade, transform.position);
            Projectile p = Projectile.Spawn(transform.position + Vector3.up * 1.3f + dir * 0.7f, dir, Team.Player, 8f * damageScale,
                28f, 0.35f, 1.2f, false, new Color(0.55f, 0.75f, 1f), new Vector3(0.35f, 0.35f, 0.6f));
            p.OnHit = _ => GainEnergy(energyPerHit);
            CritProjectile(p);
        }

        // ───────── 弓使い ─────────
        private bool arrowCharging;
        private float arrowChargeStart;
        private float nextArrowTime;
        private const float ArrowFullCharge = 0.7f;

        /// <summary>弓を引いている間：離したら放つ（0.7秒以上ためたら、つらぬく強い矢）。</summary>
        private void UpdateArrowCharge(PlayerInputReader input)
        {
            if (!CanAct)
            {
                arrowCharging = false;
                return;
            }
            if (input.AttackHeld)
            {
                return;
            }
            arrowCharging = false;
            if (Time.time < nextArrowTime)
            {
                return;
            }
            bool full = Time.time - arrowChargeStart >= ArrowFullCharge;
            nextArrowTime = Time.time + (full ? 0.9f : 0.55f);
            Vector3 dir = AimDirection();
            FaceTowards(dir);
            controller.LockMovement(0.4f);
            const float shootAnimTime = 0.9f;   // Player_Bow_Shoot は27コマ。矢を放つのは15コマ目＝0.5秒
            if (animDriver != null)
            {
                animDriver.PlayAction("Player_Bow_Shoot", shootAnimTime);
            }
            float damage = (full ? 17f : 10f) * damageScale;
            StartCoroutine(ReleaseArrowsAfter(0.5f, dir, damage, 1, 0f, full, full ? new Color(0.65f, 0.9f, 1f) : new Color(0.9f, 0.95f, 1f)));
        }

        /// <summary>指定の時間のあと、矢を放つ（弓を引く動きの「放つ」の瞬間に合わせる）。count が 2 以上なら、spread 度ずつ扇に広げる。</summary>
        private System.Collections.IEnumerator ReleaseArrowsAfter(float delay, Vector3 dir, float damage, int count, float spread, bool pierce, Color color)
        {
            yield return new WaitForSeconds(delay);
            if (this == null || controller == null || controller.State == MoveState.Dead)
            {
                yield break;
            }
            AudioService.Play(SoundId.ArrowShoot, transform.position);
            Vector3 origin = transform.position + Vector3.up * 1.3f + new Vector3(dir.x, 0f, dir.z).normalized * 0.7f;
            for (int i = 0; i < count; i++)
            {
                float angle = count == 1 ? 0f : (i - (count - 1) * 0.5f) * spread;
                Vector3 d = Quaternion.AngleAxis(angle, Vector3.up) * dir;
                Projectile p = Projectile.Spawn(origin, d, Team.Player, damage, 40f, 0.25f, 1.6f, pierce, color, new Vector3(0.1f, 0.1f, 0.9f));
                p.OnHit = _ => GainEnergy(energyPerHit);
                CritProjectile(p);
            }
        }

        // ───────── 盾使い・弓使いの技 ─────────
        /// <summary>呼びの声：まわりの敵が、しばらく自分を狙う。</summary>
        private void CallVoice(SkillDefinition skill)
        {
            var member = GetComponent<Party.PartyMember>();
            if (member != null)
            {
                member.Taunt(Mathf.Max(1f, skill.duration));
            }
            SkillVfx.Ring(transform.position, skill.radius, skill.color, 0.7f);
            GameFeel.Shake(0.1f, 0.15f);
        }

        private float speedBoostUntil;
        private float speedBoostScale = 1f;

        private void EndSpeedBoost()
        {
            if (speedBoostUntil > 0f && controller != null && speedBoostScale > 0f)
            {
                controller.SpeedScale /= speedBoostScale;
            }
            speedBoostUntil = 0f;
            speedBoostScale = 1f;
        }

        /// <summary>風足：後ろへ 4m 跳び、skill.duration 秒のあいだ足が 1.4倍 になる。</summary>
        private System.Collections.IEnumerator HopBack(Vector3 aim, SkillDefinition skill)
        {
            if (speedBoostUntil <= 0f && controller != null)
            {
                speedBoostScale = 1.4f;
                controller.SpeedScale *= speedBoostScale;
            }
            speedBoostUntil = Time.time + Mathf.Max(1f, skill.duration);
            Vector3 back = -new Vector3(aim.x, 0f, aim.z).normalized;
            var body = GetComponent<CharacterController>();
            const float hopTime = 0.25f;
            controller.LockMovement(hopTime);
            float t = 0f;
            while (t < hopTime && body != null && body.enabled)
            {
                t += Time.deltaTime;
                body.Move(back * (4f / hopTime) * Time.deltaTime);
                yield return null;
            }
        }

        /// <summary>まわりの敵に当てて、吹き飛ばす（突風・風の渦）。</summary>
        private void AreaHit(Vector3 center, float radius, float damage, Vector3 launch, Color color)
        {
            SkillVfx.Ring(center, radius, color, 0.5f);
            Collider[] cols = Physics.OverlapSphere(center + Vector3.up, radius, ~0, QueryTriggerInteraction.Ignore);
            var done = new System.Collections.Generic.HashSet<IDamageable>();
            damage = RollCrit(damage, false, out bool areaCrit);
            foreach (Collider c in cols)
            {
                var target = c.GetComponentInParent<IDamageable>();
                if (target == null || target.Team == Team.Player || !done.Add(target))
                {
                    continue;
                }
                if (target.TakeDamage(new DamageInfo(damage, Team.Player, c.ClosestPoint(center), areaCrit)))
                {
                    if (areaCrit) CritFlash(c.ClosestPoint(center));
                    HitLanded?.Invoke(target);
                    if (target is Component comp && comp.TryGetComponent(out Enemies.EnemyBrain brain))
                    {
                        Vector3 away = comp.transform.position - center;
                        away.y = 0f;
                        brain.Launch(launch + away.normalized * 2f);
                    }
                }
            }
            GameFeel.Shake(0.15f, 0.15f);
        }

        /// <summary>近くの味方（倒れていない）。</summary>
        private System.Collections.Generic.IEnumerable<HealthComponent> AlliesNear(float radius)
        {
            var roster = Party.PartyRoster.Members;
            if (roster.Count == 0)
            {
                var self = GetComponent<HealthComponent>();
                if (self != null)
                {
                    yield return self;
                }
                yield break;
            }
            foreach (Party.PartyMember m in roster)
            {
                if (m != null && m.Health != null && !m.Health.IsDead && Vector3.Distance(m.transform.position, transform.position) <= radius)
                {
                    yield return m.Health;
                }
            }
        }

        /// <summary>ため攻撃：3段目の動きで、強い1撃。ここで連撃は終わる。</summary>
        private void StartCharge()
        {
            comboIndex = combo.Length - 1;
            chargeAttack = true;
            ComboStep step = combo[comboIndex];
            stepStart = Time.time;
            stepEnd = Time.time + step.duration;
            hitDone = false;
            queued = false;
            controller.LockMovement(step.duration * 0.8f);
            if (animDriver != null)
            {
                // ため攻撃を放つ動き（当たりは6コマ目＝0.2秒。3段目の当たり 0.25秒とほぼ同じ）
                animDriver.PlayAction(animDriver.HasState("Hero_Charge_Release") ? "Hero_Charge_Release" : step.animation, step.duration);
            }
            AudioService.Play(SoundId.SwordSwing3, transform.position);
        }

        /// <summary>この主人公・仲間の声（素材が無ければ数えるだけ）。</summary>
        public void PlayVoiceLine(VoiceScene scene)
        {
            var member = GetComponent<SkyCrossing.Party.PartyMember>();
            string who = member != null && !string.IsNullOrEmpty(member.MemberId) ? member.MemberId : "hero";
            AudioService.PlayVoice(who, scene, transform.position, member != null && !member.IsControlled);
        }

        private void StartStep(int index)
        {
            chargeAttack = false;
            comboIndex = index;
            ComboStep step = combo[index];
            stepStart = Time.time;
            stepEnd = Time.time + step.duration;
            hitDone = false;
            queued = false;
            controller.LockMovement(step.duration * 0.8f);
            if (animDriver != null)
            {
                string clip = step.animation;
                // 役職データに古い名前（Sword_Regular_A/B/C）が残っていても、新しい剣の動きがあればそちらを流す
                if (clip.StartsWith("Sword_Regular_") && clip.Length == 15)
                {
                    string v2 = "Sword_Combo_" + clip[14] + "_v2";
                    if (animDriver.HasState(v2))
                    {
                        clip = v2;
                    }
                }
                if (!animDriver.HasState(clip))
                {
                    clip = index == 0 ? "Sword_Regular_A" : index == 1 ? "Sword_Regular_B" : "Sword_Regular_C";
                }
                animDriver.PlayAction(clip, step.duration);
            }
            PlayVoiceLine(VoiceScene.Attack);
            AudioService.Play(index == 0 ? SoundId.SwordSwing1 : index == 1 ? SoundId.SwordSwing2 : SoundId.SwordSwing3, transform.position);
        }

        private void UpdateCombo(PlayerInputReader input)
        {
            ComboStep step = combo[comboIndex];
            if (!hitDone && Time.time - stepStart >= step.hitDelay)
            {
                hitDone = true;
                float dmg = chargeAttack ? (chargePower > 0f ? chargePower : chargeDamage * damageScale) : step.damage * damageScale;
                if (BasicKind == BasicAttackKind.StaffStrike && !chargeAttack)
                {
                    dmg = 7f * damageScale;
                }
                DoHit(dmg);
                chargePower = -1f;
            }
            if (input.AttackPressed && Time.time - stepStart >= step.hitDelay)
            {
                queued = true;
            }
            if (Time.time >= stepEnd)
            {
                bool inWindow = Time.time - stepEnd <= comboWindow;
                bool canChain = (BasicKind == BasicAttackKind.SwordCombo || BasicKind == BasicAttackKind.ShieldBash) && !chargeAttack;
                if (queued && inWindow && canChain && comboIndex + 1 < ComboLength && CanAct)
                {
                    StartStep(comboIndex + 1);
                }
                else if (!inWindow || !canChain || comboIndex + 1 >= ComboLength || !CanAct)
                {
                    comboIndex = -1;
                }
            }
        }

        private void DoHit(float damage)
        {
            Vector3 center = transform.position + Vector3.up * 1f + transform.forward * hitReach;
            Collider[] cols = Physics.OverlapSphere(center, chargeAttack ? chargeRadius : hitRadius, ~0, QueryTriggerInteraction.Ignore);
            var done = new System.Collections.Generic.HashSet<IDamageable>();
            bool any = false;
            damage = RollCrit(damage, chargeAttack, out bool crit);   // ため攻撃は必ず会心
            Vector3 critPoint = center;
            foreach (Collider c in cols)
            {
                var target = c.GetComponentInParent<IDamageable>();
                if (target == null || done.Contains(target))
                {
                    continue;
                }
                done.Add(target);
                if (target.Team == Team.Player)
                {
                    continue;
                }
                if (target.TakeDamage(new DamageInfo(damage, Team.Player, c.ClosestPoint(center), crit)))
                {
                    critPoint = c.ClosestPoint(center);
                    GainEnergy(energyPerHit);
                    HitLanded?.Invoke(target);
                    any = true;
                    if (BasicKind == BasicAttackKind.ShieldBash && !chargeAttack && target is Component hitComp && hitComp.TryGetComponent(out Enemies.EnemyBrain bashed))
                    {
                        // 盾で押す：敵の構えを崩して、少し後ろへ（2撃目は大きく）
                        bashed.Launch(transform.forward * (comboIndex == 0 ? 3.5f : 6f) + Vector3.up * 2f);
                    }
                }
            }
            if (any)
            {
                AudioService.Play(SoundId.SwordHit, center);
                bool finisher = comboIndex == combo.Length - 1;
                GameFeel.HitStop(chargeAttack ? 0.13f : crit ? 0.08f : finisher ? 0.09f : 0.05f);
                GameFeel.Shake(chargeAttack ? 0.28f : crit ? 0.15f : finisher ? 0.18f : 0.08f, 0.15f);
                if (crit) CritFlash(critPoint);
            }
        }

        private void TryWindBlade()
        {
            if (Time.time < nextBladeTime || Energy < bladeCost)
            {
                return;
            }
            Energy -= bladeCost;
            nextBladeTime = Time.time + bladeCooldown;

            Vector3 dir = transform.forward;
            if (aimCamera != null)
            {
                Vector3 camFlat = aimCamera.forward;
                camFlat.y = Mathf.Clamp(camFlat.y, -0.3f, 0.3f);
                dir = camFlat.normalized;
                Vector3 face = new Vector3(dir.x, 0f, dir.z);
                if (face.sqrMagnitude > 0.01f)
                {
                    transform.rotation = Quaternion.LookRotation(face);
                }
            }
            controller.LockMovement(0.35f);
            AudioService.Play(SoundId.WindBlade, transform.position);
            if (animDriver != null)
            {
                animDriver.PlayAction("Spell_Simple_Shoot", 0.45f);
            }
            CritProjectile(Projectile.Spawn(transform.position + Vector3.up * 1.2f + dir * 0.8f, dir, Team.Player, bladeDamage,
                bladeSpeed, 0.6f, 2f, true, new Color(0.6f, 1f, 0.95f), new Vector3(2.2f, 0.15f, 0.8f)));
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position + Vector3.up + transform.forward * hitReach, hitRadius);
        }
    }
}
