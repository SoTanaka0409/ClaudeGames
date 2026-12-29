using System.Collections.Generic;
using System.IO;
using System.Linq;
using SkyCrossing.Data;
using UnityEditor;
using UnityEngine;

namespace SkyCrossing.EditorTools
{
    /// <summary>
    /// ダウンロード済みの音（Assets/ThirdParty/Audio/）を、音の対応表 SoundBank_Default に登録する。
    /// 無い音は飛ばす（無音のまま）。元の音のファイルは書きかえない。
    /// 足音は「草むらを歩く」（何歩か続く音）から、1歩ずつ切り出して _Generated に WAV で保存する（効果音ラボは改変可）。
    /// </summary>
    public static class SoundBankSetup
    {
        public const string BankPath = "Assets/_Project/ScriptableObjects/SoundBank_Default.asset";
        private const string Audio = "Assets/ThirdParty/Audio";
        private const string Lab = Audio + "/SoundEffectLab/";
        private const string Maou = Audio + "/Maou/";
        private const string Pixabay = Audio + "/Pixabay/";
        private const string GeneratedFolder = "Assets/ThirdParty/_Generated/Audio";

        private static readonly (SoundId id, string[] files, float volume, float jitter)[] Map =
        {
            (SoundId.Jump, new[] { Lab + "ジャンプ.mp3" }, 0.6f, 0.05f),
            (SoundId.Land, new[] { Lab + "ジャンプの着地.mp3" }, 0.7f, 0.08f),
            (SoundId.SwordSwing1, new[] { Lab + "剣の素振り3.mp3" }, 0.7f, 0.05f),
            (SoundId.SwordSwing2, new[] { Lab + "剣の素振り2.mp3" }, 0.7f, 0.05f),
            (SoundId.SwordSwing3, new[] { Lab + "剣の素振り1.mp3" }, 0.8f, 0.03f),
            (SoundId.SwordHit, new[] { Lab + "剣で斬る2.mp3" }, 0.8f, 0.08f),
            (SoundId.EnemyHurt, new[] { Lab + "打撃2.mp3" }, 0.6f, 0.1f),
            (SoundId.PlayerHurt, new[] { Lab + "打撃2.mp3" }, 0.8f, 0.05f),
            (SoundId.PlayerDown, new[] { Lab + "倒れる.mp3" }, 0.9f, 0f),
            (SoundId.EnemyDown, new[] { Lab + "バタンと倒れる.mp3" }, 0.8f, 0.05f),
            (SoundId.WindBlade, new[] { Lab + "風魔法1.mp3" }, 0.8f, 0.05f),
            (SoundId.ArrowShoot, new[] { Lab + "弓矢を放つ.mp3" }, 0.7f, 0.08f),
            (SoundId.ArrowHit, new[] { Lab + "弓矢が刺さる.mp3" }, 0.8f, 0.05f),
            (SoundId.CheckpointLit, new[] { Lab + "マッチで火をつける.mp3" }, 0.8f, 0f),
            (SoundId.DialogueNext, new[] { Lab + "メッセージ表示音1.mp3" }, 0.5f, 0f),
            (SoundId.QuestAccept, new[] { Lab + "決定ボタンを押す4.mp3" }, 0.7f, 0f),
            (SoundId.QuestComplete, new[] { Lab + "成功音.mp3" }, 0.8f, 0f),
            (SoundId.CampLiberated, new[] { Lab + "ラッパのファンファーレ.mp3" }, 0.8f, 0f),
            (SoundId.Respawn, new[] { Lab + "回復魔法1.mp3" }, 0.7f, 0f),
            (SoundId.BgmField, new[] { Maou + "maou_bgm_fantasy13.ogg" }, 0.5f, 0f),
            (SoundId.BgmBattle, new[] { Maou + "maou_bgm_fantasy12.ogg" }, 0.5f, 0f),
            (SoundId.BgmVillage, new[] { Maou + "maou_bgm_fantasy14.ogg" }, 0.5f, 0f),
            // 風の音（Pixabay）は、作者が手で入れたら自動で使う。ファイル名は何でもよいよう、名前の一部で探す。
            (SoundId.GlideLoop, new[] { Pixabay + "*smooth*cold*wind*" }, 0.4f, 0f),
            (SoundId.Updraft, new[] { Pixabay + "*riser*" }, 0.7f, 0f),
            (SoundId.WindCurrent, new[] { Pixabay + "*whoosh*" }, 0.8f, 0f),
        };

        [MenuItem("SkyCrossing/Prototype/Setup Sound Bank")]
        public static void Run()
        {
            Apply(LoadBank());
            AssetDatabase.SaveAssets();
        }

        private static SoundBank LoadBank()
        {
            var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(BankPath);
            if (bank == null)
            {
                bank = ScriptableObject.CreateInstance<SoundBank>();
                AssetDatabase.CreateAsset(bank, BankPath);
            }
            return bank;
        }

        public static void Apply(SoundBank bank)
        {
            var entries = new List<SoundBank.Entry>();
            var missing = new List<string>();
            foreach (var (id, files, volume, jitter) in Map)
            {
                AudioClip[] clips = files.SelectMany(Resolve).ToArray();
                if (clips.Length == 0)
                {
                    missing.Add(id.ToString());
                    continue;
                }
                if (id.ToString().StartsWith("Bgm"))
                {
                    SetMusicImport(clips[0]);
                }
                entries.Add(new SoundBank.Entry { id = id, clips = clips, volume = volume, pitchJitter = jitter });
            }

            AudioClip[] steps = Footsteps();
            if (steps.Length > 0)
            {
                entries.Add(new SoundBank.Entry { id = SoundId.Footstep, clips = steps, volume = 0.35f, pitchJitter = 0.1f });
            }
            else
            {
                missing.Add(nameof(SoundId.Footstep));
            }

            bank.entries = entries.ToArray();
            EditorUtility.SetDirty(bank);
            Debug.Log($"[Sound] 登録 {entries.Count} 種類 / 足音の切り出し {steps.Length} 個 / 無いもの：{string.Join("、", missing)}");
        }

