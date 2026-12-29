using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SkyCrossing.Combat
{
    /// <summary>
    /// 技の簡単な光（地面に広がる輪）。作って捨てずに使い回す（120 FPS を守るため。設計図 第9版 5-2）。
    /// </summary>
    [NoAutoStaticsCleanup]
    public sealed class SkillVfx : MonoBehaviour
    {
        private static readonly Stack<SkillVfx> Pool = new Stack<SkillVfx>();
        private MeshRenderer meshRenderer;
        private MaterialPropertyBlock block;
        private float start;
        private float life;
        private float radius;

        public static void Ring(Vector3 position, float radius, Color color, float life)
        {
            SkillVfx fx = null;
            while (Pool.Count > 0 && fx == null)
            {
                fx = Pool.Pop();
            }
            if (fx == null)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                go.name = "SkillRing";
                Destroy(go.GetComponent<Collider>());
                fx = go.AddComponent<SkillVfx>();
                FxMaterial.Apply(go);
                fx.meshRenderer = go.GetComponent<MeshRenderer>();
                fx.meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                fx.block = new MaterialPropertyBlock();
            }
            fx.gameObject.SetActive(true);
            fx.transform.position = position + Vector3.up * 0.08f;
            fx.radius = Mathf.Max(0.5f, radius);
            fx.life = Mathf.Max(0.1f, life);
            fx.start = Time.time;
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
            float r = Mathf.Lerp(0.3f, 1f, Mathf.Sqrt(t)) * radius * 2f;
            transform.localScale = new Vector3(r, 0.015f, r);
        }
    }
}
