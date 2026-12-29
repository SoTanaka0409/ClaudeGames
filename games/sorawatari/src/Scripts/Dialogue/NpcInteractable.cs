using SkyCrossing.Data;
using SkyCrossing.Player;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SkyCrossing.Dialogue
{
    /// <summary>
    /// 話しかけられる人（村の長）。依頼の進み具合で、話す内容が変わる。
    /// </summary>
    // 静的な値は Awake/OnEnable で毎回入れ直すので、自動の片付けは使わない。
    [NoAutoStaticsCleanup]
    public sealed class NpcInteractable : MonoBehaviour
    {
        [SerializeField] private DialogueData introDialogue;
        [SerializeField] private DialogueData waitingDialogue;
        [SerializeField] private DialogueData reportDialogue;
        [SerializeField] private DialogueData afterDialogue;
        [SerializeField, Min(0.5f)] private float talkRange = 3f;

        private PlayerController player;

        public static NpcInteractable Nearby { get; private set; }

        private static readonly System.Collections.Generic.List<NpcInteractable> AllNpcs = new System.Collections.Generic.List<NpcInteractable>();

        /// <summary>話しかけられる人すべて（案内の目的地を探すため）。</summary>
        public static System.Collections.Generic.IReadOnlyList<NpcInteractable> Instances => AllNpcs;

        private void OnEnable() => AllNpcs.Add(this);

        private void OnDisable() => AllNpcs.Remove(this);

        public void Configure(DialogueData intro, DialogueData waiting, DialogueData report, DialogueData after)
        {
            introDialogue = intro;
            waitingDialogue = waiting;
            reportDialogue = report;
            afterDialogue = after;
        }

        private void Start()
        {
            player = PlayerController.Main;
        }

        private void Update()
        {
            if (PlayerController.Controlled != null)
            {
                player = PlayerController.Controlled;
            }
            if (player == null || DialogueRunner.Instance == null)
            {
                return;
            }
            bool near = (player.transform.position - transform.position).sqrMagnitude <= talkRange * talkRange
                && player.State == MoveState.Ground;
            if (near)
            {
                Nearby = this;
            }
            else if (Nearby == this)
            {
                Nearby = null;
            }

            if (near && !DialogueRunner.Instance.IsOpen && player.Input.InteractPressed
                && Time.frameCount != DialogueRunner.Instance.ClosedFrame)
            {
                Talk();
            }

            if (near)
            {
                Vector3 look = player.transform.position - transform.position;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f)
                {
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look), 360f * Time.deltaTime);
                }
            }
        }

        /// <summary>話しかける（試験からも呼べる）。</summary>
        public void Talk()
        {
            QuestLog quest = QuestLog.Instance;
            DialogueRunner runner = DialogueRunner.Instance;
            if (quest == null || runner == null)
            {
                return;
            }
            switch (quest.State)
            {
                case QuestState.NotStarted:
                    runner.Open(introDialogue, quest.Accept);
                    break;
                case QuestState.Active:
                    runner.Open(waitingDialogue, null);
                    break;
                case QuestState.ReadyToReport:
                    runner.Open(reportDialogue, quest.Complete);
                    break;
                default:
                    runner.Open(afterDialogue, null);
                    break;
            }
        }
    }
}
