using UnityEngine;

namespace SkyCrossing.Data
{
    /// <summary>技の表（1技＝1ファイル）。</summary>
    [CreateAssetMenu(menuName = "SkyCrossing/Party/Skill", fileName = "Skill_")]
    public sealed class SkillDefinition : ScriptableObject
    {
        public string id = "wind_blade";
        public string displayName = "風の刃";
        [TextArea] public string description;
        public SkillKind kind = SkillKind.WindBlade;

        [Header("数値")]
        [Tooltip("使う風の力")]
        public float energyCost = 25f;
        [Tooltip("待ち時間（秒）")]
        public float cooldown = 3f;
        [Tooltip("威力（攻撃の技は傷の量、回復は戻す量、守りは傷を減らす割合 0〜1）")]
        public float power = 20f;
        public float radius = 3f;
        [Tooltip("効く時間（秒。守りの風など）")]
        public float duration;

        [Header("見た目")]
        public string animation = "Spell_Simple_Shoot";
        public float animationTime = 0.45f;
        public Color color = new Color(0.6f, 1f, 0.95f);
    }
}
