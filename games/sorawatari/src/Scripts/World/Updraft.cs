using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SkyCrossing.World
{
    /// <summary>
    /// 上昇気流。円柱の形の範囲に入ると、上へ押し上げられる（滑空中に強く効く）。
    /// 当たり判定の仕組みを使わず、位置で判定する（確実に動かすため）。
    /// </summary>
    // 静的な値は Awake/OnEnable で毎回入れ直すので、自動の片付けは使わない。
    [NoAutoStaticsCleanup]
    public sealed class Updraft : MonoBehaviour
    {
        private static readonly List<Updraft> Active = new List<Updraft>();

        [SerializeField, Min(0.5f)] private float radius = 6f;
        [SerializeField, Min(1f)] private float height = 60f;

        public float Radius => radius;
        public float Height => height;

        public void Configure(float newRadius, float newHeight)
        {
            radius = newRadius;
            height = newHeight;
        }

        private void OnEnable() => Active.Add(this);
        private void OnDisable() => Active.Remove(this);

        /// <summary>今ある上昇気流（案内の印・地図用）。</summary>
        public static IReadOnlyList<Updraft> Instances => Active;

        /// <summary>動かす／止める（陣地を落としたあとに動く気流など）。止めると、見た目・音もいっしょに消える。</summary>
        public void SetOn(bool on) => gameObject.SetActive(on);

        /// <summary>この位置での上向きの強さ（0 なら範囲外）。</summary>
        public static float GetLift(Vector3 position) => GetLift(position, out _);

        /// <summary>この位置での上向きの強さ。remainingToTop は、柱のてっぺんまでの高さ（m）。</summary>
        public static float GetLift(Vector3 position, out float remainingToTop)
        {
            remainingToTop = float.MaxValue;
            float best = 0f;
            for (int i = 0; i < Active.Count; i++)
            {
                Updraft u = Active[i];
                Vector3 local = position - u.transform.position;
                if (local.y < -1f || local.y > u.height)
                {
                    continue;
                }
                float flat = new Vector2(local.x, local.z).magnitude;
                if (flat > u.radius)
                {
                    continue;
                }
                best = Mathf.Max(best, 1f);
                remainingToTop = Mathf.Min(remainingToTop, u.height - local.y);
            }
            return best;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.5f, 0.9f, 1f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, radius);
            Gizmos.DrawWireSphere(transform.position + Vector3.up * height, radius);
        }
    }
}
