using System;
using SkyCrossing.Combat;
using SkyCrossing.Core;
using SkyCrossing.Data;
using SkyCrossing.Player;
using UnityEngine;
using UnityEngine.AI;

namespace SkyCrossing.Enemies
{
    /// <summary>
    /// 敵の考え（剣兵・弓兵で共通）。
    /// 待つ → 主人公を見つけたら近づく（弓兵は距離をとる）→ ため → 攻撃 → 休む。
    /// 攻撃の前には、ためる時間（予告）がある。
    /// </summary>
    [RequireComponent(typeof(HealthComponent))]
    public sealed class EnemyBrain : MonoBehaviour
    {
        private enum Phase
        {
            Idle,
            Chase,
            Windup,
            Recover,
            Stagger,
            Dead,
            Scripted,   // 中ボス・ボスの技の最中（技の部品が動かす）
        }

        [SerializeField] private EnemyDefinition definition;
        [SerializeField] private CharacterAnimator anim;
        [SerializeField] private Renderer[] tintRenderers;

        private HealthComponent health;
        private NavMeshAgent agent;
        private Transform player;
        private HealthComponent playerHealth;
        private Phase phase = Phase.Idle;
        private float phaseEnd;
        private Vector3 home;
        private MaterialPropertyBlock block;
        private Color baseColor = Color.white;

        public event Action<EnemyBrain> Defeated;

        // ---- 大物の敵（中ボス・ボス）のための口 ----
        [SerializeField] private float superArmorThreshold;
        private float armorAccum;

        /// <summary>ひるむのを、「このダメージがたまるごとに1回」にする（0 なら、今までどおり当たるたびにひるむ）。</summary>
        public void SetSuperArmor(float threshold)
        {
            superArmorThreshold = threshold;
            armorAccum = 0f;
        }

        public float SuperArmorThreshold => superArmorThreshold;
        public bool IsStaggered => phase == Phase.Stagger;

        /// <summary>いま狙っている相手（技の部品が使う）。</summary>
        public Transform Target => player;

        /// <summary>追いかけている最中か（技を出してよい合図）。</summary>
        public bool IsChasing => phase == Phase.Chase || phase == Phase.Recover;

        public bool IsScripted => phase == Phase.Scripted;

        public CharacterAnimator Animator => anim;

        /// <summary>技の部品が動かすあいだ、普段の動きを止める。歩く部品は切る（位置を直接動かせるように）。</summary>
        public void BeginScripted()
        {
            if (phase == Phase.Dead) return;
            Stop();
            phase = Phase.Scripted;
            Tint(baseColor);
            if (agent != null && agent.enabled)
            {
                agent.enabled = false;
            }
        }

        /// <summary>技が終わった。recoverSeconds の間はすき（攻めどき）。歩く部品を、今の足もとの歩ける場所に戻す。</summary>
        public void EndScripted(float recoverSeconds)
        {
            if (phase == Phase.Dead) return;
            if (agent != null && !agent.enabled)
            {
                if (NavMesh.SamplePosition(transform.position, out NavMeshHit nh, 6f, NavMesh.AllAreas))
                {
                    agent.enabled = true;
                    agent.Warp(nh.position);
                }
            }
            phase = Phase.Recover;
            phaseEnd = Time.time + Mathf.Max(0.05f, recoverSeconds);
        }

        /// <summary>光らせる（技の予告・ため）。戻すときは baseColor。</summary>
        public void Flash(Color color) => Tint(color);

        public void FlashOff() => Tint(baseColor);

        public EnemyDefinition Definition => definition;
        public bool IsDead => phase == Phase.Dead;
        public HealthComponent Health => health;

        /// <summary>攻撃のために入っているか（予告の表示用）。</summary>
        public bool IsWindingUp => phase == Phase.Windup;

