using UnityEngine;

namespace SkyCrossing.Data
{
    /// <summary>主人公の動きの数値（仕様書 第5章の仮の値）。</summary>
    [CreateAssetMenu(menuName = "SkyCrossing/Player Movement Settings")]
    public sealed class PlayerMovementSettings : ScriptableObject
    {
        [Header("地上")]
        public float runSpeed = 6f;
        public float dashSpeed = 9f;
        public float jumpHeight = 2.2f;
        public float gravity = 20f;
        public float turnSpeed = 720f;

        [Header("滑空")]
        public float glideForwardSpeed = 18f;
        public float glideSinkSpeed = 3f;
        public float glideStaminaPerSecond = 8f;
        public float maxStamina = 100f;
        public float staminaRegenPerSecond = 25f;

        [Header("風")]
        public float updraftSpeed = 12f;
        public float windCurrentSpeed = 35f;

        [Header("回避")]
        public float dodgeDuration = 0.4f;
        public float dodgeInvulnerable = 0.25f;
        public float dodgeSpeed = 12f;

        [Header("落下")]
        public float killHeight = -50f;
    }
}
