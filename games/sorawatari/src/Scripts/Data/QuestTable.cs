using System;
using System.Collections.Generic;
using UnityEngine;

namespace SkyCrossing.Data
{
    /// <summary>クエストの1段（P5）：今やること・場所・終わる条件・終わったときの出来事。</summary>
    [Serializable]
    public sealed class QuestStepData
    {
        [Tooltip("画面に出す、今やること（1行）")] public string text;
        [Tooltip("コンパスに出す短い名前")] public string label;
        [Tooltip("目的の場所")] public Vector3 position;
        [Tooltip("着いたとみなす半径（m）")] public float radius = 10f;
        [Tooltip("これを名前に持つ物の下の敵をすべて倒すと終わり（空なら、場所に着くと終わり）")] public string enemyRootName;
        [Tooltip("場所を指さない段")] public bool noTarget;
        [Tooltip("この段が終わったときに流れる会話（空なら無し）")] public DialogueData dialogueOnDone;
        [Tooltip("この段が終わったときに立てる旗の名前（風の道の開放などのきっかけ。空なら無し）")] public string flagOnDone;
    }

    /// <summary>クエスト1つ（本筋かわき道か、段の並び）。</summary>
    [Serializable]
    public sealed class QuestEntry
    {
        public string id;
        public string title;
        [Tooltip("本筋は1本道。わき道は、受けなくてもクリアできる")] public bool isMain = true;
        public List<QuestStepData> steps = new List<QuestStepData>();
    }

    /// <summary>クエストの表。1つずつ「段階の並び」で書く。</summary>
    public sealed class QuestTable : ScriptableObject
    {
        public List<QuestEntry> quests = new List<QuestEntry>();

        public QuestEntry Main
        {
            get
            {
                foreach (QuestEntry q in quests)
                {
                    if (q != null && q.isMain)
                    {
                        return q;
                    }
                }
                return null;
            }
        }
    }
}