        private static IEnumerable<AudioClip> Resolve(string pattern)
        {
            if (!pattern.Contains("*"))
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(pattern);
                return clip != null ? new[] { clip } : Enumerable.Empty<AudioClip>();
            }
            string folder = Path.GetDirectoryName(pattern);
            string mask = Path.GetFileName(pattern);
            if (!Directory.Exists(folder))
            {
                return Enumerable.Empty<AudioClip>();
            }
            return Directory.GetFiles(folder)
                .Where(f => !f.EndsWith(".meta"))
                .Where(f => Like(Path.GetFileNameWithoutExtension(f).ToLowerInvariant(), mask.ToLowerInvariant()))
                .Select(f => AssetDatabase.LoadAssetAtPath<AudioClip>(f.Replace('\\', '/')))
                .Where(c => c != null)
                .Take(1);
        }

        private static bool Like(string name, string mask)
        {
            int at = 0;
            foreach (string part in mask.Split('*').Where(p => p.Length > 0))
            {
                int i = name.IndexOf(part, at, System.StringComparison.Ordinal);
                if (i < 0)
                {
                    return false;
                }
                at = i + part.Length;
            }
            return true;
        }

        private static void SetMusicImport(AudioClip clip)
        {
            var importer = (AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip));
            AudioImporterSampleSettings s = importer.defaultSampleSettings;
            // 曲は流しながら読み、読み込みは裏で行う（始まりで止まらないように）
            if (s.loadType != AudioClipLoadType.Streaming || !importer.loadInBackground)
            {
                s.loadType = AudioClipLoadType.Streaming;
                importer.defaultSampleSettings = s;
                importer.loadInBackground = true;
                importer.SaveAndReimport();
            }
        }

        /// <summary>「草むらを歩く」から、音の強い所を1歩ずつ（0.32秒）最大4つ切り出す。</summary>
        private static AudioClip[] Footsteps()
        {
            string src = Lab + "草むらを歩く.mp3";
            var importer = AssetImporter.GetAtPath(src) as AudioImporter;
            if (importer == null)
            {
                return new AudioClip[0];
            }
            Directory.CreateDirectory(GeneratedFolder);
            string[] outPaths = Enumerable.Range(1, 4).Select(i => $"{GeneratedFolder}/Footstep_Grass_{i}.wav").ToArray();
            if (!outPaths.All(File.Exists))
            {
                AudioImporterSampleSettings s = importer.defaultSampleSettings;
                AudioClipLoadType oldLoad = s.loadType;
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                importer.defaultSampleSettings = s;
                importer.SaveAndReimport();

                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(src);
                clip.LoadAudioData();
                int ch = clip.channels;
                var data = new float[clip.samples * ch];
                clip.GetData(data, 0);

                int win = clip.frequency / 50; // 20ms ごとの強さ
                int frames = clip.samples / win;
                var energy = new float[frames];
                for (int f = 0; f < frames; f++)
                {
                    float sum = 0f;
                    for (int i = f * win * ch; i < (f + 1) * win * ch && i < data.Length; i++)
                    {
                        sum += data[i] * data[i];
                    }
                    energy[f] = sum;
                }
                int gap = 15; // 0.3秒以上はなれた山だけ
                var peaks = new List<int>();
                foreach (int f in Enumerable.Range(0, frames).OrderByDescending(f => energy[f]))
                {
                    if (peaks.All(p => Mathf.Abs(p - f) > gap))
                    {
                        peaks.Add(f);
                    }
                    if (peaks.Count == 4)
                    {
                        break;
                    }
                }
                int len = (int)(clip.frequency * 0.32f);
                for (int k = 0; k < peaks.Count; k++)
                {
                    int start = Mathf.Max(0, peaks[k] * win - clip.frequency / 25);
                    int count = Mathf.Min(len, clip.samples - start);
                    var slice = new float[count * ch];
                    System.Array.Copy(data, start * ch, slice, 0, slice.Length);
                    for (int i = 0; i < count; i++)
                    {
                        float fade = Mathf.Min(1f, Mathf.Min(i / (clip.frequency * 0.005f), (count - i) / (clip.frequency * 0.06f)));
                        for (int c = 0; c < ch; c++)
                        {
                            slice[i * ch + c] *= fade;
                        }
                    }
                    WriteWav(outPaths[k], slice, ch, clip.frequency);
                }

                s.loadType = oldLoad;
                importer.defaultSampleSettings = s;
                importer.SaveAndReimport();
                AssetDatabase.Refresh();
            }
            return outPaths.Select(p => AssetDatabase.LoadAssetAtPath<AudioClip>(p)).Where(c => c != null).ToArray();
        }

        private static void WriteWav(string path, float[] samples, int channels, int rate)
        {
            using var w = new BinaryWriter(File.Create(path));
            int bytes = samples.Length * 2;
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
            w.Write(36 + bytes);
            w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16);
            w.Write((short)1);
            w.Write((short)channels);
            w.Write(rate);
            w.Write(rate * channels * 2);
            w.Write((short)(channels * 2));
            w.Write((short)16);
            w.Write(System.Text.Encoding.ASCII.GetBytes("data"));
            w.Write(bytes);
            foreach (float s in samples)
            {
                w.Write((short)Mathf.Clamp(s * 32767f, -32768f, 32767f));
            }
        }
    }
}
