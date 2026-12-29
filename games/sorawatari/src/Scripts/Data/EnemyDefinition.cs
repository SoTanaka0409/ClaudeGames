using UnityEngine;

namespace SkyCrossing.Data
{
    /// <summary>敵1種類の数値（仕様書 第5章）。</summary>
    [CreateAssetMenu(menuName = "SkyCrossing/Enemy Definition")]
    public sealed class EnemyDefinition : ScriptableObject
    {
        public string displayName = "剣兵";
        public float maxHealth = 40f;
        public float damage = 12f;
        public float moveSpeed = 3.5f;
        public float aggroRange = 25f;
        public float attackRange = 1.8f;
        public float windup = 0.6f;
        public float recover = 0.8f;

        [Tooltip("true なら離れて矢を撃つ（弓兵）")]
        public bool isRanged;
        public float preferredDistance = 12f;
        public float projectileSpeed = 22f;
    }
}
