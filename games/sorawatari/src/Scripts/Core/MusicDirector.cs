using SkyCrossing.Data;
using SkyCrossing.Dialogue;
using SkyCrossing.Enemies;
using UnityEngine;

namespace SkyCrossing.Core
{
    /// <summary>
    /// 場面に合わせて曲を選ぶ：敵と戦っている間は「戦い」、村の長の近くは「村」、それ以外は「島の上」。
    /// 曲の素材がまだ無いときは、何も鳴らない。
    /// </summary>
    public sealed class MusicDirector : MonoBehaviour
    {
        [SerializeField] private Transform player;
        [SerializeField, Min(1f)] private float villageRadius = 18f;
        [SerializeField, Min(0f)] private float battleHold = 4f;

        private EnemyBrain[] enemies = new EnemyBrain[0];
        private NpcInteractable[] npcs = new NpcInteractable[0];
        private float lastEngaged = -100f;

        public SoundId Current { get; private set; } = SoundId.None;

        public void Configure(Transform newPlayer)
        {
            player = newPlayer;
        }

        private void Start()
        {
            enemies = FindObjectsByType<EnemyBrain>();
            npcs = FindObjectsByType<NpcInteractable>();
        }

        private void Update()
        {
            if (player == null)
            {
                return;
            }
            foreach (EnemyBrain e in enemies)
            {
                if (e != null && e.IsEngaged)
                {
                    lastEngaged = Time.time;
                    break;
                }
            }

            SoundId wanted = SoundId.BgmField;
            if (Time.time - lastEngaged < battleHold)
            {
                wanted = SoundId.BgmBattle;
            }
            else
            {
                foreach (NpcInteractable n in npcs)
                {
                    if (n != null && (n.transform.position - player.position).sqrMagnitude < villageRadius * villageRadius)
                    {
                        wanted = SoundId.BgmVillage;
                        break;
                    }
                }
            }

            if (wanted != Current)
            {
                Current = wanted;
                AudioService.PlayMusic(wanted);
            }
        }
    }
}
