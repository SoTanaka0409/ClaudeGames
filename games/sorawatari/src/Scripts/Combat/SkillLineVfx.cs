using System.Collections.Generic;
using UnityEngine;

namespace SkyCrossing.Combat
{
    /// <summary>
    /// 技の予告の「線」（突進の通り道）。細長い光る帯を地面に置く。輪（SkillVfx）と同じ材質を使い、使い回す。
    /// 帯は予告の間に、手前から奥へ少しずつ伸びる。
    /// </summary>
    public sealed class SkillLineVfx : MonoBehaviour
    {
        private static readonly Stack<SkillLineVfx> Pool = new Stack<SkillLineVfx>();

        private MeshRenderer meshRenderer;
        private MaterialPropertyBlock block;
        private float start;
        private float life;
        private float length;
        private float width;
        private Vector3 origin;
        private Vector3 dir;

        /// <summary>from から dir の向きへ、length の長さ・width の幅の帯を、life 秒だけ出す。</summary>
        public static void Line(Vector3 from, Vector3 direction, float length, float width, Color color, float life)
        {
            SkillLineVfx fx = null;
            while (Pool.Count > 0 && fx == null)
            {
                fx = Pool.Pop();
            }
            if (fx == null)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "SkillLine";
                Destroy(go.GetComponent<Collider>());
                fx = go.AddComponent<SkillLineVfx>();
                FxMaterial.Apply(go);
                fx.meshRenderer = go.GetComponent<MeshRenderer>();
                fx.meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                fx.block = new MaterialPropertyBlock();
            }
            direction.y = 0f;
            fx.dir = direction.sqrMagnitude > 0.001f ? direction.normalized : Vector3.forward;
            fx.origin = from + Vector3.up * 0.1f;
            fx.length = Mathf.Max(1f, length);
            fx.width = Mathf.Max(0.5f, width);
            fx.life = Mathf.Max(0.1f, life);
            fx.start = Time.time;
            fx.gameObject.SetActive(true);
            fx.block.SetColor("_BaseColor", color);
            fx.meshRenderer.SetPropertyBlock(fx.block);
            fx.Update();
        }

        private void Update()
        {
            float t = (Time.time - start) / life;
            if (t >= 1f)
            {
                gameObject.SetActive(false);
                Pool.Push(this);
                return;
            }
            float len = length * Mathf.Lerp(0.25f, 1f, Mathf.Sqrt(t));
            transform.rotation = Quaternion.LookRotation(dir);
            transform.position = origin + dir * (len * 0.5f);
            transform.localScale = new Vector3(width, 0.02f, len);
        }
    }
}
