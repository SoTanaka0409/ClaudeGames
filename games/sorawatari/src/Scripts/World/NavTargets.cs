using System.Collections.Generic;
using SkyCrossing.Dialogue;
using UnityEngine;

namespace SkyCrossing.World
{
    /// <summary>案内の印の種類。</summary>
    public enum NavKind
    {
        /// <summary>今の目的の場所（金色）。</summary>
        Objective,
        /// <summary>村（白）。</summary>
        Village,
        /// <summary>いちばん近い灯台（黄色）。</summary>
        Lighthouse,
        /// <summary>上昇気流（青）。</summary>
        Updraft,
    }

    /// <summary>コンパスの帯・光の道案内が指す1つの場所。</summary>
    public struct NavMarker
    {
        public NavKind Kind;
        public Vector3 Position;
        public string Label;
    }

    /// <summary>
    /// 「今どこへ向かえばよいか」を決める（A-3：迷わない工夫）。
    /// 目的地は依頼の進み具合から決める（P5 でクエストの表ができたら、ここの Objective だけをその表から出す形に替える）。
    /// 画面（コンパス）と光の道案内の両方が、ここを見る＝目的地の決め方が1か所にまとまる。
    /// </summary>
    public static class NavTargets
    {
        /// <summary>今の目的の場所。決められないときは false。</summary>
        public static bool TryGetObjective(Vector3 from, out NavMarker marker)
        {
            marker = default;
            QuestLog quest = QuestLog.Instance;
            if (quest == null)
            {
                // 依頼の表（P5）ができるまでは、掲示板（ObjectiveBoard）の今の段
                return ObjectiveBoard.Instance != null && ObjectiveBoard.Instance.TryGetTarget(out marker);
            }
            switch (quest.State)
            {
                case QuestState.Active:
                    if (quest.Camp == null)
                    {
                        return false;
                    }
                    marker = new NavMarker { Kind = NavKind.Objective, Position = quest.Camp.transform.position, Label = "陣地" };
                    return true;
                case QuestState.Done:
                    WindCurrent wind = NearestWind(from);
                    if (wind == null)
                    {
                        return false;
                    }
                    marker = new NavMarker { Kind = NavKind.Objective, Position = wind.EntryPosition, Label = "風の道" };
                    return true;
                default:
                    // 話しかける（はじめ）／報告する：村の長のところ
                    if (!TryNearestElder(from, out Vector3 elder))
                    {
                        return false;
                    }
                    marker = new NavMarker { Kind = NavKind.Objective, Position = elder, Label = "村の長" };
                    return true;
            }
        }

        /// <summary>コンパスに出す印を集める（目的地・村・いちばん近い灯台）。list は呼ぶ側が使い回す。</summary>
        public static void Collect(Vector3 from, List<NavMarker> list)
        {
            list.Clear();
            bool hasObjective = TryGetObjective(from, out NavMarker objective);
            if (hasObjective)
            {
                list.Add(objective);
            }
            if (TryNearestElder(from, out Vector3 village) && !(hasObjective && (objective.Position - village).sqrMagnitude < 25f))
            {
                list.Add(new NavMarker { Kind = NavKind.Village, Position = village, Label = "村" });
            }
            Checkpoint nearest = null;
            float best = float.MaxValue;
            foreach (Checkpoint c in Checkpoint.Instances)
            {
                if (c == null)
                {
                    continue;
                }
                float d = (c.transform.position - from).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    nearest = c;
                }
            }
            if (nearest != null && !(hasObjective && (objective.Position - nearest.transform.position).sqrMagnitude < 25f))
            {
                list.Add(new NavMarker { Kind = NavKind.Lighthouse, Position = nearest.transform.position, Label = "灯台" });
            }
            // 上昇気流：いちばん近い1つだけ（コンパスは 150m 以内。地図は 80m 以内に絞って出す）
            Updraft nearUp = null;
            float bestUp = 150f * 150f;
            IReadOnlyList<Updraft> ups = Updraft.Instances;
            for (int i = 0; i < ups.Count; i++)
            {
                Vector3 d = ups[i].transform.position - from;
                d.y = 0f;
                if (d.sqrMagnitude < bestUp)
                {
                    bestUp = d.sqrMagnitude;
                    nearUp = ups[i];
                }
            }
            if (nearUp != null)
            {
                list.Add(new NavMarker { Kind = NavKind.Updraft, Position = nearUp.transform.position, Label = "上昇気流" });
            }
        }

        private static bool TryNearestElder(Vector3 from, out Vector3 position)
        {
            position = default;
            float best = float.MaxValue;
            bool found = false;
            foreach (NpcInteractable n in NpcInteractable.Instances)
            {
                if (n == null)
                {
                    continue;
                }
                float d = (n.transform.position - from).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    position = n.transform.position;
                    found = true;
                }
            }
            return found;
        }

        private static WindCurrent NearestWind(Vector3 from)
        {
            WindCurrent best = null;
            float bestD = float.MaxValue;
            foreach (WindCurrent w in WindCurrent.Instances)
            {
                if (w == null || !w.IsActive)
                {
                    continue;
                }
                float d = (w.EntryPosition - from).sqrMagnitude;
                if (d < bestD)
                {
                    bestD = d;
                    best = w;
                }
            }
            return best;
        }
    }
}
