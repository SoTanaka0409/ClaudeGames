using UnityEngine;

namespace SkyCrossing.Core
{
    /// <summary>ポーズ・設定で切り替える、遊びの設定（PlayerPrefs に保存）。</summary>
    public static class GameSettings
    {
        private static int showDamage = -1;
        private static int shake = -1;

        /// <summary>ダメージの数字を出すか（既定：出す）。</summary>
        public static bool ShowDamageNumbers
        {
            get
            {
                if (showDamage < 0) showDamage = PlayerPrefs.GetInt("show_damage", 1);
                return showDamage == 1;
            }
            set
            {
                showDamage = value ? 1 : 0;
                PlayerPrefs.SetInt("show_damage", showDamage);
            }
        }

        /// <summary>画面のゆれ（0 切る／1 弱い／2 ふつう。既定：ふつう）。</summary>
        public static int ShakeLevel
        {
            get
            {
                if (shake < 0) shake = PlayerPrefs.GetInt("shake_level", 2);
                return shake;
            }
            set
            {
                shake = Mathf.Clamp(value, 0, 2);
                PlayerPrefs.SetInt("shake_level", shake);
            }
        }

        public static float ShakeScale => ShakeLevel == 0 ? 0f : ShakeLevel == 1 ? 0.4f : 1f;

        /// <summary>試験で元に戻す。</summary>
        public static void ResetForTests()
        {
            showDamage = -1;
            shake = -1;
            PlayerPrefs.DeleteKey("show_damage");
            PlayerPrefs.DeleteKey("shake_level");
        }
    }
}
