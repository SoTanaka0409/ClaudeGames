using SkyCrossing.Data;
using SkyCrossing.Player;
using SkyCrossing.World;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SkyCrossing.Dialogue
{
    /// <summary>
    /// 町の人（G1）。近づいて E を押すと話す。話し終えると、旗が立つ（きっかけ）。
    /// 村の長のような、依頼の進み具合で話が変わる人は NpcInteractable。こちらは「いつも同じことを話す人」。
    /// </summary>
    [NoAutoStaticsCleanup]
    public sealed class TownFolk : MonoBehaviour
    {
        [SerializeField] private string displayName = "村の人";
        [SerializeField] private DialogueData dialogue;
        [SerializeField] private string flagAfterTalk = "";
        [SerializeField, Min(1f)] private float talkRange = 3f;

        private static readonly System.Collections.Generic.List<TownFolk> All = new System.Collections.Generic.List<TownFolk>();
        [SerializeField] private Animator animator;
        private bool near;
        private bool talking;
        private GUIStyle style;

        public static System.Collections.Generic.IReadOnlyList<TownFolk> Instances => All;
        public string DisplayName => displayName;
        public bool IsNear => near;

        public void Configure(string npcName, DialogueData data, string flag)
        {
            displayName = npcName;
            dialogue = data;
            flagAfterTalk = flag;
        }

        public void SetAnimator(Animator a) => animator = a;
        public bool IsTalking => talking;

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        private void Update()
        {
            PlayerController player = PlayerController.Controlled != null ? PlayerController.Controlled : PlayerController.Main;
            var runner = DialogueRunner.Instance;
            if (player == null || runner == null)
            {
                near = false;
                return;
            }
            if (animator != null)
            {
                animator.SetBool("talk", talking);
            }
            if (talking)
            {
                Vector3 look = player.transform.position - transform.position;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f)
                {
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look), 240f * Time.deltaTime);
                }
            }
            near = (player.transform.position - transform.position).sqrMagnitude <= talkRange * talkRange && player.State == MoveState.Ground && !runner.IsOpen;
            if (near && player.Input != null && player.Input.InteractPressed && Time.frameCount != runner.ClosedFrame)
            {
                Talk();
            }
        }

        /// <summary>話しかける（試験からも呼べる）。</summary>
        public void Talk()
        {
            var runner = DialogueRunner.Instance;
            if (runner == null || runner.IsOpen || dialogue == null)
            {
                return;
            }
            talking = true;
            runner.Open(dialogue, () =>
            {
                talking = false;
                ObjectiveBoard.SetFlag(flagAfterTalk);
            });
        }

        private void OnGUI()
        {
            if (!near)
            {
                return;
            }
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.box) { fontSize = 22, alignment = TextAnchor.MiddleCenter };
            }
            GUI.Box(new Rect(Screen.width * 0.5f - 130f, Screen.height - 140f, 260f, 44f), "E：" + displayName + "と話す", style);
        }
    }
}
