using SkyCrossing.Core;
using SkyCrossing.Data;
using SkyCrossing.World;
using UnityEngine;

namespace SkyCrossing.Player
{
    /// <summary>主人公の今の動き方。</summary>
    public enum MoveState
    {
        Ground,
        Air,
        Glide,
        WindCurrent,
        Dodge,
        Dead,
        DebugFly,
    }

    /// <summary>
    /// 主人公の移動（走る・ジャンプ・滑空・上昇気流・風の道・回避・試験飛行）。
    /// 数値は PlayerMovementSettings（仕様書 第5章）から読む。
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class PlayerController : MonoBehaviour
    {
        [SerializeField] private PlayerMovementSettings settings;
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private Transform cameraTransform;

        private CharacterController body;
        private HealthComponent health;
        private Vector3 velocity;
        private float dodgeEndTime;
        private Vector3 dodgeDirection;
        private float moveLockUntil;
        private WindCurrent currentWind;
        private float windDistance;
        private float lastWindExitTime = -10f;
        private float footstepTimer;
        private float airborneSince;

        /// <summary>今の動き方。</summary>
        public MoveState State { get; private set; } = MoveState.Air;

        /// <summary>滑空の体力（0〜上限）。</summary>
        public float Stamina { get; private set; }

        public float MaxStamina => settings != null ? settings.maxStamina : 100f;
        public float HorizontalSpeed => new Vector3(velocity.x, 0f, velocity.z).magnitude;
        public float VerticalSpeed => velocity.y;
        public bool IsGrounded => State == MoveState.Ground;
        public PlayerMovementSettings Settings => settings;

        /// <summary>今、人が操作しているキャラ（3人の仲間のうち1人。PartyManager が決める）。</summary>
        public static PlayerController Controlled { get; set; }

        /// <summary>操作しているキャラ。仲間の仕組みが無い場面では、場面の主人公。</summary>
        public static PlayerController Main => Controlled != null ? Controlled : FindAnyObjectByType<PlayerController>();

        /// <summary>走る速さの倍率（役職・武器から決まる）。</summary>
        public float SpeedScale { get; set; } = 1f;
        public PlayerInputReader Input => input;

        /// <summary>上昇気流の中にいるか（表示用）。</summary>
        public bool InUpdraft { get; private set; }

        private void Awake()
        {
            body = GetComponent<CharacterController>();
            health = GetComponent<HealthComponent>();
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<PlayerMovementSettings>();
            }
            if (input == null)
            {
                input = GetComponent<PlayerInputReader>();
            }
            Stamina = settings.maxStamina;
            if (health != null)
            {
                health.Died += OnDied;
                health.Damaged += info =>
                {
                    AudioService.Play(SoundId.PlayerHurt, transform.position);
                    GameFeel.Shake(0.25f, 0.25f);
                };
            }
        }

        private void Start()
        {
            if (cameraTransform == null && Camera.main != null)
            {
                cameraTransform = Camera.main.transform;
            }
        }

        /// <summary>シーンを組む道具から、部品をつなぐ。</summary>
        public void Configure(PlayerMovementSettings newSettings, PlayerInputReader newInput, Transform newCamera)
        {
            settings = newSettings;
            input = newInput;
            cameraTransform = newCamera;
        }

        /// <summary>吹き飛ばす（ボスの叩きつけなど）。地面に立っていれば浮かせる。</summary>
        public void Impulse(Vector3 v)
        {
            if (State == MoveState.Dead || State == MoveState.WindCurrent || State == MoveState.DebugFly) return;
            velocity += v;
            if (State == MoveState.Ground || State == MoveState.Dodge)
            {
                State = MoveState.Air;
                airborneSince = Time.time;
            }
        }

        /// <summary>しばらく移動を止める（剣を振っている間など）。</summary>
        public void LockMovement(float seconds)
        {
            moveLockUntil = Mathf.Max(moveLockUntil, Time.time + seconds);
        }

        /// <summary>決まった場所へ移す（再開・試験用）。</summary>
        public void Teleport(Vector3 position, Quaternion rotation)
        {
            body.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            body.enabled = true;
            velocity = Vector3.zero;
            currentWind = null;
            State = MoveState.Air;
            Stamina = settings.maxStamina;
        }

