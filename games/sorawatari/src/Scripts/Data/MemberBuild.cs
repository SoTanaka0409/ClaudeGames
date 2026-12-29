using System;
using System.Collections.Generic;
using UnityEngine;

namespace SkyCrossing.Data
{
    /// <summary>
    /// 1人分の「今の組み合わせ」（誰が・どの役職で・何を装備しているか）。
    /// 表（JobDefinition など）とは分けて、名前だけを持つ。保存（つづきから）にそのまま使える。
    /// </summary>
    [Serializable]
    public sealed class MemberBuild
    {
        public string memberId = "hero";
        public string jobId = "swordsman";
        public string weaponId = "short_sword";
        public string[] skillIds = { "wind_blade", "charge_strike" };

        public MemberBuild Clone()
        {
            return new MemberBuild { memberId = memberId, jobId = jobId, weaponId = weaponId, skillIds = (string[])skillIds.Clone() };
        }
    }

    /// <summary>3人分の組み合わせと、持ち物の一覧。</summary>
    [Serializable]
    public sealed class PartyBuild
    {
        public List<MemberBuild> members = new List<MemberBuild>();
        public List<string> ownedWeapons = new List<string>();

        public MemberBuild Member(string memberId) => members.Find(m => m.memberId == memberId);

        public string ToJson() => JsonUtility.ToJson(this, true);

        public static PartyBuild FromJson(string json) => JsonUtility.FromJson<PartyBuild>(json);
    }
}
