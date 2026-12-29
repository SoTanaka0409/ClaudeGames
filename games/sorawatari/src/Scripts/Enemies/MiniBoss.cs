using System.Collections;
using System.Collections.Generic;
using SkyCrossing.Combat;
using SkyCrossing.Core;
using SkyCrossing.Data;
using SkyCrossing.Player;
using SkyCrossing.Party;
using UnityEngine;

namespace SkyCrossing.Enemies
{
    /// <summary>
    /// 中ボス（設計案14）：陣地の番長（回転斬り・突進）／森の大弓兵（3連射・扇の矢）。
    /// 普通の戦いは EnemyBrain が行い、ここは技の出し入れだけ。技の前には、必ず予告（赤い輪・線・ため）がある。
    /// </summary>
    public sealed class MiniBoss : MonoBehaviour
    {
        public enum Kind
        {
            Captain,
            ForestArcher,
        }

        [SerializeField] private Kind kind;
        [SerializeField] private float firstCooldown = 2.5f;

        private EnemyBrain brain;
        private HealthComponent health;
        private bool busy;
        private float nextA, nextB;

        public Kind Variant => kind;
        public int SkillACount { get; private set; }
        public int SkillBCount { get; private set; }

        [SerializeField] private float superArmor = 40f;

        public void Configure(Kind newKind, float armor)
        {
            kind = newKind;
            superArmor = armor;
        }

        private void Start()
        {
            if (brain == null) brain = GetComponent<EnemyBrain>();
            if (brain != null) brain.SetSuperArmor(superArmor);
        }

        private void Awake()
        {
            brain = GetComponent<EnemyBrain>();
            health = GetComponent<HealthComponent>();
        }

        private void OnEnable()
        {
            nextA = Time.time + firstCooldown;
            nextB = Time.time + firstCooldown + 2.5f;
        }

        private void OnDisable()
        {
            busy = false;
        }

        private void Update()
        {
            if (busy || brain == null || health == null || health.IsDead || !brain.IsChasing || brain.Target == null)
            {
                return;
            }
            Vector3 to = brain.Target.position - transform.position;
            to.y = 0f;
            float dist = to.magnitude;
            float now = Time.time;
            if (kind == Kind.Captain)
            {
                if (now >= nextA && dist <= 4.5f) StartCoroutine(SpinSlash());
                else if (now >= nextB && dist >= 4f && dist <= 14f) StartCoroutine(Charge(to));
            }
            else
            {
                if (now >= nextA && dist >= 6f && dist <= 26f) StartCoroutine(TripleShot());
                else if (now >= nextB && dist >= 6f && dist <= 26f) StartCoroutine(FanShot());
            }
        }

        // ───────── 陣地の番長 ─────────
        /// <summary>回転斬り：赤い輪の予告 0.9秒 → 半径 3.5m を 2回切る（16×2）。</summary>
        private IEnumerator SpinSlash()
        {
            busy = true;
            brain.BeginScripted();
            SkillACount++;
            nextA = Time.time + 8f;
            Vector3 at = transform.position;
            SkillVfx.Ring(at, 3.5f, new Color(1f, 0.25f, 0.2f), 0.9f);
            brain.Flash(new Color(1f, 0.3f, 0.15f));
            AudioService.Play(SoundId.EnemyWindup, at);
            yield return new WaitForSeconds(0.9f);
            for (int i = 0; i < 2; i++)
            {
                if (health.IsDead) { busy = false; yield break; }
                brain.Animator?.PlayOnce("Sword_Attack", 0.5f);
                AudioService.Play(SoundId.SwordSwing1, transform.position);
                SkillVfx.Ring(transform.position, 3.5f, new Color(1f, 0.6f, 0.2f), 0.3f);
                BossSkillKit.HitParty(transform.position, 3.5f, 16f);
                yield return new WaitForSeconds(0.25f);
            }
            brain.FlashOff();
            brain.EndScripted(0.8f);
            busy = false;
        }

