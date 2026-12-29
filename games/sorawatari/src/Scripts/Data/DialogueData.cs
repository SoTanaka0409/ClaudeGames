using UnityEngine;

namespace SkyCrossing.Data
{
    /// <summary>会話の行（短い文の並び）。</summary>
    [CreateAssetMenu(menuName = "SkyCrossing/Dialogue Data")]
    public sealed class DialogueData : ScriptableObject
    {
        public string speaker = "村の長";
        [TextArea] public string[] lines = { };
    }
}
