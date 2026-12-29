using UnityEngine;

namespace SkyCrossing.Data
{
    /// <summary>役職＋武器から出す、実際の数値。装備画面の「変える前→変えた後」にも使う。</summary>
    public readonly struct StatBlock
    {
        public readonly float MaxHealth;
        public readonly float Attack;
        public readonly float Defense;
        public readonly float RunSpeed;

        public StatBlock(float maxHealth, float attack, float defense, float runSpeed)
        {
            MaxHealth = maxHealth;
            Attack = attack;
            Defense = defense;
            RunSpeed = runSpeed;
        }

        /// <summary>剣士の攻撃 12 を「1倍」とした、攻撃の倍率。</summary>
        public float DamageScale => Mathf.Max(0.1f, Attack / 12f);

        /// <summary>受ける傷の倍率（守り 10 で約 0.8 倍）。</summary>
        public float DamageTakenScale => 40f / (40f + Mathf.Max(0f, Defense));

        /// <summary>得意でない武器を持つと、攻撃が 2割 下がる。</summary>
        public const float OffWeaponPenalty = 0.8f;

        public static StatBlock Compute(JobDefinition job, WeaponDefinition weapon)
        {
            if (job == null)
            {
                return new StatBlock(100f, 10f, 0f, 6f);
            }
            float atk = job.attack;
            float def = job.defense;
            float spd = job.runSpeed;
            if (weapon != null)
            {
                atk += weapon.attackBonus;
                def += weapon.defenseBonus;
                spd += weapon.speedBonus;
                if (weapon.kind != job.preferredWeapon)
                {
                    atk *= OffWeaponPenalty;
                }
            }
            return new StatBlock(job.maxHealth, Mathf.Max(1f, atk), Mathf.Max(0f, def), Mathf.Max(2f, spd));
        }
    }
}
