using UnityEngine;

namespace SkyCrossing.Data
{
    /// <summary>
    /// 役職の表（1役職＝1ファイル）。新しい役職は、このファイルを1つ足すだけで増やせる。
    /// 数値は設計図 第9版 第2章の仮の値。
    /// </summary>
    [CreateAssetMenu(menuName = "SkyCrossing/Party/Job", fileName = "Job_")]
    public sealed class JobDefinition : ScriptableObject
    {
        public string id = "swordsman";
        public string displayName = "剣士";
        [TextArea] public string description;
        public Color color = new Color(1f, 0.55f, 0.2f);
        [Tooltip("見分けの色：マント（とうめい＝模型のまま）")] public Color outfitCape = Color.clear;
        [Tooltip("見分けの色：服（とうめい＝模型のまま）")] public Color outfitCloth = Color.clear;

        [Header("数値")]
        public float maxHealth = 120f;
        public float attack = 12f;
        public float defense = 10f;
        [Tooltip("走る速さ（秒速 m）。主人公の基準は 6")]
        public float runSpeed = 6f;

        [Header("戦い方")]
        public WeaponKind preferredWeapon = WeaponKind.Sword;
        public BasicAttackKind basicAttack = BasicAttackKind.SwordCombo;
        public PassiveKind passive = PassiveKind.None;
        [Tooltip("最初に入れておく技（2つの枠）")]
        public SkillDefinition[] defaultSkills = new SkillDefinition[2];
        public WeaponDefinition defaultWeapon;

        [Tooltip("技の枠に入れられる技（空なら、すべての技）")]
        public SkillDefinition[] learnableSkills = new SkillDefinition[0];

        [Header("動き（Unity の中の動きの名前）")]
        public string[] basicAnimations = { "Sword_Regular_A", "Sword_Regular_B", "Sword_Regular_C" };

        [Header("仲間のAI（設計図 第9版 3-2）")]
        [Tooltip("敵との、ちょうどよい距離（m）")]
        public float preferredRange = 1.6f;
        [Tooltip("この距離より近づかれたら下がる（0 なら下がらない）")]
        public float retreatRange = 0f;
    }
}