        /// <summary>試験飛行（落ちない・速く飛べる）にする／戻す。</summary>
        public void SetDebugFly(bool on)
        {
            State = on ? MoveState.DebugFly : MoveState.Air;
            velocity = Vector3.zero;
        }

        /// <summary>倒れた状態から戻す。</summary>
        public void Revive()
        {
            if (State == MoveState.Dead)
            {
                State = MoveState.Air;
            }
        }

        private void OnDied()
        {
            AudioService.Play(SoundId.PlayerDown, transform.position);
            State = MoveState.Dead;
            velocity = Vector3.zero;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            if (windBodyOff && State != MoveState.WindCurrent)
            {
                // 風に乗っている間は当たり判定を切っている。倒れるなどで途中で終わったら、必ず戻す
                body.enabled = true;
                windBodyOff = false;
            }

            if (input.DebugFlyPressed && State != MoveState.Dead)
            {
                State = State == MoveState.DebugFly ? MoveState.Air : MoveState.DebugFly;
                velocity = Vector3.zero;
            }

            Vector3 wish = WishDirection();
            float lift = Updraft.GetLift(transform.position, out liftRemaining);
            InUpdraft = lift > 0f;
            if (lift <= 0f)
            {
                updraftHover = 0f;
            }

            switch (State)
            {
                case MoveState.Dead:
                    velocity.x = 0f;
                    velocity.z = 0f;
                    velocity.y -= settings.gravity * dt;
                    break;
                case MoveState.DebugFly:
                    UpdateDebugFly(wish, dt);
                    return;
                case MoveState.WindCurrent:
                    UpdateWindCurrent(dt);
                    return;
                case MoveState.Dodge:
                    UpdateDodge(dt);
                    break;
                case MoveState.Glide:
                    UpdateGlide(wish, lift, dt);
                    break;
                default:
                    UpdateGroundOrAir(wish, lift, dt);
                    break;
            }

            Vector3 edgeWind = State == MoveState.Dead || State == MoveState.DebugFly ? Vector3.zero : SkyCrossing.World.IslandBoundary.Wind(transform.position);
            if (Controlled == this) SkyCrossing.World.IslandBoundary.Report(transform.position);
            CollisionFlags flags = body.Move((velocity + edgeWind) * dt);
            bool grounded = (flags & CollisionFlags.Below) != 0 || body.isGrounded || (velocity.y <= 0.01f && ProbeGround());
            if ((flags & CollisionFlags.Above) != 0 && velocity.y > 0f)
            {
                velocity.y = 0f;
            }

            if (State == MoveState.Dead)
            {
                return;
            }

            if (grounded && velocity.y <= 0.01f)
            {
                if (State == MoveState.Air || State == MoveState.Glide)
                {
                    State = MoveState.Ground;
                    if (Time.time - airborneSince > 0.25f)
                    {
                        AudioService.Play(SoundId.Land, transform.position);
                    }
                }
                velocity.y = -2f;
            }
            else if (State == MoveState.Ground)
            {
                State = MoveState.Air;
                airborneSince = Time.time;
            }

            if (State == MoveState.Ground && HorizontalSpeed > 1f)
            {
                footstepTimer -= dt;
                if (footstepTimer <= 0f)
                {
                    footstepTimer = HorizontalSpeed > 7.5f ? 0.28f : 0.36f;
                    AudioService.PlayFootstep(transform.position, Controlled == this);
                }
            }

            if (State == MoveState.Ground || State == MoveState.Air)
            {
                Stamina = Mathf.Min(settings.maxStamina, Stamina + settings.staminaRegenPerSecond * dt * (State == MoveState.Ground ? 1f : 0.25f));
            }

            TryEnterWindCurrent();
        }

        /// <summary>足もとに地面があるか、小さな球で調べる（立ち止まったときに「空中」と「地面」が交互にならないように）。</summary>
        private bool ProbeGround()
        {
            float r = body.radius * 0.9f;
            Vector3 feet = transform.position + body.center + Vector3.down * (body.height * 0.5f - body.radius);
            return Physics.SphereCast(feet + Vector3.up * 0.05f, r, Vector3.down, out _, body.skinWidth + 0.12f,
                ~(1 << Data.GameData.CharacterLayer), QueryTriggerInteraction.Ignore);
        }

