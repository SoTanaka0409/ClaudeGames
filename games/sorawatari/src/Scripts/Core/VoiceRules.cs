using System.Collections.Generic;
using SkyCrossing.Data;

namespace SkyCrossing.Core
{
    /// <summary>
    /// 声を「鳴らしてよいか」の決まり（設計案13 の5-6）。時刻を引数で受け取るので、試験で時間を進めずに確かめられる。
    /// 1. 同じキャラの声が鳴っている間は、そのキャラの新しい声は鳴らさない。ただし「傷」「必殺技」は、前の声を止めて鳴らす。
    /// 2. 同じ場面の声は、最短 1.5 秒あける。攻撃は 3 回に 1 回だけ。
    /// </summary>
    public sealed class VoiceRules
    {
        public const float MinInterval = 1.5f;
        public const int AttackEvery = 3;
        /// <summary>声の素材が無いときに「鳴っている」とみなす長さ（秒）。</summary>
        public const float NominalLength = 0.8f;

        private readonly Dictionary<string, float> busyUntil = new Dictionary<string, float>();
        private readonly Dictionary<string, float> lastScene = new Dictionary<string, float>();
        private readonly Dictionary<string, int> attackCalls = new Dictionary<string, int>();

        public static bool IsUrgent(VoiceScene s) => s == VoiceScene.Hurt || s == VoiceScene.Special;

        /// <summary>鳴らしてよければ true（そのとき記録も更新する）。cut は「前の声を止める」。</summary>
        public bool TryAccept(string character, VoiceScene scene, float now, float length, out bool cut)
        {
            cut = false;
            string sceneKey = character + "/" + scene;
            bool urgent = IsUrgent(scene);
            if (!urgent)
            {
                if (scene == VoiceScene.Attack)
                {
                    attackCalls.TryGetValue(character, out int n);
                    attackCalls[character] = n + 1;
                    if (n % AttackEvery != 0)
                    {
                        return false;
                    }
                }
                if (lastScene.TryGetValue(sceneKey, out float last) && now - last < MinInterval)
                {
                    return false;
                }
                if (busyUntil.TryGetValue(character, out float until) && now < until)
                {
                    return false;
                }
            }
            else if (busyUntil.TryGetValue(character, out float until2) && now < until2)
            {
                cut = true;
            }
            lastScene[sceneKey] = now;
            busyUntil[character] = now + (length > 0f ? length : NominalLength);
            return true;
        }
    }
}
