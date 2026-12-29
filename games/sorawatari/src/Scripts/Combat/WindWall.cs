using System.Collections.Generic;
using SkyCrossing.Core;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SkyCrossing.Combat
{
    /// <summary>
    /// 盾使いの技「風の壁」：前に立つ薄い壁。敵チームの飛び道具（矢・弾）だけを止める。
    /// なぜ当たり判定（Collider）を使わないか：壁が仲間や敵の通り道をふさいで詰まらせないため。
    /// 飛び道具のほうが、毎コマ「壁の面を横切ったか」を <see cref="Blocks"/> で調べる。
    /// </summary>
    [NoAutoStaticsCleanup]
    public sealed class WindWall : MonoBehaviour
    {
        private static readonly List<WindWall> Active = new List<WindWall>();

        private float dieAt;
        private float halfWidth;
        private float height;
        private Team owner;

        /// <summary>壁を立てる。position は壁の足もと、forward は壁が向く（守る）向き。</summary>
        public static WindWall Spawn(Vector3 position, Vector3 forward, Team owner, float seconds, float width, float height, Color color)
        {
            Vector3 flat = new Vector3(forward.x, 0f, forward.z);
            if (flat.sqrMagnitude < 0.001f)
            {
                flat = Vector3.forward;
            }
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "WindWall";
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetPositionAndRotation(position + Vector3.up * height * 0.5f, Quaternion.LookRotation(flat.normalized));
            go.transform.localScale = new Vector3(width, height, 0.12f);
            FxMaterial.Apply(go);
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            var r = go.GetComponent<MeshRenderer>();
            r.SetPropertyBlock(block);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var wall = go.AddComponent<WindWall>();
            wall.dieAt = Time.time + seconds;
            wall.halfWidth = width * 0.5f;
            wall.height = height;
            wall.owner = owner;
            return wall;
        }

        private void OnEnable() => Active.Add(this);

        private void OnDisable() => Active.Remove(this);

        private void Update()
        {
            if (Time.time >= dieAt)
            {
                Destroy(gameObject);
            }
        }

        /// <summary>今ある壁の数（試験用）。</summary>
        public static int Count => Active.Count;

        /// <summary>from→to の動きが、team の敵の壁を横切るか。</summary>
        public static bool Blocks(Team team, Vector3 from, Vector3 to)
        {
            for (int i = 0; i < Active.Count; i++)
            {
                WindWall w = Active[i];
                if (w == null || w.owner == team)
                {
                    continue;
                }
                Transform t = w.transform;
                Vector3 a = t.InverseTransformPoint(from);
                Vector3 b = t.InverseTransformPoint(to);
                // 壁の面（局所の z = 0）をまたいだか
                if ((a.z > 0f) == (b.z > 0f))
                {
                    continue;
                }
                float k = a.z / (a.z - b.z);
                Vector3 hit = Vector3.Lerp(a, b, k);
                if (Mathf.Abs(hit.x * t.lossyScale.x) <= w.halfWidth && Mathf.Abs(hit.y * t.lossyScale.y) <= w.height * 0.5f)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
