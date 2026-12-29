using SkyCrossing.Core;
using SkyCrossing.Data;
using SkyCrossing.Player;
using UnityEngine;

namespace SkyCrossing.World
{
    /// <summary>
    /// 灯台（再開の場所）。主人公が近づくと、ここが再開の場所になる。
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class Checkpoint : MonoBehaviour
    {
        private static readonly System.Collections.Generic.List<Checkpoint> AllPoints = new System.Collections.Generic.List<Checkpoint>();

        /// <summary>灯台すべて（案内の目的地を探すため）。</summary>
        public static System.Collections.Generic.IReadOnlyList<Checkpoint> Instances => AllPoints;

        private void OnEnable() => AllPoints.Add(this);

        private void OnDisable() => AllPoints.Remove(this);

        [SerializeField, Min(1f)] private float radius = 6f;
        [SerializeField] private Transform spawnPoint;

        /// <summary>再開する場所（保存で使う）。</summary>
        public Transform SpawnPoint => spawnPoint != null ? spawnPoint : transform;
        [SerializeField] private Renderer lamp;

        private PlayerController player;
        private bool lit;

        public bool IsLit => lit;

        public void Configure(Transform newSpawn, Renderer newLamp, float newRadius)
        {
            spawnPoint = newSpawn;
            lamp = newLamp;
            radius = newRadius;
        }

        private void Start()
        {
            player = PlayerController.Main;
            ApplyLamp();
        }

        private void Update()
        {
            if (PlayerController.Controlled != null)
            {
                player = PlayerController.Controlled;
            }
            if (player == null || RespawnService.Instance == null)
            {
                return;
            }
            Transform target = spawnPoint != null ? spawnPoint : transform;
            if (RespawnService.Instance.CurrentPoint == target)
            {
                SetLit(true);
                return;
            }
            if ((player.transform.position - transform.position).sqrMagnitude <= radius * radius)
            {
                RespawnService.Instance.SetCheckpoint(target);
                AudioService.Play(SoundId.CheckpointLit, transform.position);
                SetLit(true);
                GameSession.Save();   // 灯台に着いたら保存（タイトルから始めたときだけ）
            }
            else
            {
                SetLit(false);
            }
        }

        // 点の光は、近くの葉や地面が白くとぶため使わない（2026-12-28 確認）。灯りの球の色で表す。
        private void ApplyLamp()
        {
            if (lamp == null)
            {
                return;
            }
            var block = new MaterialPropertyBlock();
            lamp.GetPropertyBlock(block);
            block.SetColor("_BaseColor", lit ? new Color(1f, 0.85f, 0.35f) : new Color(0.35f, 0.33f, 0.3f));
            lamp.SetPropertyBlock(block);
        }

        private void SetLit(bool value)
        {
            if (lit == value)
            {
                return;
            }
            lit = value;
            ApplyLamp();
        }
    }
}
