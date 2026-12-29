using System.Collections.Generic;
using SkyCrossing.Data;
using UnityEngine;

namespace SkyCrossing.Party
{
    /// <summary>
    /// パーティーの決まり（2026-12-28 作者の決定）：
    /// ・同じ役職は、パーティーの中で重ならない（2人目は、空いている役職に替える）。
    /// ・同じ見た目（同じ模型）のキャラは、パーティーに2人いない。
    /// 始めるとき・つづきから・切り替えのときに確かめる。
    /// </summary>
    public static class PartyRules
    {
        /// <summary>役職の重なりを直す。直した数を返す。</summary>
        public static int EnsureUniqueJobs(IReadOnlyList<PartyMember> members)
        {
            if (members == null || members.Count == 0)
            {
                return 0;
            }
            PartyDatabase db = PartyDatabase.Load();
            var used = new HashSet<string>();
            var dupes = new List<PartyMember>();
            foreach (PartyMember m in members)
            {
                string job = m != null && m.Build != null && m.Build.Current != null ? m.Build.Current.jobId : null;
                if (string.IsNullOrEmpty(job))
                {
                    continue;
                }
                if (!used.Add(job))
                {
                    dupes.Add(m);
                }
            }
            int fixedCount = 0;
            foreach (PartyMember m in dupes)
            {
                JobDefinition free = db != null ? db.jobs.Find(j => j != null && !used.Contains(j.id)) : null;
                if (free == null)
                {
                    Debug.LogWarning($"[Party] 空いている役職がありません（{m.name}）");
                    continue;
                }
                Debug.LogWarning($"[Party] 役職が重なっていたので、{m.DisplayName} を {free.displayName} にしました");
                m.Build.ChangeJob(free.id);
                used.Add(free.id);
                fixedCount++;
            }
            return fixedCount;
        }

        /// <summary>その役職を使っている、ほかの仲間（いなければ null）。</summary>
        public static PartyMember HolderOf(IReadOnlyList<PartyMember> members, string jobId, PartyMember except)
        {
            foreach (PartyMember m in members)
            {
                if (m != except && m != null && m.Build != null && m.Build.Current != null && m.Build.Current.jobId == jobId)
                {
                    return m;
                }
            }
            return null;
        }

        /// <summary>見た目の名前（体の形の名前）。同じなら、同じ模型。</summary>
        public static string VisualKey(PartyMember m)
        {
            Transform v = m != null ? m.transform.Find("Visual") : null;
            var smr = v != null ? v.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
            return smr != null && smr.sharedMesh != null ? smr.sharedMesh.name : (v != null ? v.name + "#" + m.MemberId : "");
        }

        /// <summary>同じ見た目のキャラが2人以上いるか（いれば、その名前を返す）。</summary>
        public static string FindDuplicateVisual(IReadOnlyList<PartyMember> members)
        {
            var seen = new Dictionary<string, PartyMember>();
            foreach (PartyMember m in members)
            {
                string key = VisualKey(m);
                if (string.IsNullOrEmpty(key))
                {
                    continue;
                }
                if (seen.TryGetValue(key, out PartyMember other))
                {
                    return $"{other.DisplayName} と {m.DisplayName}（{key}）";
                }
                seen[key] = m;
            }
            return null;
        }

        /// <summary>決まりを全部確かめる（直せる物は直す）。</summary>
        public static void Validate(IReadOnlyList<PartyMember> members)
        {
            EnsureUniqueJobs(members);
            string dup = FindDuplicateVisual(members);
            if (dup != null)
            {
                Debug.LogError("[Party] 同じ見た目のキャラが2人います：" + dup);
            }
        }
    }
}
