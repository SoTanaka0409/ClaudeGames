using SkyCrossing.Combat;
using SkyCrossing.Core;
using SkyCrossing.Data;
using SkyCrossing.Enemies;
using SkyCrossing.Player;
using UnityEngine;

namespace SkyCrossing.Party
{
    /// <summary>
    /// 操作していない仲間のAI（設計図 第9版 3-2）。
    /// ・剣士：近づいて切る。敵の注意を引く。攻撃の前触れを見たら回避する。
    /// ・魔法使い：8〜15m 離れて撃つ。近づかれたら下がって距離を保つ。
    /// ・ヒーラー：仲間の体力が 4割を切ったら回復。守りの風で支える。仲間の後ろの安全な所に立つ。倒れた仲間を起こす。
    /// 共通：主人公から 20m 以上離れたら戻る。崖の縁から 2m 以内には入らない。
    /// 「次に何をするか」は 1秒に5回だけ考え、動きは毎コマ（120 FPS を守るため）。
    /// </summary>
    [RequireComponent(typeof(PartyMember))]
    public sealed class CompanionBrain : MonoBehaviour
    {
        private enum Mode { Follow, Fight, Retreat, Heal, Revive, Down }

        [SerializeField, Min(0.05f)] private float thinkInterval = 0.2f;
        [SerializeField] private int followSlot = 1;

        private PartyMember self;
        private float nextThink;
        private Mode mode;
        private EnemyBrain targetEnemy;
        private PartyMember targetAlly;
        private Vector3 destination;
        private float stopDistance = 1f;
        private float nextAttack;
        private float nextDodge;
        private float reviveStart = -1f;
        private Vector3 lastPos;
        private float stuckTime;
        private float leaderAirTime;

        public string ModeName => mode.ToString();
        public EnemyBrain TargetEnemy => targetEnemy;

        public void Configure(int slot) => followSlot = slot;

        private void Awake()
        {
            self = GetComponent<PartyMember>();
            // 3人が同じコマに考えないよう、考える時刻をずらす
            nextThink = Time.time + Random.Range(0f, thinkInterval);
        }

        private PlayerInputReader In => self.Input;
        private JobDefinition Job => self.Build != null ? self.Build.Job : null;
        private PlayerController Leader => PlayerController.Controlled;

        private void Update()
        {
            if (In == null || !In.IsVirtual || Leader == null || Leader == self.Controller)
            {
                return;
            }
            if (self.Health.IsDead)
            {
                mode = Mode.Down;
                In.ClearVirtual();
                return;
            }
            if (Time.time >= nextThink)
            {
                nextThink = Time.time + thinkInterval;
                Think();
            }
            Steer();
            Act();
        }

