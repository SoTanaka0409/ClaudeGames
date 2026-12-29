using System.Collections.Generic;
using SkyCrossing.Data;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SkyCrossing.Core
{
    /// <summary>
    /// 効果音と曲を鳴らす窓口。どこからでも AudioService.Play(SoundId.X, 位置) で呼ぶ。
    /// 素材が SoundBank に無い音は、何もしない（エラーにもしない）。
    /// 鳴らした回数は数えておく（音の素材が無くても、正しい場面で呼ばれているかを試験で確かめるため）。
    /// </summary>
    /// <summary>音の通り道（2026-12-28 改善案 A-2：足音が大きすぎて、ほかの音が埋もれたため）。</summary>
    public enum AudioChannel { Music, Sfx, Footstep, Ui, Ambient, Voice }

    [NoAutoStaticsCleanup] // Instance は Awake で毎回入れ直す
    public sealed class AudioService : MonoBehaviour
    {
        // 通り道ごとの大きさ（効果音を 1 とした比。目安：音楽 -10dB・効果音 -6dB・足音 -22dB（仲間 -30dB）・画面 -12dB・環境 -18dB）
        private static readonly float[] ChannelGain = { 1f, 1f, 0.16f, 0.5f, 0.25f, 0.63f };
        private const float CompanionFootstepGain = 0.063f;
        // 通り道ごとに、同時に鳴らす数の上限
        private static readonly int[] ChannelVoices = { 2, 12, 3, 2, 2, 2 };

        /// <summary>設定画面の「音楽」「効果音」の大きさ（0〜1。PlayerPrefs に保存）。</summary>
        public static float MusicSetting { get; private set; } = 1f;
        public static float SfxSetting { get; private set; } = 1f;

        public static void SetMusicSetting(float v)
        {
            MusicSetting = Mathf.Clamp01(v);
            PlayerPrefs.SetFloat("vol_music", MusicSetting);
            if (Instance != null && Instance.music != null && Instance.music.clip != null)
            {
                Instance.music.volume = Instance.musicBase * Instance.musicVolume * MusicSetting * MusicDuck;
            }
        }

        /// <summary>ポーズ中に音楽を小さくする倍率（1＝そのまま）。</summary>
        public static float MusicDuck { get; private set; } = 1f;

        public static void SetMusicDuck(float duck)
        {
            MusicDuck = Mathf.Clamp01(duck);
            if (Instance != null && Instance.music != null)
            {
                Instance.music.ignoreListenerPause = true;   // ポーズで止まる「効果音」と違い、音楽は小さく鳴らしつづける
                Instance.music.volume = Instance.musicBase * Instance.musicVolume * MusicSetting * MusicDuck;
            }
        }

        /// <summary>設定画面の「声」の大きさ（0〜1。PlayerPrefs の vol_voice）。</summary>
        public static float VoiceSetting { get; private set; } = 1f;

        public static void SetVoiceSetting(float v)
        {
            VoiceSetting = Mathf.Clamp01(v);
            PlayerPrefs.SetFloat("vol_voice", VoiceSetting);
        }

        public static void SetSfxSetting(float v)
        {
            SfxSetting = Mathf.Clamp01(v);
            PlayerPrefs.SetFloat("vol_sfx", SfxSetting);
        }

        public static AudioChannel ChannelOf(SoundId id)
        {
            switch (id)
            {
                case SoundId.Footstep: return AudioChannel.Footstep;
                case SoundId.DialogueNext: case SoundId.QuestAccept: return AudioChannel.Ui;
                case SoundId.GlideLoop: case SoundId.WindCurrent: return AudioChannel.Ambient;
                case SoundId.BgmField: case SoundId.BgmBattle: case SoundId.BgmVillage: return AudioChannel.Music;
                default: return AudioChannel.Sfx;
            }
        }

        private readonly Dictionary<AudioSource, AudioChannel> sourceChannel = new Dictionary<AudioSource, AudioChannel>();
        private float musicBase = 1f;

        /// <summary>いま鳴っている数（試験用）。</summary>
        public int ActiveVoices(AudioChannel ch)
        {
            int n = 0;
            foreach (AudioSource src in pool)
            {
                if (src.isPlaying && sourceChannel.TryGetValue(src, out AudioChannel c) && c == ch) n++;
            }
            return n;
        }

        /// <summary>止められた回数（上限で鳴らさなかった数。試験用）。</summary>
        public int Dropped { get; private set; }
        [SerializeField] private SoundBank bank;
        [SerializeField, Range(0f, 1f)] private float sfxVolume = 0.8f;
        [SerializeField, Range(0f, 1f)] private float musicVolume = 0.5f;
        [SerializeField, Min(1)] private int voices = 16;

        private readonly List<AudioSource> pool = new List<AudioSource>();
        private readonly Dictionary<SoundId, int> playCounts = new Dictionary<SoundId, int>();
        private AudioSource music;
        private SoundId currentMusic = SoundId.None;
        private int next;

        public static AudioService Instance { get; private set; }

        public void Configure(SoundBank newBank)
        {
            bank = newBank;
        }

        private void Awake()
        {
            Instance = this;
            MusicSetting = PlayerPrefs.GetFloat("vol_music", 1f);
            SfxSetting = PlayerPrefs.GetFloat("vol_sfx", 1f);
            VoiceSetting = PlayerPrefs.GetFloat("vol_voice", 1f);
            // 裏で動かすとき（自動テスト・書き出し確認）と「-mute」を付けたときは、音を出さない（2026-12-28 作者の指摘）
            if (Application.isBatchMode || HasArg("-mute") || HasArg("-smoketest"))
            {
                AudioListener.volume = 0f;
            }
            for (int i = 0; i < voices; i++)
            {
                var src = new GameObject("Sfx" + i).AddComponent<AudioSource>();
                src.transform.SetParent(transform, false);
                src.playOnAwake = false;
                src.spatialBlend = 1f;
                src.minDistance = 3f;
                src.maxDistance = 60f;
                src.rolloffMode = AudioRolloffMode.Linear;
                pool.Add(src);
            }
            music = gameObject.AddComponent<AudioSource>();
            music.loop = true;
            music.playOnAwake = false;
            music.spatialBlend = 0f;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        [SerializeField] private VoiceBank voiceBank;
        private readonly VoiceRules voiceRules = new VoiceRules();
        private readonly Dictionary<string, int> voiceCounts = new Dictionary<string, int>();
        private readonly Dictionary<string, AudioSource> voiceSource = new Dictionary<string, AudioSource>();

        public void ConfigureVoice(VoiceBank bank)
        {
            voiceBank = bank;
        }

        /// <summary>この声（キャラ × 場面）が、決まりを通って「鳴らす」と決まった回数（試験用。素材が無くても数える）。</summary>
        public int VoiceCountOf(string character, VoiceScene scene) => voiceCounts.TryGetValue(character + "/" + scene, out int c) ? c : 0;

        /// <summary>声を鳴らす。素材（VoiceBank）が無ければ、鳴らさずに数だけ数える。companion は仲間の声（-10dB＝0.316倍）。</summary>
        public static void PlayVoice(string character, VoiceScene scene, Vector3 position, bool companion = false)
        {
            if (Instance != null)
            {
                Instance.PlayVoiceAt(character, scene, position, companion);
            }
        }

        private void PlayVoiceAt(string character, VoiceScene scene, Vector3 position, bool companion)
        {
            AudioClip clip = null;
            float volume = 1f;
            bool has = voiceBank != null && voiceBank.TryGet(character, scene, out clip, out volume);
            if (!voiceRules.TryAccept(character, scene, Time.unscaledTime, has ? clip.length : 0f, out bool cut))
            {
                return;
            }
            string key = character + "/" + scene;
            voiceCounts[key] = VoiceCountOf(character, scene) + 1;
            if (cut && voiceSource.TryGetValue(character, out AudioSource old) && old != null)
            {
                old.Stop();
            }
            if (!has || ActiveVoices(AudioChannel.Voice) >= ChannelVoices[(int)AudioChannel.Voice])
            {
                return;
            }
            AudioSource src = null;
            for (int i = 0; i < pool.Count; i++)
            {
                AudioSource s = pool[(next + i) % pool.Count];
                if (!s.isPlaying)
                {
                    src = s;
                    next = (next + i + 1) % pool.Count;
                    break;
                }
            }
            if (src == null)
            {
                return;
            }
            sourceChannel[src] = AudioChannel.Voice;
            voiceSource[character] = src;
            src.transform.position = position;
            src.minDistance = 3f;
            src.maxDistance = 60f;
            src.pitch = 1f;
            src.spatialBlend = 1f;
            src.clip = clip;
            src.volume = volume * sfxVolume * ChannelGain[(int)AudioChannel.Voice] * (companion ? 0.316f : 1f) * VoiceSetting;
            src.Play();
        }

        /// <summary>この音が呼ばれた回数（試験用）。</summary>
        public int CountOf(SoundId id) => playCounts.TryGetValue(id, out int c) ? c : 0;

        /// <summary>効果音を、ある位置で鳴らす。</summary>
        public static void Play(SoundId id, Vector3 position)
        {
            if (Instance != null)
            {
                Instance.PlayAt(id, position, 1f);
            }
        }

        /// <summary>足音を鳴らす。操作中のキャラは少し大きく、仲間はもっと小さく。</summary>
        public static void PlayFootstep(Vector3 position, bool controlled)
        {
            if (Instance != null)
            {
                Instance.PlayAt(SoundId.Footstep, position, controlled ? 1f : CompanionFootstepGain / ChannelGain[(int)AudioChannel.Footstep]);
            }
        }

        /// <summary>曲を切り替える（同じ曲なら何もしない）。</summary>
        public static void PlayMusic(SoundId id)
        {
            if (Instance != null)
            {
                Instance.SwitchMusic(id);
            }
        }

        private void PlayAt(SoundId id, Vector3 position, float extraGain)
        {
            playCounts[id] = CountOf(id) + 1;
            if (bank == null || !bank.TryGet(id, out AudioClip clip, out float volume, out float jitter))
            {
                return;
            }
            AudioChannel ch = ChannelOf(id);
            // 同じ通り道の上限をこえたら、いちばん古い音を止めずに、新しい音を鳴らさない（足音が重なって大きくなるのを防ぐ）
            if (ActiveVoices(ch) >= ChannelVoices[(int)ch])
            {
                Dropped++;
                return;
            }
            AudioSource src = null;
            for (int i = 0; i < pool.Count; i++)
            {
                AudioSource s = pool[(next + i) % pool.Count];
                if (!s.isPlaying)
                {
                    src = s;
                    next = (next + i + 1) % pool.Count;
                    break;
                }
            }
            if (src == null)
            {
                Dropped++;
                return;
            }
            sourceChannel[src] = ch;
            src.transform.position = position;
            float gain = ChannelGain[(int)ch] * extraGain;
            if (ch == AudioChannel.Footstep)
            {
                src.minDistance = 2f;
                src.maxDistance = 25f;
                src.pitch = 1f + Random.Range(-0.08f, 0.08f);
                gain *= 1f + Random.Range(-0.1f, 0.1f);
            }
            else
            {
                src.minDistance = 3f;
                src.maxDistance = 60f;
                src.pitch = 1f + Random.Range(-jitter, jitter);
            }
            src.spatialBlend = ch == AudioChannel.Ui ? 0f : 1f;
            src.clip = clip;
            src.volume = volume * sfxVolume * gain * SfxSetting;
            src.Play();
        }

        private void SwitchMusic(SoundId id)
        {
            if (id == currentMusic)
            {
                return;
            }
            currentMusic = id;
            playCounts[id] = CountOf(id) + 1;
            if (bank == null || !bank.TryGet(id, out AudioClip clip, out float volume, out _))
            {
                music.Stop();
                return;
            }
            music.clip = clip;
            musicBase = volume;
            music.volume = volume * musicVolume * MusicSetting * MusicDuck;
            music.Play();
        }

        private static bool HasArg(string name)
        {
            foreach (string a in System.Environment.GetCommandLineArgs())
            {
                if (string.Equals(a, name, System.StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
