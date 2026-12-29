using SkyCrossing.Core;
using SkyCrossing.Data;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SkyCrossing.Combat
{
    /// <summary>
    /// まっすぐ飛ぶ弾（風の刃・矢で共通）。毎フレーム、進んだ分を線で調べて当てる。
    /// </summary>
    [NoAutoStaticsCleanup]
    public sealed class Projectile : MonoBehaviour
    {
        private Team team;
        private float damage;
        private float speed;
        private float radius;
        private float dieAt;
        private bool pierce;
        private bool crit;

        /// <summary>会心にする（量に倍率をかけ、当たったとき会心として伝える）。</summary>
        public void MakeCrit(float multiplier)
        {
            crit = true;
            damage *= multiplier;
        }

        /// <summary>当たったとき（風の力をためるなど）。</summary>
        public System.Action<IDamageable> OnHit;
        private readonly System.Collections.Generic.HashSet<IDamageable> hitOnce = new System.Collections.Generic.HashSet<IDamageable>();

        /// <summary>弾を作って飛ばす。見た目は簡単な形（試作用）。</summary>
        public static Projectile Spawn(Vector3 position, Vector3 direction, Team team, float damage, float speed,
            float radius, float life, bool pierce, Color color, Vector3 visualScale)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = team == Team.Player ? "WindBlade" : "Arrow";
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.position = position;
            go.transform.rotation = Quaternion.LookRotation(direction);
            go.transform.localScale = visualScale;
            FxMaterial.Apply(go);
            var renderer = go.GetComponent<MeshRenderer>();
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            renderer.SetPropertyBlock(block);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            AddLayers(go, color, visualScale.x <= 0.15f, radius);

            var p = go.AddComponent<Projectile>();
            p.team = team;
            p.damage = damage;
            p.speed = speed;
            p.radius = radius;
            p.dieAt = Time.time + life;
            p.pierce = pierce;
            return p;
        }

        /// <summary>
        /// 見た目を3層にする（C）：外のやわらかい色の形（元の球）＋中の白い芯＋うしろに伸びる尾。
        /// 矢は細く長い芯と先の光、風の刃は太い芯と広がる尾。尾は細くなって消える。
        /// </summary>
        private static void AddLayers(GameObject go, Color color, bool arrowLike, float radius)
        {
            if (arrowLike)
            {
                // 矢の模型（game-3dmodel の Prop_Arrow_v1）があれば、それを芯の代わりに使う。先が +Z（飛ぶ向き）
                GameObject model = Resources.Load<GameObject>("Props/ArrowModel");
                if (model != null)
                {
                    GameObject arrow = Object.Instantiate(model, go.transform, false);
                    arrow.name = "ArrowModel";
                    arrow.transform.localPosition = Vector3.zero;
                    arrow.transform.localRotation = Quaternion.identity;
                    Vector3 ps = go.transform.localScale;
                    arrow.transform.localScale = new Vector3(1f / ps.x, 1f / ps.y, 1f / ps.z);   // 親の細長い形に引きずられない
                    go.GetComponent<MeshRenderer>().enabled = false;   // 外の球は消す（光と尾は残す）
                    AddTrail(go, color, arrowLike, radius);
                    return;
                }
            }
            Color coreColor = Color.Lerp(color, Color.white, 0.75f);
            var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            core.name = "Core";
            Object.Destroy(core.GetComponent<Collider>());
            core.transform.SetParent(go.transform, false);
            core.transform.localScale = arrowLike ? new Vector3(0.45f, 0.45f, 1.05f) : new Vector3(0.6f, 0.5f, 0.85f);
            core.transform.localPosition = arrowLike ? new Vector3(0f, 0f, 0.02f) : Vector3.zero;
            FxMaterial.Apply(core);
            var coreBlock = new MaterialPropertyBlock();
            coreBlock.SetColor("_BaseColor", coreColor);
            var coreRenderer = core.GetComponent<MeshRenderer>();
            coreRenderer.SetPropertyBlock(coreBlock);
            coreRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            AddTrail(go, color, arrowLike, radius);
        }

        private static void AddTrail(GameObject go, Color color, bool arrowLike, float radius)
        {
            if (FxMaterial.Unlit == null)
            {
                return;
            }
            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = FxMaterial.Unlit;
            trail.time = arrowLike ? 0.18f : 0.3f;
            float w = Mathf.Max(0.06f, radius * (arrowLike ? 0.5f : 1.1f));
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, w), new Keyframe(1f, 0f));
            trail.minVertexDistance = 0.2f;
            trail.numCapVertices = 2;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var trailBlock = new MaterialPropertyBlock();
            trailBlock.SetColor("_BaseColor", color);
            trail.SetPropertyBlock(trailBlock);
        }

        private static readonly RaycastHit[] Hits = new RaycastHit[16];
        private static readonly System.Collections.Generic.IComparer<RaycastHit> HitComparer =
            System.Collections.Generic.Comparer<RaycastHit>.Create((a, b) => a.distance.CompareTo(b.distance));

        private void Update()
        {
            if (Time.time >= dieAt)
            {
                Destroy(gameObject);
                return;
            }
            float step = speed * Time.deltaTime;
            Vector3 dir = transform.forward;
            // 毎フレームの配列づくりをやめる（決まった入れ物を使い回す）
            int count = Physics.SphereCastNonAlloc(transform.position, radius, dir, Hits, step, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(Hits, 0, count, HitComparer);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = Hits[i];
                var target = hit.collider.GetComponentInParent<IDamageable>();
                if (target != null)
                {
                    if (target.Team == team || target.IsDead || hitOnce.Contains(target))
                    {
                        continue;
                    }
                    hitOnce.Add(target);
                    if (target.TakeDamage(new DamageInfo(damage, team, hit.point, crit)))
                    {
                        if (team == Team.Enemy)
                        {
                            AudioService.Play(SoundId.ArrowHit, hit.point);
                        }
                        OnHit?.Invoke(target);
                    }
                    if (!pierce)
                    {
                        Destroy(gameObject);
                        return;
                    }
                    continue;
                }
                // 地面や岩に当たったら消える。
                Destroy(gameObject);
                return;
            }
            // 風の壁：敵の飛び道具だけ、壁の面を横切ったら消える
            if (WindWall.Count > 0 && WindWall.Blocks(team, transform.position, transform.position + dir * step))
            {
                Destroy(gameObject);
                return;
            }
            transform.position += dir * step;
        }
    }
}
