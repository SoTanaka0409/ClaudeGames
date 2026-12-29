using System.Collections;
using System.Collections.Generic;
using SkyCrossing.Core;
using SkyCrossing.Data;
using SkyCrossing.Party;
using SkyCrossing.Player;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SkyCrossing.Enemies
{
    /// <summary>中ボス・ボスの技で共通に使う道具（当たりの判定・跳び・足場の確認）。</summary>
    [NoAutoStaticsCleanup]
    public static class BossSkillKit
    {
        private static readonly int GroundMask = ~(1 << GameData.CharacterLayer);

        /// <summary>仲間（操作中も含む）で、倒れていない者。</summary>
        public static void Alive(List<PartyMember> into)
        {
            into.Clear();
            foreach (PartyMember m in PartyRoster.Members)
            {
                if (m != null && m.Health != null && !m.Health.IsDead)
                {
                    into.Add(m);
                }
            }
        }

        private static readonly List<PartyMember> Tmp = new List<PartyMember>();

        /// <summary>
        /// center から水平に radius 以内の仲間に、傷を与える。already が渡されたら、すでに当てた相手には当てない（突進で1回ずつ当てる）。
        /// impulse が 0 でなければ、外向きに吹き飛ばす。当てた人数を返す。
        /// </summary>
        public static int HitParty(Vector3 center, float radius, float damage, float impulse = 0f, HashSet<PartyMember> already = null)
        {
            Alive(Tmp);
            int hit = 0;
            foreach (PartyMember m in Tmp)
            {
                Vector3 d = m.transform.position - center;
                float dy = Mathf.Abs(d.y);
                d.y = 0f;
                if (d.magnitude > radius || dy > 4f)
                {
                    continue;
                }
                if (already != null && !already.Add(m))
                {
                    continue;
                }
                m.Health.TakeDamage(new DamageInfo(damage, Team.Enemy, m.transform.position + Vector3.up));
                hit++;
                if (impulse > 0f && m.Controller != null)
                {
                    Vector3 away = d.sqrMagnitude > 0.01f ? d.normalized : Vector3.back;
                    m.Controller.Impulse(away * impulse + Vector3.up * impulse * 0.6f);
                }
            }
            return hit;
        }

        /// <summary>足場があるか（突進が島の外へ出ないように）。</summary>
        public static bool HasGround(Vector3 p, out float y)
        {
            if (Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 12f, GroundMask, QueryTriggerInteraction.Ignore))
            {
                y = hit.point.y;
                return true;
            }
            y = p.y;
            return false;
        }

        /// <summary>from の高さから、target の足場へ、放物線で跳ぶ。</summary>
        public static IEnumerator LeapTo(Transform t, Vector3 target, float arcHeight, float seconds)
        {
            Vector3 from = t.position;
            if (HasGround(target, out float gy))
            {
                target.y = gy;
            }
            float time = 0f;
            while (time < seconds)
            {
                time += Time.deltaTime;
                float k = Mathf.Clamp01(time / seconds);
                Vector3 p = Vector3.Lerp(from, target, k);
                p.y += 4f * arcHeight * k * (1f - k);
                t.position = p;
                yield return null;
            }
            t.position = target;
        }

        public static void FaceFlat(Transform t, Vector3 dir)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f)
            {
                t.rotation = Quaternion.LookRotation(dir);
            }
        }
    }
}
