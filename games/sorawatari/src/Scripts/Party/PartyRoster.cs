using System.Collections.Generic;
using UnityEngine;

namespace SkyCrossing.Party
{
    /// <summary>今いる仲間の名簿（敵が狙う相手を選ぶ・回復の技が届く相手を探す）。</summary>
    public static class PartyRoster
    {
        private static readonly List<PartyMember> members = new List<PartyMember>();

        public static IReadOnlyList<PartyMember> Members => members;

        internal static void Add(PartyMember m)
        {
            if (!members.Contains(m))
            {
                members.Add(m);
            }
        }

        internal static void Remove(PartyMember m) => members.Remove(m);

        /// <summary>敵から見て、狙う相手。近いほど、注意を引く剣士ほど選ばれやすい（剣士は距離を 0.6倍 に見る）。</summary>
        public static PartyMember PickTarget(Vector3 from)
        {
            PartyMember best = null;
            float bestScore = float.MaxValue;
            foreach (PartyMember m in members)
            {
                if (m == null || m.Health == null || m.Health.IsDead)
                {
                    continue;
                }
                float d = Vector3.Distance(from, m.transform.position);
                if (m.IsTaunting)
                {
                    d *= 0.6f;
                }
                if (m.IsShouting)
                {
                    d *= 0.2f;   // 呼びの声：ほかのだれよりも、まず自分へ
                }
                if (d < bestScore)
                {
                    bestScore = d;
                    best = m;
                }
            }
            return best;
        }
    }
}
