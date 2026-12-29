using UnityEngine;

namespace SkyCrossing.Data
{
    /// <summary>依頼1つ。</summary>
    [CreateAssetMenu(menuName = "SkyCrossing/Quest Definition")]
    public sealed class QuestDefinition : ScriptableObject
    {
        public string title = "陣地を解放せよ";
        [TextArea] public string objective = "東の大きな島の陣地を解放する";
        [TextArea] public string reportObjective = "村の長に報告する";
    }
}