        /// <summary>主人公と戦っている最中か（曲の切り替え・体力の帯の表示用）。</summary>
        public bool IsEngaged => phase == Phase.Chase || phase == Phase.Windup || phase == Phase.Recover || phase == Phase.Stagger;

        public void Configure(EnemyDefinition newDefinition, CharacterAnimator newAnim, Renderer[] renderers, Color color)
        {
            definition = newDefinition;
            anim = newAnim;
            tintRenderers = renderers;
            baseColor = color;
        }

        private void Awake()
        {
            health = GetComponent<HealthComponent>();
            agent = GetComponent<NavMeshAgent>();
            block = new MaterialPropertyBlock();
            if (definition != null)
            {
                health.Configure(Team.Enemy, definition.maxHealth);
            }
            health.Damaged += OnDamaged;
            health.Died += OnDied;
        }

        private void Start()
        {
            home = transform.position;
            var pc = PlayerController.Main;
            if (pc != null)
            {
                player = pc.transform;
                playerHealth = pc.GetComponent<HealthComponent>();
            }
            if (agent != null && definition != null)
            {
                agent.speed = definition.moveSpeed;
                agent.stoppingDistance = definition.isRanged ? definition.preferredDistance * 0.8f : definition.attackRange * 0.8f;
            }
            Tint(baseColor);
        }

        private bool AgentReady => agent != null && agent.enabled && agent.isOnNavMesh;

        private void Update()
        {
            if (phase == Phase.Dead || definition == null)
            {
                return;
            }
            if (airborne)
            {
                return;
            }
            if (phase == Phase.Scripted)
            {
                RetargetIfNeeded();
                return;
            }
            RetargetIfNeeded();
            if (player == null)
            {
                return;
            }
            KeepPersonalSpace();

            Vector3 toPlayer = player.position - transform.position;
            float dist = toPlayer.magnitude;
            bool playerAlive = playerHealth == null || !playerHealth.IsDead;
            bool sameLevel = Mathf.Abs(toPlayer.y) < 6f;

            switch (phase)
            {
                case Phase.Idle:
                    anim?.PlayLoop(definition.isRanged ? "Idle_Loop" : "Sword_Idle");
                    if (playerAlive && dist < definition.aggroRange && sameLevel)
                    {
                        phase = Phase.Chase;
                    }
                    break;

                case Phase.Chase:
                    if (!playerAlive || dist > definition.aggroRange * 1.6f || !sameLevel)
                    {
                        phase = Phase.Idle;
                        MoveTo(home);
                        break;
                    }
                    float wanted = definition.isRanged ? definition.preferredDistance : definition.attackRange;
                    if (dist <= wanted + 0.3f)
                    {
                        Stop();
                        FaceFlat(toPlayer);
                        StartWindup();
                    }
                    else
                    {
                        MoveTo(player.position);
                        anim?.PlayLoop("Jog_Fwd_Loop");
                    }
                    break;

                case Phase.Windup:
                    FaceFlat(toPlayer);
                    float flash = Mathf.PingPong(Time.time * 8f, 1f);
                    Tint(Color.Lerp(baseColor, new Color(1f, 0.25f, 0.1f), flash));
                    if (Time.time >= phaseEnd)
                    {
                        Tint(baseColor);
                        Attack(toPlayer, dist);
                        phase = Phase.Recover;
                        phaseEnd = Time.time + definition.recover;
                    }
                    break;

                case Phase.Recover:
                case Phase.Stagger:
                    if (Time.time >= phaseEnd)
                    {
                        phase = Phase.Chase;
                    }
                    break;
            }
        }

        private void StartWindup()
        {
            phase = Phase.Windup;
            phaseEnd = Time.time + definition.windup;
            AudioService.Play(SoundId.EnemyWindup, transform.position);
            if (definition.isRanged && anim != null && anim.HasState("Enemy_Bow_Draw"))
            {
                anim.PlayOnce("Enemy_Bow_Draw", definition.windup);   // 弓を引く（ためる間の予告）
            }
            else
            {
                anim?.PlayLoop(definition.isRanged ? "Idle_Loop" : "Sword_Idle");
            }
        }