        private Vector3 WishDirection()
        {
            Vector2 move = input.Move;
            if (Time.time < moveLockUntil)
            {
                move = Vector2.zero;
            }
            if (move.sqrMagnitude < 0.0001f)
            {
                return Vector3.zero;
            }
            if (input.IsVirtual)
            {
                // 仲間のAI：入力の Move は「世界の向き」(x=東, y=北) で入る
                Vector3 w = new Vector3(move.x, 0f, move.y);
                return w.sqrMagnitude > 1f ? w.normalized : w;
            }
            Vector3 forward = cameraTransform != null ? cameraTransform.forward : transform.forward;
            Vector3 right = cameraTransform != null ? cameraTransform.right : transform.right;
            forward.y = 0f;
            right.y = 0f;
            forward.Normalize();
            right.Normalize();
            Vector3 wish = forward * move.y + right * move.x;
            return wish.sqrMagnitude > 1f ? wish.normalized : wish;
        }

        // 上昇気流（2026-12-29）：柱の中に入れば、地面に立っていても自動で上がる。てっぺんでふわっと止まり、Space で滑空へ移れる
        private const float UpdraftRiseSpeed = 14f;
        private const float UpdraftTopBand = 2f;
        private const float UpdraftHoverMax = 4f;
        private float liftRemaining = float.MaxValue;
        private float updraftHover;

        /// <summary>上昇気流の中での、目標の上向きの速さ（てっぺん 2m 手前から 0 へ）。</summary>
        private float UpdraftTargetY()
        {
            if (liftRemaining < UpdraftTopBand)
            {
                updraftHover += Time.deltaTime;
                return 0f;
            }
            return UpdraftRiseSpeed * Mathf.Clamp01((liftRemaining - UpdraftTopBand) / 4f + 0.35f);
        }

        private bool UpdraftActive(float lift) => lift > 0f && updraftHover < UpdraftHoverMax;

        private void UpdateGroundOrAir(Vector3 wish, float lift, float dt)
        {
            if (lift > 0f && State == MoveState.Ground && UpdraftActive(lift))
            {
                State = MoveState.Air;   // 地面に立っていても、気流に入れば浮く（ジャンプ不要）
                velocity.y = Mathf.Max(velocity.y, 3f);
                airborneSince = Time.time;
            }
            bool onGround = State == MoveState.Ground;
            float speed = (input.DashHeld && onGround ? settings.dashSpeed : settings.runSpeed) * SpeedScale;
            Vector3 target = wish * speed;
            float accel = onGround ? 40f : 12f;
            Vector3 horizontal = Vector3.MoveTowards(new Vector3(velocity.x, 0f, velocity.z), target, accel * dt);
            velocity.x = horizontal.x;
            velocity.z = horizontal.z;
            Face(wish, dt);

            if (input.DodgePressed && onGround)
            {
                dodgeDirection = wish.sqrMagnitude > 0.01f ? wish.normalized : transform.forward;
                dodgeEndTime = Time.time + settings.dodgeDuration;
                if (health != null)
                {
                    health.SetInvulnerable(settings.dodgeInvulnerable);
                }
                State = MoveState.Dodge;
                AudioService.Play(SoundId.Dodge, transform.position);
                GameFeel.FovKick(5f, 0.3f);
                return;
            }

            if (onGround && input.JumpPressed && Time.time >= moveLockUntil)
            {
                velocity.y = Mathf.Sqrt(2f * settings.gravity * settings.jumpHeight);
                State = MoveState.Air;
                airborneSince = Time.time;
                AudioService.Play(SoundId.Jump, transform.position);
                return;
            }

            if (!onGround && input.JumpPressed && Stamina > 1f)
            {
                State = MoveState.Glide;
                AudioService.Play(SoundId.GlideStart, transform.position);
                if (velocity.y < 0f)
                {
                    velocity.y = Mathf.Max(velocity.y, -settings.glideSinkSpeed);
                }
                return;
            }

            if (UpdraftActive(lift))
            {
                velocity.y = Mathf.MoveTowards(velocity.y, UpdraftTargetY(), 40f * dt);
                Stamina = Mathf.Min(settings.maxStamina, Stamina + settings.staminaRegenPerSecond * dt);   // 柱の中では減らず、少し戻る
            }
            else
            {
                velocity.y -= settings.gravity * dt;
            }
            velocity.y = Mathf.Max(velocity.y, -55f);
        }

