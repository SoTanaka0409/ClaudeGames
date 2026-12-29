using System.Collections;
using System.Collections.Generic;
using SkyCrossing.Combat;
using SkyCrossing.Core;
using SkyCrossing.Data;
using SkyCrossing.Party;
using SkyCrossing.Player;
using SkyCrossing.UI;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SkyCrossing.Enemies
{
    /// <summary>
    /// 嵐の島の空賊の頭（G3）。技：跳びつぶし（最初から）／回転突進（後半）／嵐の輪（後半）／大嵐落とし（体力1/4以下の大技）。
    /// どの技も、当たる前に必ず予告（赤い輪・線・ため）が出る。強い攻めでも怯まない「ひるまない力」を持つ。
    /// 普通の戦いは EnemyBrain が行い、ここは技の出し入れだけ。
    /// </summary>
    [NoAutoStaticsCleanup]
    public sealed class StormBoss : MonoBehaviour
    {
        [SerializeField] private float stormRadius = 7f;
        [SerializeField] private float stormInterval = 5.5f;
        [SerializeField] private float stormDamage = 18f;
        [SerializeField] private float superArmor = 60f;

        private HealthComponent health;
        private EnemyBrain brain;
        private PrototypeHud hud;
        private bool phaseTwo;
        private bool busy;
        private Vector3 home;
        private float nextLeap, nextDash, nextUltimate;
        [SerializeField] private GameObject[] reserve;
        private readonly List<Vector3> safeSpots = new List<Vector3>();

        public bool PhaseTwo => phaseTwo;
        public int StormBursts { get; private set; }
        public int LeapCount { get; private set; }
        public int DashCount { get; private set; }
        public int UltimateCount { get; private set; }
        public int LastUltimateHits { get; private set; }
        public bool Busy => busy;
        public IReadOnlyList<Vector3> SafeSpots => safeSpots;
        public const float SafeRadius = 3.5f;
        public const float UltimateDamage = 45f;

        public void SetReserve(GameObject[] minions)
        {
            reserve = minions;
        }

        private void Awake()
        {
            health = GetComponent<HealthComponent>();
            brain = GetComponent<EnemyBrain>();
        }

        private void Start()
        {
            home = transform.position;
            if (brain != null) brain.SetSuperArmor(superArmor);
        }

        private void OnEnable()
        {
            if (health == null) health = GetComponent<HealthComponent>();
            if (health != null)
            {
                health.HealthChanged += OnHealthChanged;
                health.Died += OnBossDied;
            }
            nextLeap = Time.time + 4f;
            nextDash = Time.time + 6f;
            nextUltimate = Time.time + 2f;
        }

        private void OnDisable()
        {
            if (health != null)
            {
                health.HealthChanged -= OnHealthChanged;
                health.Died -= OnBossDied;
            }
            busy = false;
        }

        /// <summary>頭が倒れたら、手下も崩れる（寝ている手下は消える）。</summary>
        private void OnBossDied()
        {
            foreach (EnemyBrain e in transform.parent != null ? transform.parent.GetComponentsInChildren<EnemyBrain>(true) : new EnemyBrain[0])
            {
                if (e == null || e == brain || e.IsDead) continue;
                if (!e.gameObject.activeInHierarchy)
                {
                    Destroy(e.gameObject);
                    continue;
                }
                var h = e.GetComponent<HealthComponent>();
                if (h != null) h.TakeDamage(new DamageInfo(99999f, Team.Player, e.transform.position));
            }
        }

        private void OnHealthChanged(float current, float max)
        {
            if (!phaseTwo && current > 0f && current <= max * 0.5f)
            {
                StartPhaseTwo();
            }
        }

        private void Update()
        {
            if (busy || brain == null || health == null || health.IsDead || !brain.IsChasing || brain.Target == null)
            {
                return;
            }
            float now = Time.time;
            Vector3 to = brain.Target.position - transform.position;
            to.y = 0f;
            float dist = to.magnitude;
            if (health.Current <= health.Max * 0.25f && now >= nextUltimate)
            {
                StartCoroutine(Ultimate());
            }
            else if (phaseTwo && now >= nextDash && dist >= 4f && dist <= 18f)
            {
                StartCoroutine(SpinDash(to));
            }
            else if (now >= nextLeap && dist >= 4f && dist <= 20f)
            {
                StartCoroutine(LeapSlam(brain.Target.position));
            }
        }

        /// <summary>後半へ（試験からも呼べる）。</summary>
        public void StartPhaseTwo()
        {
            if (phaseTwo)
            {
                return;
            }
            phaseTwo = true;
            GameFeel.Shake(0.3f, 0.5f);
            GameFeel.FovKick(6f, 0.6f);
            SkillVfx.Ring(transform.position, stormRadius * 1.6f, new Color(0.7f, 0.5f, 1f), 1.0f);
            if (reserve != null)
            {
                foreach (GameObject m in reserve)
                {
                    if (m != null)
                    {
                        m.SetActive(true);
                        SkillVfx.Ring(m.transform.position, 2.5f, new Color(0.6f, 0.3f, 0.9f), 1.2f);
                    }
                }
            }
            GetHud()?.Toast("空賊の頭が、手下を呼んだ！");
            StartCoroutine(Storm());
        }

        private PrototypeHud GetHud()
        {
            if (hud == null) hud = Object.FindAnyObjectByType<PrototypeHud>();
            return hud;
        }

        // ───────── 試験・外部から技を出す ─────────
        public Coroutine ForceLeapSlam(Vector3 at) => StartCoroutine(LeapSlam(at));
        public Coroutine ForceSpinDash(Vector3 dir) => StartCoroutine(SpinDash(dir));
        public Coroutine ForceUltimate() => StartCoroutine(Ultimate());

        // ───────── 跳びつぶし ─────────
        private IEnumerator LeapSlam(Vector3 at)
        {
            busy = true;
            brain.BeginScripted();
            LeapCount++;
            nextLeap = Time.time + 9f;
            if (BossSkillKit.HasGround(at, out float gy)) at.y = gy;
            SkillVfx.Ring(at, 5f, new Color(1f, 0.25f, 0.2f), 1.0f);   // 予告
            brain.Flash(new Color(1f, 0.35f, 0.2f));
            AudioService.Play(SoundId.EnemyWindup, transform.position);
            yield return new WaitForSeconds(1.0f);
            brain.FlashOff();
            if (health.IsDead) { busy = false; yield break; }
            yield return BossSkillKit.LeapTo(transform, at, 6f, 0.55f);
            SkillVfx.Ring(at, 5f, new Color(1f, 0.7f, 0.3f), 0.35f);
            GameFeel.Shake(0.45f, 0.35f);
            BossSkillKit.HitParty(at, 5f, 26f, 7f);
            brain.EndScripted(1.0f);
            busy = false;
        }

        // ───────── 回転突進 ─────────
        private IEnumerator SpinDash(Vector3 toward)
        {
            busy = true;
            brain.BeginScripted();
            DashCount++;
            nextDash = Time.time + 12f;
            Vector3 dir = toward.sqrMagnitude > 0.01f ? toward.normalized : transform.forward;
            dir.y = 0f;
            BossSkillKit.FaceFlat(transform, dir);
            SkillLineVfx.Line(transform.position, dir, 18f, 3f, new Color(1f, 0.25f, 0.2f), 0.8f);
            brain.Flash(new Color(1f, 0.35f, 0.2f));
            AudioService.Play(SoundId.EnemyWindup, transform.position);
            yield return new WaitForSeconds(0.8f);
            brain.FlashOff();
            var hit = new HashSet<PartyMember>();
            float travelled = 0f;
            while (travelled < 18f && !health.IsDead)
            {
                float step = 24f * Time.deltaTime;
                Vector3 next = transform.position + dir * step;
                if (!BossSkillKit.HasGround(next, out float gy) || Mathf.Abs(gy - transform.position.y) > 1.5f)
                {
                    break;
                }
                next.y = gy;
                transform.position = next;
                transform.Rotate(0f, 900f * Time.deltaTime, 0f);
                travelled += step;
                BossSkillKit.HitParty(transform.position, 2.2f, 20f, 6f, hit);
                yield return null;
            }
            GameFeel.Shake(0.3f, 0.3f);
            brain.EndScripted(1.5f);   // 目が回って、すき
            busy = false;
        }

        // ───────── 大嵐落とし ─────────
        private IEnumerator Ultimate()
        {
            busy = true;
            nextUltimate = Time.time + 25f;
            brain.BeginScripted();
            UltimateCount++;
            yield return BossSkillKit.LeapTo(transform, home, 8f, 0.7f);
            // 安全な輪を3つ（島の真ん中のまわり）
            safeSpots.Clear();
            float a0 = Random.value * 360f;
            for (int i = 0; i < 3; i++)
            {
                Vector3 p = home + Quaternion.Euler(0f, a0 + i * 120f, 0f) * Vector3.forward * 9f;
                if (BossSkillKit.HasGround(p, out float gy)) p.y = gy;
                safeSpots.Add(p);
            }
            GetHud()?.Toast("大嵐落とし！ 青い輪の中へ！");
            GetHud()?.Dim(2.0f);
            brain.Flash(new Color(1f, 0.85f, 0.3f));
            SkillVfx.Ring(home, 24f, new Color(1f, 0.85f, 0.3f), 2.0f);
            foreach (Vector3 s in safeSpots)
            {
                SkillVfx.Ring(s, SafeRadius, new Color(0.3f, 0.7f, 1f), 2.0f);
            }
            AudioService.Play(SoundId.EnemyWindup, transform.position);
            yield return new WaitForSeconds(2.0f);
            brain.FlashOff();
            if (health.IsDead) { busy = false; yield break; }
            GameFeel.Shake(0.7f, 0.6f);
            GameFeel.FovKick(8f, 0.5f);
            SkillVfx.Ring(home, 24f, new Color(1f, 0.6f, 0.3f), 0.5f);
            LastUltimateHits = 0;
            var members = new List<PartyMember>();
            BossSkillKit.Alive(members);
            foreach (PartyMember m in members)
            {
                bool safe = false;
                foreach (Vector3 s in safeSpots)
                {
                    Vector3 d = m.transform.position - s;
                    d.y = 0f;
                    if (d.magnitude <= SafeRadius) { safe = true; break; }
                }
                if (!safe)
                {
                    m.Health.TakeDamage(new DamageInfo(UltimateDamage, Team.Enemy, m.transform.position + Vector3.up));
                    LastUltimateHits++;
                }
            }
            brain.EndScripted(3.0f);
            busy = false;
        }

        // ───────── 嵐の輪（後半） ─────────
        private IEnumerator Storm()
        {
            while (health != null && !health.IsDead)
            {
                yield return new WaitForSeconds(stormInterval);
                PlayerController target = PlayerController.Controlled != null ? PlayerController.Controlled : PlayerController.Main;
                if (target == null || health.IsDead)
                {
                    continue;
                }
                Vector3 at = target.transform.position;
                SkillVfx.Ring(at, stormRadius, new Color(1f, 0.4f, 0.4f), 1.2f);   // 予告
                yield return new WaitForSeconds(1.2f);
                if (health.IsDead)
                {
                    yield break;
                }
                SkillVfx.Ring(at, stormRadius, new Color(0.8f, 0.6f, 1f), 0.4f);
                StormBursts++;
                GameFeel.Shake(0.25f, 0.25f);
                foreach (PlayerController pc in Object.FindObjectsByType<PlayerController>(FindObjectsInactive.Exclude))
                {
                    Vector3 d = pc.transform.position - at;
                    d.y = 0f;
                    var hp = pc.GetComponent<HealthComponent>();
                    if (hp != null && d.magnitude <= stormRadius && !hp.IsDead)
                    {
                        hp.TakeDamage(new DamageInfo(stormDamage, Team.Enemy, pc.transform.position));
                    }
                }
            }
        }
    }
}