        private void Attack(Vector3 toPlayer, float dist)
        {
            if (definition.isRanged)
            {
                anim?.PlayOnce("OverhandThrow", 0.6f);
                AudioService.Play(SoundId.ArrowShoot, transform.position);
                Vector3 origin = transform.position + Vector3.up * 1.4f;
                Vector3 aim = (player.position + Vector3.up * 1.0f) - origin;
                Projectile.Spawn(origin + aim.normalized * 0.6f, aim.normalized, Team.Enemy, definition.damage,
                    definition.projectileSpeed, 0.25f, 3f, false, new Color(1f, 0.85f, 0.4f), new Vector3(0.12f, 0.12f, 0.9f));
            }
            else
            {
                anim?.PlayOnce("Sword_Attack", 0.6f);
                AudioService.Play(SoundId.SwordSwing1, transform.position);
                if (dist <= definition.attackRange + 0.6f && playerHealth != null)
                {
                    playerHealth.TakeDamage(new DamageInfo(definition.damage, Team.Enemy, player.position + Vector3.up));
                }
            }
        }

        private void OnDamaged(DamageInfo info)
        {
            if (phase == Phase.Dead)
            {
                return;
            }
            // 攻撃を受けると、少しひるむ（ため中でも止まる）。
            if (phase == Phase.Scripted)
            {
                AudioService.Play(SoundId.EnemyHurt, transform.position);
                return;   // 技の最中は、ひるまない
            }
            if (superArmorThreshold > 0f)
            {
                // 大物：ダメージがたまるごとに1回だけひるむ
                armorAccum += info.Amount;
                if (armorAccum < superArmorThreshold)
                {
                    AudioService.Play(SoundId.EnemyHurt, transform.position);
                    return;
                }
                armorAccum = 0f;
            }
            Tint(baseColor);
            AudioService.Play(SoundId.EnemyHurt, transform.position);
            anim?.PlayOnce("Hit_Chest", 0.35f);
            Stop();
            phase = Phase.Stagger;
            phaseEnd = Time.time + 0.4f;
        }

        private void OnDied()
        {
            phase = Phase.Dead;
            Stop();
            if (agent != null)
            {
                agent.enabled = false;
            }
            foreach (Collider c in GetComponentsInChildren<Collider>())
            {
                c.enabled = false;
            }
            Tint(new Color(0.35f, 0.35f, 0.35f));
            AudioService.Play(SoundId.EnemyDown, transform.position);
            anim?.PlayOnce("Death01", 999f);
            Defeated?.Invoke(this);
        }

        /// <summary>主人公と体が重ならないよう、近すぎたら少し離れる（すり抜けて見えるのを防ぐ）。</summary>
        private bool airborne;
        private float nextRetarget;

        /// <summary>今いる敵（仲間のAIが相手を探すのに使う。毎回の探し直しをしないため）。</summary>
        public static readonly System.Collections.Generic.List<EnemyBrain> Active = new System.Collections.Generic.List<EnemyBrain>();

        private void OnEnable() => Active.Add(this);

        private void OnDisable() => Active.Remove(this);

        /// <summary>吹き飛ばされて宙にいるか。</summary>
        public bool IsAirborne => airborne;

        /// <summary>
        /// 3人の仲間のうち、狙う相手を選ぶ（0.5秒ごと）。近い相手ほど、剣士（注意を引く）ほど狙われやすい。
        /// 仲間の名簿が空なら、今までどおり主人公だけを狙う。
        /// </summary>
        private void RetargetIfNeeded()
        {
            if (Time.time < nextRetarget || Party.PartyRoster.Members.Count == 0)
            {
                return;
            }
            nextRetarget = Time.time + 0.5f;
            Party.PartyMember best = Party.PartyRoster.PickTarget(transform.position);
            if (best != null)
            {
                player = best.transform;
                playerHealth = best.Health;
            }
        }