        private void UpdateGlide(Vector3 wish, float lift, float dt)
        {
            if (!UpdraftActive(lift))
            {
                Stamina -= settings.glideStaminaPerSecond * dt;   // 上昇気流の中では減らない
            }
            if (input.JumpPressed || Stamina <= 0f)
            {
                Stamina = Mathf.Max(0f, Stamina);
                State = MoveState.Air;
                return;
            }

            Vector3 facing = transform.forward;
            if (wish.sqrMagnitude > 0.01f)
            {
                facing = Vector3.Slerp(facing, wish.normalized, 2.5f * dt);
                facing.y = 0f;
                facing.Normalize();
                transform.rotation = Quaternion.LookRotation(facing);
            }
            float forwardSpeed = settings.glideForwardSpeed * (wish.sqrMagnitude > 0.01f ? 1f : 0.6f);
            Vector3 horizontal = Vector3.MoveTowards(new Vector3(velocity.x, 0f, velocity.z), facing * forwardSpeed, 20f * dt);
            velocity.x = horizontal.x;
            velocity.z = horizontal.z;

            float targetY = UpdraftActive(lift) ? Mathf.Min(UpdraftTargetY(), settings.updraftSpeed + 2f) : -settings.glideSinkSpeed;
            velocity.y = Mathf.MoveTowards(velocity.y, targetY, (lift > 0f ? 25f : 15f) * dt);
        }

        private void UpdateDodge(float dt)
        {
            velocity.x = dodgeDirection.x * settings.dodgeSpeed;
            velocity.z = dodgeDirection.z * settings.dodgeSpeed;
            velocity.y -= settings.gravity * dt;
            Face(dodgeDirection, dt * 3f);
            if (Time.time >= dodgeEndTime)
            {
                State = body.isGrounded ? MoveState.Ground : MoveState.Air;
                velocity.x *= 0.4f;
                velocity.z *= 0.4f;
            }
        }

