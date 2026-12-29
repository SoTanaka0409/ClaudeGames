using System;
using UnityEngine;

namespace SkyCrossing.Core
{
    /// <summary>
    /// 体力。攻撃を受けて減り、0 になると倒れる。
    /// 回避の無敵時間など、一時的に攻撃を受けない状態も持つ。
    /// </summary>
    public sealed class HealthComponent : MonoBehaviour, IDamageable
    {
        [SerializeField] private Team team = Team.Enemy;
        [SerializeField, Min(1f)] private float maxHealth = 100f;

        private float invulnerableUntil;
        private float guardScale = 1f;
        private float guardUntil;

        /// <summary>受ける傷の倍率（役職の守りから決まる。1 で そのまま）。</summary>
        public float DamageTakenScale { get; set; } = 1f;

        /// <summary>守りの風などで、傷を減らしているか。</summary>
        public bool IsGuarded => Time.time < guardUntil;

        /// <summary>回復したとき（戻した量）。</summary>
        public event Action<float> Healed;

        /// <summary>体力が変わったとき（今の値, 上限）。</summary>
        public event Action<float, float> HealthChanged;

        /// <summary>攻撃を受けたとき。</summary>
        public event Action<DamageInfo> Damaged;

        /// <summary>倒れたとき。</summary>
        public event Action Died;

        /// <summary>どの体力でも、傷を受けた（受けた量, 中身, 受けた物）。ダメージの数字が聞く。</summary>
        public static event Action<HealthComponent, float, DamageInfo> AnyDamaged;

        /// <summary>どの体力でも、回復した（戻した量, 受けた物）。</summary>
        public static event Action<HealthComponent, float> AnyHealed;

        public Team Team => team;
        public float Current { get; private set; }
        public float Max => maxHealth;
        public bool IsDead => Current <= 0f;
        public bool IsInvulnerable => Time.time < invulnerableUntil;

        private void Awake()
        {
            Current = maxHealth;
        }

        /// <summary>シーンを組む道具から、側と上限を決める。</summary>
        public void Configure(Team newTeam, float newMax)
        {
            team = newTeam;
            maxHealth = Mathf.Max(1f, newMax);
            Current = maxHealth;
        }

        /// <summary>しばらく攻撃を受けないようにする（回避など）。</summary>
        public void SetInvulnerable(float seconds)
        {
            invulnerableUntil = Mathf.Max(invulnerableUntil, Time.time + Mathf.Max(0f, seconds));
        }

        /// <summary>上限を変える（役職を変えたとき）。keepRatio なら、今の割合を保つ。</summary>
        public void SetMax(float newMax, bool keepRatio)
        {
            float ratio = maxHealth > 0f ? Current / maxHealth : 1f;
            maxHealth = Mathf.Max(1f, newMax);
            Current = keepRatio ? Mathf.Clamp(maxHealth * ratio, IsDead ? 0f : 1f, maxHealth) : maxHealth;
            HealthChanged?.Invoke(Current, maxHealth);
        }

        /// <summary>しばらく、受ける傷に scale をかける（守りの風）。</summary>
        public void SetGuard(float scale, float seconds)
        {
            guardScale = Mathf.Clamp(scale, 0f, 1f);
            guardUntil = Time.time + Mathf.Max(0f, seconds);
        }

        /// <summary>体力を戻す。倒れているときは戻さない（起こすのは Revive）。戻した量を返す。</summary>
        public float Heal(float amount)
        {
            if (IsDead || amount <= 0f)
            {
                return 0f;
            }
            float before = Current;
            Current = Mathf.Min(maxHealth, Current + amount);
            float healed = Current - before;
            if (healed > 0f)
            {
                Healed?.Invoke(healed);
                AnyHealed?.Invoke(this, healed);
                HealthChanged?.Invoke(Current, maxHealth);
            }
            return healed;
        }

        /// <summary>倒れた状態から起こす（上限に ratio をかけた体力で）。</summary>
        public void Revive(float ratio)
        {
            if (!IsDead)
            {
                return;
            }
            Current = Mathf.Max(1f, maxHealth * Mathf.Clamp01(ratio));
            HealthChanged?.Invoke(Current, maxHealth);
        }

        public bool TakeDamage(in DamageInfo info)
        {
            if (IsDead || IsInvulnerable || info.Source == team || info.Amount <= 0f)
            {
                return false;
            }

            float amount = info.Amount * DamageTakenScale * (IsGuarded ? guardScale : 1f);
            Current = Mathf.Max(0f, Current - amount);
            Damaged?.Invoke(info);
            AnyDamaged?.Invoke(this, amount, info);
            HealthChanged?.Invoke(Current, maxHealth);
            if (IsDead)
            {
                Died?.Invoke();
            }
            return true;
        }

        /// <summary>体力を上限まで戻す（再開のとき）。</summary>
        public void RestoreFull()
        {
            Current = maxHealth;
            HealthChanged?.Invoke(Current, maxHealth);
        }
    }
}