        /// <summary>
        /// 風で吹き飛ばす（突風・風の刃）。歩く道から外し、放物線で飛ばして、着いた所で歩く道に戻す。
        /// 島の縁から落ちて、元の高さより 25m 下まで行ったら倒れる（設計図 第7版 案B「吹き落とし」）。
        /// heavy（重い敵）は、飛ぶ量を減らす。
        /// </summary>
        public void Launch(Vector3 velocity)
        {
            if (phase == Phase.Dead || airborne || !gameObject.activeInHierarchy)
            {
                return;
            }
            StartCoroutine(LaunchRoutine(velocity));
        }

        private System.Collections.IEnumerator LaunchRoutine(Vector3 velocity)
        {
            airborne = true;
            phase = Phase.Stagger;
            if (agent != null)
            {
                agent.enabled = false;
            }
            float startY = transform.position.y;
            float t = 0f;
            const float gravity = 20f;
            while (true)
            {
                float dt = Time.deltaTime;
                t += dt;
                velocity.y -= gravity * dt;
                Vector3 step = velocity * dt;
                // 下へ向かっているときだけ、地面に着いたかを調べる（地形や岩をすり抜けない）
                if (velocity.y < 0f && Physics.Raycast(transform.position + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit,
                        0.5f - step.y + 0.05f, ~(1 << Data.GameData.CharacterLayer), QueryTriggerInteraction.Ignore))
                {
                    transform.position = hit.point;
                    break;
                }
                // 横の壁にも当たったら止める
                Vector3 flat = new Vector3(step.x, 0f, step.z);
                if (flat.sqrMagnitude > 0f && Physics.Raycast(transform.position + Vector3.up, flat.normalized, flat.magnitude + 0.4f,
                        ~(1 << Data.GameData.CharacterLayer), QueryTriggerInteraction.Ignore))
                {
                    velocity.x = velocity.z = 0f;
                    step.x = step.z = 0f;
                }
                transform.position += step;
                if (transform.position.y < startY - 25f || t > 8f)
                {
                    // 島から落ちた
                    health.TakeDamage(new DamageInfo(99999f, Team.Player, transform.position));
                    airborne = false;
                    yield break;
                }
                yield return null;
            }
            if (agent != null && phase != Phase.Dead)
            {
                if (NavMesh.SamplePosition(transform.position, out NavMeshHit nh, 3f, NavMesh.AllAreas))
                {
                    agent.enabled = true;
                    agent.Warp(nh.position);
                }
            }
            airborne = false;
            phaseEnd = Time.time + 0.5f;
        }

        private void KeepPersonalSpace()
        {
            if (!AgentReady || player == null)
            {
                return;
            }
            Vector3 away = transform.position - player.position;
            away.y = 0f;
            float d = away.magnitude;
            const float minDistance = 0.8f;
            if (d < minDistance)
            {
                Vector3 dir = d > 0.01f ? away / d : -transform.forward;
                agent.Move(dir * Mathf.Min(minDistance - d, 4f * Time.deltaTime));
            }
        }

        private void MoveTo(Vector3 target)
        {
            if (AgentReady)
            {
                agent.isStopped = false;
                agent.SetDestination(target);
            }
        }

        private void Stop()
        {
            if (AgentReady)
            {
                agent.isStopped = true;
                agent.ResetPath();
            }
        }

        private void FaceFlat(Vector3 dir)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), 540f * Time.deltaTime);
            }
        }

        private void Tint(Color color)
        {
            if (tintRenderers == null)
            {
                return;
            }
            foreach (Renderer r in tintRenderers)
            {
                if (r == null)
                {
                    continue;
                }
                r.GetPropertyBlock(block);
                block.SetColor("_BaseColor", color);
                r.SetPropertyBlock(block);
            }
        }
    }
}
