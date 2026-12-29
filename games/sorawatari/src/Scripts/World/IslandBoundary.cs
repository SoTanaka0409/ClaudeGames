using UnityEngine;

namespace SkyCrossing.World
{
    /// <summary>
    /// 島の端（設計案13 の1章・案A「向かい風」）。縁の外 約150m までは自由に滑空でき、そこから約70mの帯で
    /// 島の中心へ向かう風が強くなり、いちばん外では滑空の速さより強く押し戻す。毎コマ、距離を1回計算するだけ。
    /// </summary>
    public static class IslandBoundary
    {
        public const float SoftMargin = 150f;     // 縁＋150m から風が始まる
        public const float BandWidth = 70f;       // 帯の幅（ここで風が0→最大）
        public const float MaxPushSpeed = 30f;    // 帯のいちばん外での押し戻す速さ（m/s）

        /// <summary>いまの風の強さ（0〜1）。画面のかすみと音に使う。</summary>
        public static float Strength { get; private set; }
        /// <summary>初めて風に入ったとき（トースト用）。</summary>
        public static event System.Action Warned;

        private static float lastWarn = -100f;
        private static float extraRadius;
        private static bool extraSearched;

        /// <summary>島の縁の半径（TerrainIslandBuilder.EdgeRadius と同じ式。島の形に合わせる）。</summary>
        public static float EdgeRadius(float angle) =>
            440f + 70f * (Mathf.PerlinNoise(Mathf.Cos(angle) * 1.3f + 11f, Mathf.Sin(angle) * 1.3f + 11f) - 0.5f)
                 + 18f * (Mathf.PerlinNoise(Mathf.Cos(angle) * 4f + 3f, Mathf.Sin(angle) * 4f + 3f) - 0.5f);

        /// <summary>陣地・嵐の島まで行ける広さを必ず含める（それらは縁の外にあるかもしれないため）。</summary>
        private static float ExtraRadius()
        {
            if (extraSearched && extraRadius > 0f) return extraRadius;
            extraSearched = true;
            float r = 0f;
            foreach (string n in new[] { "Camp_East", "StormIsland" })
            {
                GameObject g = GameObject.Find(n);
                if (g != null)
                {
                    Vector3 p = g.transform.position;
                    r = Mathf.Max(r, new Vector2(p.x, p.z).magnitude + 120f);
                }
            }
            extraRadius = r;
            return r;
        }

        public static void ResetForTests()
        {
            Strength = 0f;
            lastWarn = -100f;
            extraSearched = false;
            extraRadius = 0f;
        }

        /// <summary>風が始まる半径（この方角で）。</summary>
        public static float SoftRadius(Vector2 flat)
        {
            float angle = Mathf.Atan2(flat.y, flat.x);
            return Mathf.Max(EdgeRadius(angle) + SoftMargin, ExtraRadius());
        }

        /// <summary>位置に応じた「中心へ向かう風」の速さ（水平）。</summary>
        public static Vector3 Wind(Vector3 position)
        {
            var flat = new Vector2(position.x, position.z);
            float d = flat.magnitude;
            float soft = SoftRadius(flat);
            float t = Mathf.Clamp01((d - soft) / BandWidth);
            if (t <= 0f || d < 0.01f)
            {
                return Vector3.zero;
            }
            Vector2 inward = -flat / d;
            float speed = MaxPushSpeed * t * t;
            return new Vector3(inward.x, 0f, inward.y) * speed;
        }

        /// <summary>操作中の人の分だけ呼ぶ：画面のかすみ・トーストの元。</summary>
        public static void Report(Vector3 position)
        {
            var flat = new Vector2(position.x, position.z);
            float t = Mathf.Clamp01((flat.magnitude - SoftRadius(flat)) / BandWidth);
            Strength = Mathf.MoveTowards(Strength, t, Time.deltaTime * 2f);
            if (t > 0.05f && Time.unscaledTime - lastWarn > 8f)
            {
                lastWarn = Time.unscaledTime;
                Warned?.Invoke();
            }
        }
    }
}