        // ───────── 考える（1秒に5回） ─────────
        private void Think()
        {
            Transform leader = Leader.transform;
            float toLeader = Vector3.Distance(transform.position, leader.position);

            // 島から落ちた・遠すぎる・主人公が空を渡っている → 主人公のそばへ風で戻る
            bool leaderFlying = Leader.State == MoveState.Glide || Leader.State == MoveState.WindCurrent || Leader.State == MoveState.Air;
            leaderAirTime = leaderFlying ? leaderAirTime + thinkInterval : 0f;
            float killHeight = self.Controller.Settings != null ? self.Controller.Settings.killHeight : -50f;
            if (Leader.State != MoveState.WindCurrent && (transform.position.y < killHeight + 10f || toLeader > 40f || (toLeader > 20f && Leader.IsGrounded) || (leaderAirTime > 1.5f && toLeader > 15f && Leader.IsGrounded)))
            {
                WarpToLeader();
                return;
            }

            targetAlly = null;
            JobDefinition job = Job;
            PassiveKind passive = job != null ? job.passive : PassiveKind.None;

            // ヒーラー：倒れた仲間を起こす → 弱った仲間を回復
            if (passive == PassiveKind.Revive)
            {
                PartyMember down = NearestAlly(m => m.Health.IsDead, 12f);
                if (down != null)
                {
                    mode = Mode.Revive;
                    targetAlly = down;
                    destination = down.transform.position;
                    stopDistance = 1.4f;
                    return;
                }
                PartyMember hurt = NearestAlly(m => !m.Health.IsDead && m.Health.Current < m.Health.Max * 0.4f, 15f);
                if (hurt != null && self.Combat.SkillAt(0) != null && self.Combat.CooldownLeft(0) <= 0f && self.Combat.Energy >= self.Combat.SkillAt(0).energyCost)
                {
                    mode = Mode.Heal;
                    targetAlly = hurt;
                    destination = hurt.transform.position;
                    stopDistance = Mathf.Max(1f, self.Combat.SkillAt(0).radius * 0.7f);
                    return;
                }
            }

            targetEnemy = PickEnemy(leader.position);
            if (targetEnemy == null)
            {
                mode = Mode.Follow;
                destination = FollowPoint(leader);
                stopDistance = 1.2f;
                return;
            }

            float range = job != null ? job.preferredRange : 1.6f;
            float retreat = job != null ? job.retreatRange : 0f;
            Vector3 toEnemy = targetEnemy.transform.position - transform.position;
            toEnemy.y = 0f;
            float d = toEnemy.magnitude;
            if (retreat > 0f && d < retreat)
            {
                // 近づかれた：敵と反対へ下がる（ヒーラーは仲間の後ろへ）
                mode = Mode.Retreat;
                destination = transform.position - toEnemy.normalized * (range - d + 1f);
                stopDistance = 0.5f;
            }
            else
            {
                mode = Mode.Fight;
                // ちょうどよい距離の所へ（剣士は敵の目の前、魔法使い・ヒーラーは離れた所）
                destination = targetEnemy.transform.position - toEnemy.normalized * range;
                if (passive == PassiveKind.Revive)
                {
                    // ヒーラー：仲間と敵の間に入らず、主人公の後ろに立つ
                    Vector3 away = (leader.position - targetEnemy.transform.position);
                    away.y = 0f;
                    destination = leader.position + away.normalized * 4f;
                }
                stopDistance = passive == PassiveKind.Taunt ? 0.4f : 1.5f;
            }
        }

        private EnemyBrain PickEnemy(Vector3 leaderPos)
        {
            EnemyBrain best = null;
            float bestD = float.MaxValue;
            foreach (EnemyBrain e in EnemyBrain.Active)
            {
                if (e == null || e.IsDead)
                {
                    continue;
                }
                float dSelf = Vector3.Distance(e.transform.position, transform.position);
                float dLeader = Vector3.Distance(e.transform.position, leaderPos);
                if (Mathf.Abs(e.transform.position.y - transform.position.y) > 6f)
                {
                    continue;
                }
                // 主人公の近く（15m）で戦っている敵か、自分のすぐ近く（10m）の敵だけを相手にする
                if (!((dLeader < 15f && e.IsEngaged) || dSelf < 10f))
                {
                    continue;
                }
                if (dSelf < bestD)
                {
                    bestD = dSelf;
                    best = e;
                }
            }
            return best;
        }

        private PartyMember NearestAlly(System.Predicate<PartyMember> match, float within)
        {
            PartyMember best = null;
            float bestD = within;
            foreach (PartyMember m in PartyRoster.Members)
            {
                if (m == null || m == self || m.Health == null || !match(m))
                {
                    continue;
                }
                float d = Vector3.Distance(m.transform.position, transform.position);
                if (d < bestD)
                {
                    bestD = d;
                    best = m;
                }
            }
            return best;
        }

        private Vector3 FollowPoint(Transform leader)
        {
            Vector3 back = -leader.forward;
            back.y = 0f;
            Vector3 right = leader.right;
            right.y = 0f;
            float side = followSlot % 2 == 1 ? 2.7f : -2.7f;
            return leader.position + back.normalized * 3.2f + right.normalized * side;
        }

        private void WarpToLeader()
        {
            Transform leader = Leader.transform;
            Vector3 p = GroundPoint(FollowPoint(leader), leader.position.y);
            self.Controller.Teleport(p, leader.rotation);
            SkillVfx.Ring(p, 1.2f, new Color(0.7f, 0.95f, 1f), 0.5f);
            In.ClearVirtual();
            mode = Mode.Follow;
            stuckTime = 0f;
        }

