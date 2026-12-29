using UnityEngine;

namespace SkyCrossing.Data
{
    /// <summary>武器の表（1武器＝1ファイル）。</summary>
    [CreateAssetMenu(menuName = "SkyCrossing/Party/Weapon", fileName = "Weapon_")]
    public sealed class WeaponDefinition : ScriptableObject
    {
        public string id = "short_sword";
        public string displayName = "短い剣";
        [TextArea] public string description;
        public WeaponKind kind = WeaponKind.Sword;

        [Header("数値の増減")]
        public float attackBonus;
        public float defenseBonus;
        public float speedBonus;

        [Header("見た目")]
        [Tooltip("手に持たせる形（無ければ、色つきの簡単な棒で代わりにする）")]
        public GameObject model;
        public Color color = Color.gray;
        [Tooltip("持つ骨の名前")]
        public string handBone = "hand_r";

        [Header("もう片方の手・背中（槍と盾、弓と矢筒）")]
        [Tooltip("反対の手に持たせる形（盾など。無ければ付けない）")]
        public GameObject offhandModel;
        public string offhandBone = "hand_l";
        public Color offhandColor = Color.white;
        [Tooltip("背中に付ける形（矢筒など。無ければ付けない）")]
        public GameObject backModel;
        public string backBone = "spine_03";
    }
}
