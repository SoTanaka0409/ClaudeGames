using UnityEngine;

namespace SkyCrossing.Player
{
    /// <summary>
    /// 動きの名前を指定して、なめらかに切り替える小さな道具（主人公と敵で共通）。
    /// Animator の中の状態の名前は、動きのファイルの短い名前（例：Idle_Loop）。
    /// </summary>
    public sealed class CharacterAnimator : MonoBehaviour
    {
        [SerializeField] private Animator animator;

        private int currentHash;
        private float lockedUntil;

        public Animator Animator => animator;

        public void Configure(Animator newAnimator)
        {
            animator = newAnimator;
        }

        private void Awake()
        {
            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>();
            }
        }

        /// <summary>続けて流す動き（歩く・待つなど）。一度きりの動きの途中なら待つ。</summary>
        public void PlayLoop(string state, float fade = 0.15f)
        {
            if (Time.time < lockedUntil)
            {
                return;
            }
            Play(state, fade);
        }

        /// <summary>一度きりの動き（攻撃・やられなど）。指定の秒数、ほかの動きに切り替えない。</summary>
        public void PlayOnce(string state, float lockSeconds, float fade = 0.08f)
        {
            currentHash = 0;
            Play(state, fade);
            lockedUntil = Time.time + lockSeconds;
        }

        /// <summary>一度きりの動きの待ちを解く。</summary>
        /// <summary>動きの表に、その動きがあるか。</summary>
        public bool HasState(string state)
        {
            return animator != null && animator.runtimeAnimatorController != null && animator.HasState(0, Animator.StringToHash(state));
        }

        public void Unlock()
        {
            lockedUntil = 0f;
        }

        private void Play(string state, float fade)
        {
            if (animator == null || animator.runtimeAnimatorController == null)
            {
                return;
            }
            int hash = Animator.StringToHash(state);
            if (hash == currentHash)
            {
                return;
            }
            if (!animator.HasState(0, hash))
            {
                return;
            }
            currentHash = hash;
            animator.CrossFadeInFixedTime(hash, fade, 0);
        }
    }
}