        /// <summary>その場所の地面（無ければ、目安の高さ）。</summary>
        public static Vector3 GroundPoint(Vector3 p, float fallbackY)
        {
            if (Physics.Raycast(new Vector3(p.x, fallbackY + 6f, p.z), Vector3.down, out RaycastHit hit, 20f, ~(1 << GameData.CharacterLayer), QueryTriggerInteraction.Ignore))
            {
                return hit.point + Vector3.up * 0.05f;
            }
            return new Vector3(p.x, fallbackY, p.z);
        }

        // ───────── 動く（毎コマ） ─────────
        private void Steer()
        {
            Vector3 to = destination - transform.position;
            to.y = 0f;
            float d = to.magnitude;
            if (d <= stopDistance || mode == Mode.Down)
            {
                In.VirtualMove = Vector2.zero;
                In.VirtualDash = false;
                stuckTime = 0f;
                lastPos = transform.position;
                return;
            }
            Vector3 dir = SafeDirection(to / d);
            In.VirtualMove = new Vector2(dir.x, dir.z) * Mathf.Clamp01(d / 1.5f + 0.3f);
            In.VirtualDash = d > 8f && mode != Mode.Fight;

            // 段差などで止まったら、ジャンプしてみる
            float moved = (transform.position - lastPos).magnitude;
            stuckTime = moved < 0.6f * Time.deltaTime && dir.sqrMagnitude > 0.01f ? stuckTime + Time.deltaTime : 0f;
            if (stuckTime > 0.6f && self.Controller.IsGrounded)
            {
                In.PressJump();
                stuckTime = 0f;
            }
            lastPos = transform.position;
        }

        /// <summary>崖の縁（2m 先に地面が無い・3m 以上の段差）へは進まない。左右に少しずつ向きを変えて探す。</summary>
        private Vector3 SafeDirection(Vector3 wanted)
        {
            float[] tries = { 0f, 35f, -35f, 70f, -70f, 110f, -110f };
            foreach (float a in tries)
            {
                Vector3 dir = Quaternion.Euler(0f, a, 0f) * wanted;
                if (IsSafe(dir))
                {
                    return dir;
                }
            }
            return Vector3.zero;
        }

        private bool IsSafe(Vector3 dir)
        {
            Vector3 probe = transform.position + dir * 2f + Vector3.up * 3f;
            if (!Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 9f, ~(1 << GameData.CharacterLayer), QueryTriggerInteraction.Ignore))
            {
                return false;
            }
            return hit.point.y > transform.position.y - 3f;
        }

