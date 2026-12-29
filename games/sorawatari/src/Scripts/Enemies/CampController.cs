using System;
using System.Collections.Generic;
using SkyCrossing.Core;
using SkyCrossing.Data;
using SkyCrossing.World;
using UnityEngine;

namespace SkyCrossing.Enemies
{
    /// <summary>
    /// 敵の陣地。中の敵を全部たおすと「解放」になり、旗の色が変わり、風の道が動き出す。
    /// </summary>
    public sealed class CampController : MonoBehaviour
    {
        [SerializeField] private List<EnemyBrain> enemies = new List<EnemyBrain>();
        [SerializeField] private WindCurrent unlockWind;
        [SerializeField] private Renderer flag;
        [SerializeField] private Updraft unlockUpdraft;

        private int remaining;

        /// <summary>解放されたとき。</summary>
        public event Action Liberated;

        public bool IsLiberated { get; private set; }
        public int Remaining => remaining;
        public int Total => enemies.Count;
        public IReadOnlyList<EnemyBrain> Enemies => enemies;

        /// <summary>陣地を落としたあとに動く上昇気流（嵐の島へ上がるもう1つの道）。</summary>
        public void SetUnlockUpdraft(Updraft u) => unlockUpdraft = u;

        public void Configure(List<EnemyBrain> newEnemies, WindCurrent wind, Renderer newFlag)
        {
            enemies = newEnemies;
            unlockWind = wind;
            flag = newFlag;
        }

        private void Start()
        {
            remaining = 0;
            foreach (EnemyBrain e in enemies)
            {
                if (e == null)
                {
                    continue;
                }
                if (!e.IsDead)
                {
                    remaining++;
                }
                e.Defeated += OnEnemyDefeated;
            }
            SetFlag(new Color(0.75f, 0.15f, 0.15f));
            if (unlockWind != null)
            {
                unlockWind.SetActive(false);
            }
            if (unlockUpdraft != null)
            {
                unlockUpdraft.SetOn(false);
            }
            if (remaining == 0)
            {
                Liberate();
            }
        }

        private void OnEnemyDefeated(EnemyBrain enemy)
        {
            remaining = Mathf.Max(0, remaining - 1);
            if (remaining == 0)
            {
                Liberate();
            }
        }

        private void Liberate()
        {
            if (IsLiberated)
            {
                return;
            }
            IsLiberated = true;
            SetFlag(new Color(0.3f, 0.85f, 1f));
            if (unlockWind != null)
            {
                unlockWind.SetActive(true);
            }
            if (unlockUpdraft != null)
            {
                unlockUpdraft.SetOn(true);
            }
            Debug.Log("[SkyCrossing] 陣地を解放しました。");
            AudioService.Play(SoundId.CampLiberated, transform.position);
            SkyCrossing.Player.PlayerController.Main?.GetComponent<SkyCrossing.Combat.PlayerCombat>()?.PlayVoiceLine(SkyCrossing.Data.VoiceScene.Victory);
            Liberated?.Invoke();
        }

        private void SetFlag(Color color)
        {
            if (flag == null)
            {
                return;
            }
            var block = new MaterialPropertyBlock();
            flag.GetPropertyBlock(block);
            block.SetColor("_BaseColor", color);
            flag.SetPropertyBlock(block);
        }
    }
}
