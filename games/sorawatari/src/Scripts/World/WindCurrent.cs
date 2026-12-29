using System.Collections.Generic;
using Unity.Mathematics;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Splines;

namespace SkyCrossing.World
{
    /// <summary>
    /// 風の道。始まりの近くに入ると、線（スプライン）に沿って速く運ばれる。
    /// 陣地を解放するまで止めておくこともできる。
    /// </summary>
    // 静的な値は Awake/OnEnable で毎回入れ直すので、自動の片付けは使わない。
    [NoAutoStaticsCleanup]
    [RequireComponent(typeof(SplineContainer))]
    public sealed class WindCurrent : MonoBehaviour
    {
        private static readonly List<WindCurrent> All = new List<WindCurrent>();

        [SerializeField] private bool active = true;
        [SerializeField, Min(1f)] private float entryRadius = 8f;

        [SerializeField] private GameObject visual;
        [SerializeField] private bool landAtEnd;

        private SplineContainer container;
        private float length;

        public bool IsActive => active;

        /// <summary>終点で、足場の上に確実に降ろす（嵐の島へ渡る風の道など）。</summary>
        public bool LandAtEnd => landAtEnd;

        public void SetLandAtEnd(bool value) => landAtEnd = value;
        public float Length => length;

        private void Awake()
        {
            container = GetComponent<SplineContainer>();
            length = container.CalculateLength();
            ApplyEffects();
        }

        /// <summary>今ある風の道（案内の目的地を探すため）。</summary>
        public static IReadOnlyList<WindCurrent> Instances => All;

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        public void Configure(bool startActive, float newEntryRadius)
        {
            active = startActive;
            entryRadius = newEntryRadius;
        }

        /// <summary>風の道を動かす／止める。</summary>
        public void SetActive(bool value)
        {
            active = value;
            ApplyEffects();
        }

        private void ApplyEffects()
        {
            if (visual != null)
            {
                visual.SetActive(active);
            }
        }

        /// <summary>始まりの位置（世界の座標）。</summary>
        public Vector3 EntryPosition => PositionAt(0f);

        public Vector3 PositionAt(float distance)
        {
            float t = length > 0f ? Mathf.Clamp01(distance / length) : 0f;
            return (Vector3)container.EvaluatePosition(t);
        }

        public Vector3 DirectionAt(float distance)
        {
            float t = length > 0f ? Mathf.Clamp01(distance / length) : 0f;
            float3 tangent = container.EvaluateTangent(t);
            Vector3 dir = tangent;
            return dir.sqrMagnitude > 0.0001f ? dir.normalized : transform.forward;
        }

        /// <summary>この位置が、動いている風の道の入り口なら、その風の道を返す。</summary>
        public static WindCurrent FindEntry(Vector3 position)
        {
            for (int i = 0; i < All.Count; i++)
            {
                WindCurrent w = All[i];
                if (!w.active)
                {
                    continue;
                }
                if ((w.EntryPosition - position).sqrMagnitude <= w.entryRadius * w.entryRadius)
                {
                    return w;
                }
            }
            return null;
        }
    }
}