        /// <summary>突進：赤い線の予告 0.8秒 → 8m 突っこむ（20）。終わりに 1.2秒すき。</summary>
        private IEnumerator Charge(Vector3 toTarget)
        {
            busy = true;
            brain.BeginScripted();
            SkillBCount++;
            nextB = Time.time + 10f;
            Vector3 dir = toTarget.sqrMagnitude > 0.01f ? toTarget.normalized : transform.forward;
            BossSkillKit.FaceFlat(transform, dir);
            SkillLineVfx.Line(transform.position, dir, 8f, 2f, new Color(1f, 0.25f, 0.2f), 0.8f);
            brain.Flash(new Color(1f, 0.3f, 0.15f));
            AudioService.Play(SoundId.EnemyWindup, transform.position);
            yield return new WaitForSeconds(0.8f);
            brain.FlashOff();
            var hitList = new HashSet<PartyMember>();
            float travelled = 0f;
            while (travelled < 8f && !health.IsDead)
            {
                float step = 20f * Time.deltaTime;
                Vector3 next = transform.position + dir * step;
                if (!BossSkillKit.HasGround(next, out float gy) || Mathf.Abs(gy - transform.position.y) > 1.5f)
                {
                    break;   // 足場の端・段差で止まる
                }
                next.y = gy;
                transform.position = next;
                travelled += step;
                BossSkillKit.HitParty(transform.position, 1.6f, 20f, 6f, hitList);
                yield return null;
            }
            brain.EndScripted(1.2f);
            busy = false;
        }

        // ───────── 森の大弓兵 ─────────
        private void ShootAt(Vector3 dir, float damage)
        {
            Vector3 origin = transform.position + Vector3.up * 1.6f * transform.localScale.y;
            Projectile.Spawn(origin + dir.normalized * 0.6f, dir.normalized, Team.Enemy, damage, 24f, 0.25f, 3f, false, new Color(1f, 0.85f, 0.4f), new Vector3(0.14f, 0.14f, 1.1f));
            AudioService.Play(SoundId.ArrowShoot, transform.position);
        }

        private Vector3 AimDir()
        {
            Transform t = brain.Target;
            Vector3 origin = transform.position + Vector3.up * 1.6f;
            return t != null ? (t.position + Vector3.up * 1f) - origin : transform.forward;
        }

        /// <summary>3連射：0.25秒おきに3本（各10）。</summary>
        private IEnumerator TripleShot()
        {
            busy = true;
            brain.BeginScripted();
            SkillACount++;
            nextA = Time.time + 7f;
            brain.Flash(new Color(1f, 0.85f, 0.3f));
            AudioService.Play(SoundId.EnemyWindup, transform.position);
            yield return new WaitForSeconds(0.5f);
            brain.FlashOff();
            for (int i = 0; i < 3; i++)
            {
                if (health.IsDead) { busy = false; yield break; }
                Vector3 aim = AimDir();
                BossSkillKit.FaceFlat(transform, aim);
                brain.Animator?.PlayOnce("OverhandThrow", 0.4f);
                ShootAt(aim, 10f);
                yield return new WaitForSeconds(0.25f);
            }
            brain.EndScripted(0.7f);
            busy = false;
        }

        /// <summary>扇の矢：0.9秒ためて、扇形に5本（各8）。</summary>
        private IEnumerator FanShot()
        {
            busy = true;
            brain.BeginScripted();
            SkillBCount++;
            nextB = Time.time + 10f;
            Vector3 aim = AimDir();
            BossSkillKit.FaceFlat(transform, aim);
            SkillLineVfx.Line(transform.position, aim, 14f, 1.2f, new Color(1f, 0.7f, 0.2f), 0.9f);
            brain.Flash(new Color(1f, 0.55f, 0.2f));
            AudioService.Play(SoundId.EnemyWindup, transform.position);
            yield return new WaitForSeconds(0.9f);
            brain.FlashOff();
            if (health.IsDead) { busy = false; yield break; }
            Vector3 flat = new Vector3(aim.x, 0f, aim.z).normalized;
            for (int i = -2; i <= 2; i++)
            {
                Vector3 d = Quaternion.Euler(0f, i * 12f, 0f) * flat + Vector3.up * aim.normalized.y;
                ShootAt(d, 8f);
            }
            brain.EndScripted(1.0f);
            busy = false;
        }
    }
}