        // ───────── 戦う・支える ─────────
        private void Act()
        {
            PlayerCombat combat = self.Combat;
            JobDefinition job = Job;
            if (combat == null || job == null)
            {
                return;
            }
            switch (mode)
            {
                case Mode.Revive:
                    if (targetAlly != null && targetAlly.Health.IsDead && Vector3.Distance(transform.position, targetAlly.transform.position) <= 1.8f)
                    {
                        if (reviveStart < 0f)
                        {
                            reviveStart = Time.time;
                            self.Controller.LockMovement(1.5f);
                            var driver = GetComponent<PlayerAnimationDriver>();
                            if (driver != null && driver.HasState("Revive_Ally"))
                            {
                                driver.PlayAction("Revive_Ally", 1.5f);
                            }
                        }
                        else if (Time.time - reviveStart >= 1.5f)
                        {
                            PartyManager.ReviveMember(targetAlly, 0.4f);
                            reviveStart = -1f;
                        }
                    }
                    else
                    {
                        reviveStart = -1f;
                    }
                    return;

                case Mode.Heal:
                    if (targetAlly != null && Vector3.Distance(transform.position, targetAlly.transform.position) <= combat.SkillAt(0).radius)
                    {
                        combat.TryUseSkill(0);
                    }
                    return;
            }
            reviveStart = -1f;

            if (targetEnemy == null || targetEnemy.IsDead)
            {
                return;
            }
            Vector3 toEnemy = targetEnemy.transform.position + Vector3.up - (transform.position + Vector3.up * 1.2f);
            float dist = new Vector3(toEnemy.x, 0f, toEnemy.z).magnitude;
            In.VirtualAim = toEnemy.normalized;

            // 前触れを見たら回避（剣士だけでなく、近くにいる全員）
            if (targetEnemy.IsWindingUp && dist < 3.2f && Time.time >= nextDodge && self.Controller.IsGrounded)
            {
                Vector3 side = Vector3.Cross(Vector3.up, toEnemy).normalized * (Random.value < 0.5f ? 1f : -1f) - toEnemy.normalized * 0.5f;
                In.VirtualMove = new Vector2(side.x, side.z);
                In.PressDodge();
                nextDodge = Time.time + 1.6f;
                return;
            }

            // 大技ゲージがたまっていて、敵が2体以上まわりにいるなら、必殺技
            if (combat.UltimateReady && CountEnemiesNear(transform.position, 7f) >= 2 && combat.TryUseUltimate())
            {
                nextAttack = Time.time + 1f;
                return;
            }
            if (Time.time < nextAttack)
            {
                return;
            }
            switch (job.basicAttack)
            {
                case BasicAttackKind.SwordCombo:
                    if (dist < 6f && dist > 3.5f && combat.TryUseSkill(0))
                    {
                        nextAttack = Time.time + 0.6f;
                    }
                    else if (dist <= job.preferredRange + 0.8f)
                    {
                        FaceEnemy(toEnemy);
                        In.PressAttack();
                        nextAttack = Time.time + 0.5f;
                    }
                    break;

                case BasicAttackKind.WindBolt:
                    if (dist < 4.5f && CountEnemiesNear(transform.position, 4.5f) >= 2 && combat.TryUseSkill(1))
                    {
                        nextAttack = Time.time + 0.8f;
                    }
                    else if (dist < 5f && combat.TryUseSkill(0))
                    {
                        nextAttack = Time.time + 0.8f;
                    }
                    else if (dist <= 15f)
                    {
                        In.PressAttack();
                        nextAttack = Time.time + 0.3f;
                    }
                    break;

                case BasicAttackKind.ShieldBash:
                    // 盾使い：矢を撃つ敵が遠くにいたら風の壁、2体以上に囲まれたら呼びの声、近ければ盾で押す
                    if (targetEnemy.Definition != null && targetEnemy.Definition.isRanged && dist > 6f && dist < 20f && combat.TryUseSkill(0))
                    {
                        nextAttack = Time.time + 0.8f;
                    }
                    else if (CountEnemiesNear(transform.position, 6f) >= 2 && combat.TryUseSkill(1))
                    {
                        nextAttack = Time.time + 0.8f;
                    }
                    else if (dist <= job.preferredRange + 0.9f)
                    {
                        FaceEnemy(toEnemy);
                        In.PressAttack();
                        nextAttack = Time.time + 0.55f;
                    }
                    break;

                case BasicAttackKind.ArrowShot:
                    // 弓使い：近づかれたら風足で後ろへ、遠くからは三つ矢と普通の矢
                    if (dist < 4f && combat.TryUseSkill(1))
                    {
                        nextAttack = Time.time + 0.6f;
                    }
                    else if (dist >= 4f && dist < 16f && CountEnemiesNear(targetEnemy.transform.position, 3f) >= 1 && combat.TryUseSkill(0))
                    {
                        nextAttack = Time.time + 1.0f;
                    }
                    else if (dist <= 18f)
                    {
                        FaceEnemy(toEnemy);
                        In.PressAttack();
                        nextAttack = Time.time + 0.7f;
                    }
                    break;

                case BasicAttackKind.StaffStrike:
                    // ヒーラー：守りの風は、仲間が戦っていて誰かが7割を切ったら
                    if (NearestAlly(m => !m.Health.IsDead && m.Health.Current < m.Health.Max * 0.7f, 8f) != null && combat.TryUseSkill(1))
                    {
                        nextAttack = Time.time + 0.8f;
                    }
                    else if (dist <= 2f)
                    {
                        FaceEnemy(toEnemy);
                        In.PressAttack();
                        nextAttack = Time.time + 0.7f;
                    }
                    break;
            }
        }

        private void FaceEnemy(Vector3 toEnemy)
        {
            Vector3 flat = new Vector3(toEnemy.x, 0f, toEnemy.z);
            if (flat.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(flat);
            }
        }

        private static int CountEnemiesNear(Vector3 p, float r)
        {
            int n = 0;
            foreach (EnemyBrain e in EnemyBrain.Active)
            {
                if (e != null && !e.IsDead && Vector3.Distance(e.transform.position, p) <= r)
                {
                    n++;
                }
            }
            return n;
        }
    }
}
