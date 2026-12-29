using System;
using UnityEngine;

namespace SkyCrossing.Data
{
    /// <summary>音の名前。プログラムはこの名前で鳴らす（音の素材は後から SoundBank に入れる）。</summary>
    public enum SoundId
    {
        None,
        Footstep,
        Jump,
        Land,
        GlideStart,
        GlideLoop,
        Updraft,
        WindCurrent,
        SwordSwing1,
        SwordSwing2,
        SwordSwing3,
        SwordHit,
        PlayerHurt,
        PlayerDown,
        EnemyHurt,
        EnemyDown,
        EnemyWindup,
        WindBlade,
        ArrowShoot,
        ArrowHit,
        CheckpointLit,
        DialogueNext,
        QuestAccept,
        QuestComplete,
        CampLiberated,
        Respawn,
        Dodge,
        BgmField,
        BgmBattle,
        BgmVillage,
    }

    /// <summary>
    /// 音の名前と、音の素材（AudioClip）の対応表。素材が入っていない名前は、鳴らさずに飛ばす
    /// （試作の段階では空のままでも動く）。
    /// </summary>
    [CreateAssetMenu(menuName = "SkyCrossing/Sound Bank")]
    public sealed class SoundBank : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public SoundId id;
            public AudioClip[] clips;
            [Range(0f, 1f)] public float volume;
            [Range(0f, 0.5f)] public float pitchJitter;
        }

        public Entry[] entries = Array.Empty<Entry>();

        /// <summary>名前に合う素材を選ぶ（複数あれば、ばらつかせる）。無ければ false。</summary>
        public bool TryGet(SoundId id, out AudioClip clip, out float volume, out float pitchJitter)
        {
            foreach (Entry e in entries)
            {
                if (e.id != id || e.clips == null || e.clips.Length == 0)
                {
                    continue;
                }
                clip = e.clips[UnityEngine.Random.Range(0, e.clips.Length)];
                volume = e.volume <= 0f ? 1f : e.volume;
                pitchJitter = e.pitchJitter;
                return clip != null;
            }
            clip = null;
            volume = 0f;
            pitchJitter = 0f;
            return false;
        }
    }
}