        private void Face(Vector3 wish, float dt)
        {
            if (wish.sqrMagnitude < 0.01f)
            {
                return;
            }
            Quaternion target = Quaternion.LookRotation(new Vector3(wish.x, 0f, wish.z));
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, settings.turnSpeed * dt);
        }

        private bool windBodyOff;

        /// <summary>風の道の終点に着いたとき（新しい位置）。仲間を呼びそろえるために使う。</summary>
        public static event System.Action<PlayerController, Vector3> WindLanded;

        private void TryEnterWindCurrent()
        {
            // 地面に立ったまま入り口に入っても乗れる（2026-12-29：地面だと乗れず、仲間だけ乗る不具合の直し）
            if (State != MoveState.Air && State != MoveState.Glide && State != MoveState.Ground)
            {
                return;
            }
            if (Time.time - lastWindExitTime < 1.5f)
            {
                return;
            }
            WindCurrent wind = WindCurrent.FindEntry(transform.position);
            if (wind == null)
            {
                return;
            }
            currentWind = wind;
            windDistance = 0f;
            State = MoveState.WindCurrent;
            body.enabled = false;   // 乗っている間は、岩などに止められないよう、当たり判定を切って位置を直接動かす
            windBodyOff = true;
            AudioService.Play(SoundId.WindCurrent, transform.position);
        }

        private void UpdateWindCurrent(float dt)
        {
            if (currentWind == null || !currentWind.IsActive)
            {
                ExitWindCurrent(Vector3.forward);
                return;
            }
            windDistance += settings.windCurrentSpeed * dt;
            float length = currentWind.Length;
            if (windDistance >= length)
            {
                ExitWindCurrent(currentWind.DirectionAt(length));
                return;
            }
            Vector3 targetPos = currentWind.PositionAt(windDistance);
            Vector3 dir = currentWind.DirectionAt(windDistance);
            transform.position = targetPos;
            velocity = dir * settings.windCurrentSpeed;
            Vector3 flat = new Vector3(dir.x, 0f, dir.z);
            if (flat.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(flat);
            }
        }

        private void ExitWindCurrent(Vector3 dir)
        {
            WindCurrent leaving = currentWind;
            currentWind = null;
            lastWindExitTime = Time.time;
            if (windBodyOff)
            {
                body.enabled = true;
                windBodyOff = false;
            }
            if (leaving != null && leaving.LandAtEnd)
            {
                // 終点では、足場の上に確実に降ろす（面が見つからなければ、終点にそのまま置く）
                Vector3 end = transform.position;
                Vector3 land = end;
                if (Physics.Raycast(end + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 25f, ~(1 << GameData.CharacterLayer), QueryTriggerInteraction.Ignore))
                {
                    land = hit.point + Vector3.up * 0.1f;
                }
                Vector3 flatDir = new Vector3(dir.x, 0f, dir.z);
                Teleport(land, flatDir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(flatDir) : transform.rotation);
                State = MoveState.Ground;
                WindLanded?.Invoke(this, land);
                return;
            }
            velocity = dir.normalized * settings.glideForwardSpeed;
            velocity.y = 0f;
            State = Stamina > 1f ? MoveState.Glide : MoveState.Air;
        }

        private static readonly Collider[] Overlaps = new Collider[16];
        private CapsuleCollider probe;

        /// <summary>
        /// 念のための押し出し：体が何かの当たりの中に入っていたら、いちばん近い外へ押し出す（地形の継ぎ目・動く物など）。
        /// 試験飛行（すり抜ける機能）のときはしない。
        /// </summary>
        private void LateUpdate()
        {
            if (State == MoveState.DebugFly || body == null || !body.enabled)
            {
                return;
            }
            if (probe == null)
            {
                // CharacterController は「重なりの深さ」を測る道具に使えないので、同じ大きさの見えないカプセルで測る
                var go = new GameObject("PenetrationProbe");
                go.layer = Data.GameData.CharacterLayer;
                go.transform.SetParent(transform, false);
                probe = go.AddComponent<CapsuleCollider>();
                probe.isTrigger = true;
                probe.direction = 1;
            }
            probe.center = body.center;
            probe.radius = body.radius;
            probe.height = body.height;
            for (int pass = 0; pass < 3; pass++)
            {
                if (!PushOutOnce())
                {
                    break;
                }
            }
        }

        private bool PushOutOnce()
        {
            float radius = body.radius;
            float half = Mathf.Max(0f, body.height * 0.5f - radius);
            Vector3 center = transform.position + body.center;
            int count = Physics.OverlapCapsuleNonAlloc(center + Vector3.up * half, center - Vector3.up * half, radius,
                Overlaps, ~(1 << Data.GameData.CharacterLayer), QueryTriggerInteraction.Ignore);
            Vector3 push = Vector3.zero;
            for (int i = 0; i < count; i++)
            {
                Collider other = Overlaps[i];
                if (other == null || other.transform.IsChildOf(transform))
                {
                    continue;
                }
                if (Physics.ComputePenetration(probe, transform.position, transform.rotation,
                        other, other.transform.position, other.transform.rotation, out Vector3 dir, out float dist) && dist > 0.01f)
                {
                    push += dir * dist;
                }
            }
            if (push.sqrMagnitude > 0.0001f)
            {
                body.enabled = false;
                transform.position += push;
                body.enabled = true;
                Physics.SyncTransforms();
                PushOutCount++;
                return true;
            }
            return false;
        }

        /// <summary>押し出した回数（確認用）。</summary>
        public int PushOutCount { get; private set; }

        private void UpdateDebugFly(Vector3 wish, float dt)
        {
            Vector3 dir = wish;
            if (cameraTransform != null && input.Move.y != 0f)
            {
                dir = cameraTransform.forward * input.Move.y + cameraTransform.right * input.Move.x;
            }
            if (input.JumpHeld)
            {
                dir += Vector3.up;
            }
            float speed = input.DashHeld ? 250f : 60f;
            velocity = dir.normalized * speed;
            body.enabled = false;
            transform.position += velocity * dt;
            body.enabled = true;
            Face(new Vector3(dir.x, 0f, dir.z), dt);
        }
    }
}
