using UnityEngine;

namespace SkyCrossing.Core
{
    /// <summary>どちらの側か。味方どうしは攻撃が当たらない。</summary>
    public enum Team
    {
        Player,
        Enemy,
    }

    /// <summary>1回の攻撃の中身。</summary>
    public readonly struct DamageInfo
    {
        /// <summary>減らす体力の量。</summary>
        public readonly float Amount;

        /// <summary>攻撃した側。</summary>
        public readonly Team Source;

        /// <summary>当たった位置（演出用）。</summary>
        public readonly Vector3 HitPoint;

        /// <summary>会心の一撃か（数字と演出が変わる。量は、もう倍率がかかっている）。</summary>
        public readonly bool IsCrit;

        public DamageInfo(float amount, Team source, Vector3 hitPoint, bool isCrit = false)
        {
            Amount = Mathf.Max(0f, amount);
            Source = source;
            HitPoint = hitPoint;
            IsCrit = isCrit;
        }
    }

    /// <summary>攻撃を受けられるもの。</summary>
    public interface IDamageable
    {
        /// <summary>この物の側。</summary>
        Team Team { get; }

        /// <summary>もう倒れているか。</summary>
        bool IsDead { get; }

        /// <summary>攻撃を受ける。受け付けたら true。</summary>
        bool TakeDamage(in DamageInfo info);
    }
}
