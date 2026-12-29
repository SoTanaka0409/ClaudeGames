using System;
using SkyCrossing.Core;
using SkyCrossing.Data;
using SkyCrossing.Player;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SkyCrossing.World
{
    /// <summary>
    /// 雲の下へ落ちたとき・倒れたときに、最後に触れた灯台から再開させる。
    /// </summary>
    // 静的な値は Awake/OnEnable で毎回入れ直すので、自動の片付けは使わない。
    [NoAutoStaticsCleanup]
    public sealed class RespawnService : MonoBehaviour
    {
        [SerializeField] private PlayerController player;
        [SerializeField] private Transform defaultPoint;
        [SerializeField, Min(0f)] private float deathDelay = 2f;

        private Transform currentPoint;
        private float deadSince = -1f;

        /// <summary>再開したとき（理由：落下なら true）。</summary>
        public event Action<bool> Respawned;

        public static RespawnService Instance { get; private set; }

        public Transform DefaultPoint => defaultPoint;

        public Transform CurrentPoint => currentPoint != null ? currentPoint : defaultPoint;

        /// <summary>再開した回数（試験用）。</summary>
        public int RespawnCount { get; private set; }

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void Configure(PlayerController newPlayer, Transform newDefault)
        {
            player = newPlayer;
            defaultPoint = newDefault;
        }

        /// <summary>灯台に触れたとき、再開の場所を変える。</summary>
        /// <summary>見守るキャラを替える（操作するキャラを切り替えたとき）。</summary>
        public void SetPlayer(PlayerController newPlayer)
        {
            player = newPlayer;
            deadSince = -1f;
        }

        public void SetCheckpoint(Transform point)
        {
            currentPoint = point;
        }

        private void Update()
        {
            if (player == null)
            {
                return;
            }
            if (player.State == MoveState.DebugFly)
            {
                return;
            }

            float killHeight = player.Settings != null ? player.Settings.killHeight : -50f;
            // 再開地点より60mも下に落ちたら、島の外とみなして立て直す（高い島でも早く戻る）
            Transform cp = CurrentPoint;
            if (cp != null)
            {
                killHeight = Mathf.Max(killHeight, cp.position.y - 60f);
            }
            if (player.transform.position.y < killHeight)
            {
                Respawn(true);
                return;
            }

            if (player.State == MoveState.Dead)
            {
                if (deadSince < 0f)
                {
                    deadSince = Time.time;
                }
                else if (Time.time - deadSince >= deathDelay)
                {
                    Respawn(false);
                }
            }
            else
            {
                deadSince = -1f;
            }
        }

        /// <summary>再開の場所へ戻す。</summary>
        public void Respawn(bool fromFall)
        {
            Transform point = CurrentPoint;
            Vector3 pos = point != null ? point.position : Vector3.up * 50f;
            Quaternion rot = point != null ? point.rotation : Quaternion.identity;
            var health = player.GetComponent<HealthComponent>();
            if (health != null)
            {
                health.RestoreFull();
                health.SetInvulnerable(1.5f);
            }
            player.Revive();
            player.Teleport(pos, rot);
            deadSince = -1f;
            RespawnCount++;
            AudioService.Play(SoundId.Respawn, pos);
            Respawned?.Invoke(fromFall);
        }
    }
}
