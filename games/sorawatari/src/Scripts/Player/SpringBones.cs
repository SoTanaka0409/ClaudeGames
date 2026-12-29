using System.Collections.Generic;
using UnityEngine;

namespace SkyCrossing.Player
{
    /// <summary>
    /// 尻尾（tail_01〜05）と耳（ear_01〜02）を、体の動きに少し遅れて揺らす（揺れもの）。
    /// 動き（アニメ）のあとに、骨の向きを「遅れてついてくる点」へ少し曲げるだけの軽い計算。
    /// 骨が無い模型では何もしない。
    /// </summary>
    public sealed class SpringBones : MonoBehaviour
    {
        private sealed class Joint
        {
            public Transform bone;
            public Transform child;
            public Quaternion restLocal;
            public Vector3 restChildLocal;
            public Vector3 tip;
            public Vector3 velocity;
        }

        [SerializeField, Range(1f, 60f)] private float stiffness = 18f;
        [SerializeField, Range(0f, 1f)] private float damping = 0.25f;
        [SerializeField, Range(0f, 10f)] private float gravity = 1.5f;
        [SerializeField, Range(0.5f, 4f)] private float earStiffnessScale = 1.8f;

        private readonly List<Joint> tail = new List<Joint>();
        private readonly List<Joint> ears = new List<Joint>();

        private int leafCount;

        public int BoneCount => tail.Count + ears.Count + leafCount;

        private void Start()
        {
            Collect(tail, "tail_01", "tail_02", "tail_03", "tail_04", "tail_05");
            Collect(ears, "ear_01_l", "ear_02_l");
            Collect(ears, "ear_01_r", "ear_02_r");
            enabled = BoneCount > 0;
        }

        private void Collect(List<Joint> list, params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                Transform b = Find(transform, names[i]);
                if (b == null)
                {
                    return;
                }
                Transform child = i + 1 < names.Length ? Find(b, names[i + 1]) : null;
                if (child == null)
                {
                    // 先の骨（子が無い）は揺らさない（向きが分からないので、親についていくだけ）。数には入れる。
                    leafCount++;
                    return;
                }
                Vector3 childLocal = child.localPosition;
                list.Add(new Joint { bone = b, child = child, restLocal = b.localRotation, restChildLocal = childLocal, tip = b.TransformPoint(childLocal) });
            }
        }

        private void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
            if (dt <= 0f)
            {
                return;
            }
            Simulate(tail, stiffness, dt, gravity);
            Simulate(ears, stiffness * earStiffnessScale, dt, 0f);   // 耳は重さで垂れない
        }

        private void Simulate(List<Joint> joints, float k, float dt, float g)
        {
            foreach (Joint j in joints)
            {
                // 動きどおりの向き（毎コマ、動きが元に戻すので、ここで決め直す）
                j.bone.localRotation = j.restLocal;
                Vector3 target = j.bone.TransformPoint(j.restChildLocal);
                // ばね：遅れてついてくる点
                Vector3 force = (target - j.tip) * k + Vector3.down * g;
                j.velocity = (j.velocity + force * dt) * (1f - damping);
                j.tip += j.velocity * dt;
                // 長さを保つ
                Vector3 dir = j.tip - j.bone.position;
                float len = j.restChildLocal.magnitude * j.bone.lossyScale.x;
                if (dir.sqrMagnitude < 1e-8f)
                {
                    continue;
                }
                j.tip = j.bone.position + dir.normalized * len;
                // 骨を、点の方へ曲げる（曲げすぎない：60度まで）
                Vector3 from = target - j.bone.position;
                Quaternion bend = Quaternion.FromToRotation(from, j.tip - j.bone.position);
                bend.ToAngleAxis(out float angle, out Vector3 axis);
                if (angle > 180f) angle -= 360f;
                angle = Mathf.Clamp(angle, -35f, 35f);
                j.bone.rotation = Quaternion.AngleAxis(angle, axis) * j.bone.rotation;
            }
        }

        private static Transform Find(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform t in root)
            {
                Transform f = Find(t, name);
                if (f != null) return f;
            }
            return null;
        }
    }
}
