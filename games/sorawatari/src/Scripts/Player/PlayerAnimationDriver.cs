using SkyCrossing.Core;
using UnityEngine;

namespace SkyCrossing.Player
{
    /// <summary>主人公の動き方に合わせて、動きの絵を切り替える。</summary>
    public sealed class PlayerAnimationDriver : MonoBehaviour
    {
        [SerializeField] private PlayerController controller;
        [SerializeField] private CharacterAnimator anim;

        private MoveState lastState = MoveState.Air;

        /// <summary>立ち止まったときの動き（杖を持つ役職は「杖を構えて待つ」。BuildApplier が決める）。</summary>
        public string IdleState { get; set; } = "Idle_Loop";

        public CharacterAnimator Animator => anim;

        private HealthComponent health;

        /// <summary>軽い被弾の動き（硬直は0.2秒以内）。</summary>
        public const float HitReactSeconds = 0.2f;

        private void OnEnable()
        {
            health = GetComponent<HealthComponent>();
            if (health != null)
            {
                health.Damaged += OnDamaged;
            }
        }

        private void OnDisable()
        {
            if (health != null)
            {
                health.Damaged -= OnDamaged;
            }
        }

        private void OnDamaged(DamageInfo info)
        {
            if (anim == null || health == null || health.IsDead || controller == null)
            {
                return;
            }
            GetComponent<SkyCrossing.Combat.PlayerCombat>()?.PlayVoiceLine(SkyCrossing.Data.VoiceScene.Hurt);
            // 回避中・死亡中は動きを変えない。軽い被弾の動きがなければ何もしない。
            if (controller.State == MoveState.Dodge || controller.State == MoveState.Dead || !anim.HasState("Hit_React_Light"))
            {
                return;
            }
            anim.PlayOnce("Hit_React_Light", HitReactSeconds, 0.04f);
        }

        /// <summary>動きがあればその名前、無ければ代わりの名前。</summary>
        private string Or(string wanted, string fallback) => anim != null && anim.HasState(wanted) ? wanted : fallback;

        public void Configure(PlayerController newController, CharacterAnimator newAnim)
        {
            controller = newController;
            anim = newAnim;
        }

        private void Update()
        {
            if (controller == null || anim == null)
            {
                return;
            }
            MoveState state = controller.State;
            if (state != lastState)
            {
                OnStateChanged(lastState, state);
                lastState = state;
            }

            switch (state)
            {
                case MoveState.Ground:
                    float speed = controller.HorizontalSpeed;
                    if (speed < 0.3f)
                    {
                        anim.PlayLoop(Or(IdleState, "Idle_Loop"));
                    }
                    else if (speed < 3f)
                    {
                        anim.PlayLoop("Walk_Loop");
                    }
                    else if (speed < 7.5f)
                    {
                        anim.PlayLoop("Jog_Fwd_Loop");
                    }
                    else
                    {
                        anim.PlayLoop("Sprint_Loop");
                    }
                    break;
                case MoveState.Air:
                    anim.PlayLoop("Jump_Loop");
                    break;
                case MoveState.Glide:
                    anim.PlayLoop(Or("Hero_Glide_Loop", "Jump_Loop"), 0.25f);
                    break;
                case MoveState.WindCurrent:
                    anim.PlayLoop(Or("Hero_WindRide_Loop", "Jump_Loop"), 0.25f);
                    break;
                case MoveState.DebugFly:
                    anim.PlayLoop("Jump_Loop", 0.25f);
                    break;
            }
        }

        private void OnStateChanged(MoveState from, MoveState to)
        {
            if (to == MoveState.Dodge)
            {
                float dur = controller.Settings != null ? controller.Settings.dodgeDuration : 0.4f;
                // 仲間の短い回避は Dodge_Step_F、操作する主人公は Dodge_Roll（1.5倍速で0.4秒）
                bool companion = controller.Input != null && controller.Input.IsVirtual;
                GetComponent<SkyCrossing.Combat.PlayerCombat>()?.PlayVoiceLine(SkyCrossing.Data.VoiceScene.Dodge);
                string want = companion ? "Dodge_Step_F" : "Dodge_Roll";
                anim.PlayOnce(anim.HasState(want) ? want : "Roll", dur);
            }
            else if (to == MoveState.Dead)
            {
                anim.PlayOnce("Death01", 999f);
            }
            else if (from == MoveState.Dead)
            {
                anim.Unlock();
            }
            else if (to == MoveState.Glide && anim.HasState("Hero_Glide_Start"))
            {
                anim.PlayOnce("Hero_Glide_Start", 0.3f);
            }
            else if (to == MoveState.Air && from == MoveState.Ground && controller.VerticalSpeed > 0.1f)
            {
                anim.PlayOnce("Jump_Start", 0.2f);
            }
            else if (to == MoveState.Ground && (from == MoveState.Air || from == MoveState.Glide))
            {
                anim.PlayOnce("Jump_Land", 0.15f);
            }
        }

        /// <summary>攻撃などから呼ぶ（動きの名前と、待つ秒数）。</summary>
        public void PlayAction(string state, float seconds)
        {
            if (anim != null)
            {
                anim.PlayOnce(state, seconds);
            }
        }

        /// <summary>くり返しの動きを、あれば流す（ため中など）。</summary>
        public void PlayLoopIfExists(string state)
        {
            if (anim != null && anim.HasState(state))
            {
                anim.PlayLoop(state, 0.1f);
            }
        }

        public bool HasState(string state) => anim != null && anim.HasState(state);
    }
}
