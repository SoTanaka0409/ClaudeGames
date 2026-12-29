using System;
using System.Collections.Generic;
using SkyCrossing.Core;
using SkyCrossing.Data;
using SkyCrossing.Dialogue;
using SkyCrossing.Enemies;
using SkyCrossing.Player;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SkyCrossing.World
{
    /// <summary>
    /// 本番の島の「今の目的」を順に出す掲示板（A-3：迷わないための、つなぎの仕組み）。
    /// 依頼の表（P5）ができるまでの代わり。P5 では、この段の一覧を、クエストの表から出す形に替える。
    /// 1段＝「文」「場所」「終わる条件（その場所に着く／まとまった敵をすべて倒す）」。
    /// 目的の場所は、コンパスの帯と光の道案内（NavTargets）が見る。
    /// </summary>
    [NoAutoStaticsCleanup]
    public sealed class ObjectiveBoard : MonoBehaviour
    {
        [Serializable]
        public struct Step
        {
            [Tooltip("画面に出す、今やること（1行）")] public string text;
            [Tooltip("コンパスに出す短い名前")] public string label;
            [Tooltip("目的の場所")] public Vector3 position;
            [Tooltip("着いたとみなす半径（m）")] public float radius;
            [Tooltip("これがあれば、この下の敵をすべて倒すと終わり（着くのは問わない）")] public Transform enemyRoot;
            [Tooltip("場所を指さない段（自由に探検、など）")] public bool noTarget;
            [Tooltip("敵の親の名前（enemyRoot を探す。表から作った段で使う）")] public string enemyRootName;
            [Tooltip("終わったときの会話")] public DialogueData dialogueOnDone;
            [Tooltip("終わったときに立てる旗")] public string flagOnDone;
        }

        // ---- 旗（出来事のきっかけ。風の道の開放、会話の場面など。保存される） ----
        private static readonly HashSet<string> flags = new HashSet<string>();
        public static bool HasFlag(string name) => !string.IsNullOrEmpty(name) && flags.Contains(name);
        public static void SetFlag(string name)
        {
            if (!string.IsNullOrEmpty(name) && flags.Add(name))
            {
                FlagRaised?.Invoke(name);
            }
        }
        public static void ClearFlags() => flags.Clear();
        public static string FlagsToString() => string.Join(",", flags);
        public static void FlagsFromString(string text)
        {
            flags.Clear();
            if (!string.IsNullOrEmpty(text))
            {
                foreach (string f in text.Split(',')) if (f.Length > 0) flags.Add(f);
            }
        }
        public static event Action<string> FlagRaised;

        [SerializeField] private QuestTable table;
        public QuestTable Table => table;
        public string QuestId { get; private set; } = string.Empty;

        /// <summary>クエストの表の本筋から、段を作る。</summary>
        public void Configure(QuestTable newTable)
        {
            table = newTable;
            QuestEntry main = newTable != null ? newTable.Main : null;
            var list = new List<Step>();
            if (main != null)
            {
                QuestId = main.id;
                foreach (QuestStepData d in main.steps)
                {
                    list.Add(new Step
                    {
                        text = d.text, label = d.label, position = d.position, radius = d.radius, noTarget = d.noTarget,
                        enemyRootName = d.enemyRootName, dialogueOnDone = d.dialogueOnDone, flagOnDone = d.flagOnDone,
                    });
                }
            }
            Configure(list);
        }

        /// <summary>つづきから：段の番号を戻す（旗も戻す）。</summary>
        public void Restore(int savedIndex)
        {
            index = Mathf.Clamp(savedIndex, 0, Mathf.Max(0, steps.Count - 1));
        }

        private Transform ResolveRoot(ref Step s)
        {
            if (s.enemyRoot == null && !string.IsNullOrEmpty(s.enemyRootName))
            {
                GameObject go = GameObject.Find(s.enemyRootName);
                if (go != null)
                {
                    s.enemyRoot = go.transform;
                }
            }
            return s.enemyRoot;
        }

        [SerializeField] private List<Step> steps = new List<Step>();
        private int index;
        private float nextCheckAt;
        private EnemyBrain[] cachedEnemies;
        private Transform cachedRoot;

        public static ObjectiveBoard Instance { get; private set; }

        /// <summary>段が進んだとき（進んだ先の番号）。</summary>
        public event Action<int> Advanced;

        public int Index => index;
        public int Count => steps.Count;
        public bool IsLast => index >= steps.Count - 1;

        /// <summary>今やること（1行）。段が無いときは、いつもの1行。</summary>
        public string CurrentText => index < steps.Count ? steps[index].text : "まわりを歩いて、島を探検しよう";

        public void Configure(List<Step> newSteps)
        {
            steps = newSteps ?? new List<Step>();
            index = 0;
        }

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>今の目的の場所。場所を指さない段・全部終わったときは false。</summary>
        public bool TryGetTarget(out NavMarker marker)
        {
            marker = default;
            if (index >= steps.Count || steps[index].noTarget)
            {
                return false;
            }
            Step s = steps[index];
            ResolveRoot(ref s);
            steps[index] = s;
            Vector3 pos = s.enemyRoot != null ? CentreOfLivingEnemies(s) : s.position;
            marker = new NavMarker { Kind = NavKind.Objective, Position = pos, Label = string.IsNullOrEmpty(s.label) ? "目的地" : s.label };
            return true;
        }

        /// <summary>次の段へ（試験からも呼べる）。</summary>
        public void Advance()
        {
            if (index < steps.Count)
            {
                Step done = steps[index];
                SetFlag(done.flagOnDone);
                if (done.dialogueOnDone != null && DialogueRunner.Instance != null)
                {
                    DialogueRunner.Instance.Open(done.dialogueOnDone, null);
                }
            }
            if (index < steps.Count - 1)
            {
                index++;
                Advanced?.Invoke(index);
                GameSession.Save();   // 段が進んだら保存（タイトルから始めたときだけ）
            }
        }

        private void Update()
        {
            if (Time.time < nextCheckAt || IsLast || steps.Count == 0)
            {
                return;
            }
            nextCheckAt = Time.time + 0.25f;
            PlayerController player = PlayerController.Main;
            if (player == null)
            {
                return;
            }
            Step s = steps[index];
            ResolveRoot(ref s);
            steps[index] = s;
            bool done;
            if (s.enemyRoot != null)
            {
                done = AllDefeated(s.enemyRoot);
            }
            else
            {
                Vector3 d = player.transform.position - s.position;
                d.y = 0f;
                done = d.magnitude <= Mathf.Max(2f, s.radius);
            }
            if (done)
            {
                Advance();
            }
        }

        private bool AllDefeated(Transform root)
        {
            if (cachedRoot != root)
            {
                cachedRoot = root;
                cachedEnemies = root.GetComponentsInChildren<EnemyBrain>(true);
            }
            foreach (EnemyBrain e in cachedEnemies)
            {
                if (e != null && !e.IsDead)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>まだ生きている敵の真ん中（いなければ、段の場所）。</summary>
        private Vector3 CentreOfLivingEnemies(Step s)
        {
            if (cachedRoot != s.enemyRoot)
            {
                cachedRoot = s.enemyRoot;
                cachedEnemies = s.enemyRoot.GetComponentsInChildren<EnemyBrain>(true);
            }
            Vector3 sum = Vector3.zero;
            int n = 0;
            foreach (EnemyBrain e in cachedEnemies)
            {
                if (e != null && !e.IsDead)
                {
                    sum += e.transform.position;
                    n++;
                }
            }
            return n > 0 ? sum / n : s.position;
        }
    }
}
