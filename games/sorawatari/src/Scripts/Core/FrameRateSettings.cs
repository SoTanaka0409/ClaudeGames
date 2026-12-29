using UnityEngine;

namespace SkyCrossing.Core
{
    /// <summary>
    /// 画面の速さの上限を 120 FPS にする（作者のプレイ後の依頼 2026-12-28）。
    /// ・画面の切り替わり待ち（VSync）は使わず、上限で止める（モニターが 60Hz でも 120 で動かす）。
    /// ・1フレームが長くなっても（読み込みなど）、動きが一度に大きく飛ばないよう、ゲームの時間は 1フレーム最大 0.1 秒まで進める。
    /// 動きの計算は、どれも「前のフレームからの時間」をかけているので、FPS が変わっても速さは変わらない。
    /// </summary>
    public static class FrameRateSettings
    {
        public const int TargetFps = 120;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Apply()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = TargetFps;
            Time.maximumDeltaTime = 0.1f;
        }
    }
}
