using UnityEngine;

namespace SkyCrossing.Combat
{
    /// <summary>
    /// 会心（クリティカル）のくじ（設計案13 の4-4）。役職ごとの確率と倍率。
    /// 剣士 10%・1.5倍／魔法使い 8%・1.5倍／ヒーラー 5%・1.5倍／盾使い 5%・1.5倍／弓使い 15%・1.6倍。
    /// 数字は最初の案（遊んで調整）。
    /// </summary>
    public static class CritRoll
    {
        /// <summary>試験用：0〜1 の値を決めて、くじを固定する（null で通常）。</summary>
        public static float? ForcedRoll { get; set; }

        public static float Chance(string jobId)
        {
            switch (jobId)
            {
                case "archer": return 0.15f;
                case "mage": return 0.08f;
                case "healer": return 0.05f;
                case "shieldbearer": return 0.05f;
                default: return 0.10f;
            }
        }

        public static float Multiplier(string jobId) => jobId == "archer" ? 1.6f : 1.5f;

        public static bool Roll(string jobId, bool force)
        {
            if (force) return true;
            float r = ForcedRoll ?? Random.value;
            return r < Chance(jobId);
        }
    }
}
