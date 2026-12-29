using System;
using UnityEngine;

namespace SkyCrossing.Data
{
    /// <summary>声の場面（設計案13 の5章）。ファイル名の場面部分は小文字（attack・skill・dodge・special・hurt・heal・switch・victory・greet・thanks・surprise）。</summary>
    public enum VoiceScene { Attack, Skill, Dodge, Special, Hurt, Heal, Switch, Victory, Greet, Thanks, Surprise }

    /// <summary>
    /// 声の表：キャラ × 場面 → 声のファイルのならび。素材（声）はまだ無いので、空のままで動く
    /// （無い声は鳴らさずに飛ばす。呼ばれた回数だけ数える）。
    /// ファイル名の決まり：VO_キャラ_場面_番号.wav（置き場は Assets/ThirdParty/Voice/。GitHub に載せない）。
    /// </summary>
    [CreateAssetMenu(menuName = "SkyCrossing/Voice Bank")]
    public sealed class VoiceBank : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public string character;
            public VoiceScene scene;
            public AudioClip[] clips;
            [Range(0f, 1f)] public float volume;
        }

        public Entry[] entries = Array.Empty<Entry>();

        /// <summary>声のファイル名（例：VO_hero_attack_01.wav）。</summary>
        public static string FileName(string character, VoiceScene scene, int number)
        {
            return $"VO_{character}_{scene.ToString().ToLowerInvariant()}_{number:00}.wav";
        }

        public bool TryGet(string character, VoiceScene scene, out AudioClip clip, out float volume)
        {
            clip = null;
            volume = 1f;
            foreach (Entry e in entries)
            {
                if (e.character == character && e.scene == scene && e.clips != null && e.clips.Length > 0)
                {
                    clip = e.clips[UnityEngine.Random.Range(0, e.clips.Length)];
                    volume = e.volume > 0f ? e.volume : 1f;
                    return clip != null;
                }
            }
            return false;
        }
    }
}
