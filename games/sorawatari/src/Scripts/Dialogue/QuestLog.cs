using System;
using SkyCrossing.Core;
using SkyCrossing.Data;
using SkyCrossing.Enemies;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SkyCrossing.Dialogue
{
    /// <summary>依頼の進み具合。</summary>
    public enum QuestState
    {
        NotStarted,
        Active,
        ReadyToReport,
        Done,
    }

    /// <summary>
    /// 依頼1つの進み具合を持つ（試作では「陣地を解放せよ」の1つだけ）。
    /// </summary>
    // 静的な値は Awake/OnEnable で毎回入れ直すので、自動の片付けは使わない。
    [NoAutoStaticsCleanup]
    public sealed class QuestLog : MonoBehaviour
    {
        [SerializeField] private QuestDefinition quest;
        [SerializeField] private CampController camp;

        public event Action<QuestState> StateChanged;

        public static QuestLog Instance { get; private set; }
        public QuestState State { get; private set; } = QuestState.NotStarted;
        public QuestDefinition Quest => quest;
        public CampController Camp => camp;

        /// <summary>依頼を受けてから解放までの秒数（試験用。まだなら -1）。</summary>
        public float StartedAt { get; private set; } = -1f;

        public void Configure(QuestDefinition newQuest, CampController newCamp)
        {
            quest = newQuest;
            camp = newCamp;
        }

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Start()
        {
            if (camp != null)
            {
                camp.Liberated += OnCampLiberated;
            }
        }

        public void Accept()
        {
            if (State != QuestState.NotStarted)
            {
                return;
            }
            StartedAt = Time.time;
            SetState(camp != null && camp.IsLiberated ? QuestState.ReadyToReport : QuestState.Active);
        }

        public void Complete()
        {
            if (State == QuestState.ReadyToReport)
            {
                SetState(QuestState.Done);
            }
        }

        private void OnCampLiberated()
        {
            if (State == QuestState.Active)
            {
                SetState(QuestState.ReadyToReport);
            }
        }

        private void SetState(QuestState value)
        {
            State = value;
            Vector3 at = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            if (value == QuestState.Active) AudioService.Play(SoundId.QuestAccept, at);
            if (value == QuestState.Done) AudioService.Play(SoundId.QuestComplete, at);
            Debug.Log($"[SkyCrossing] 依頼の状態：{value}");
            StateChanged?.Invoke(value);
        }

        private int cachedLeft = -1;
        private string cachedObjective;

        /// <summary>画面に出す、今やること。</summary>
        public string CurrentObjective
        {
            get
            {
                if (quest == null)
                {
                    return string.Empty;
                }
                switch (State)
                {
                    case QuestState.NotStarted:
                        return "村の長に話しかける（E）";
                    case QuestState.Active:
                        // 毎フレーム文字を作らない（数が変わったときだけ作る）
                        int left = camp != null ? camp.Remaining : 0;
                        if (left != cachedLeft || cachedObjective == null)
                        {
                            cachedLeft = left;
                            cachedObjective = $"{quest.objective}（のこり {left} 人）";
                        }
                        return cachedObjective;
                    case QuestState.ReadyToReport:
                        return quest.reportObjective;
                    default:
                        return "依頼完了。風の道で北の島へ行ってみよう";
                }
            }
        }
    }
}
