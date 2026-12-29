using UnityEngine;

namespace SkyCrossing.UI
{
    /// <summary>
    /// 画面（タイトル・装備）が開いているかどうか。開いている間は、ゲームの時間を止め、マウスの矢印を出し、
    /// キャラの操作を受け付けない（設計図 第9版 1-2「開いている間は、ゲームの時間を止めます」）。
    /// </summary>
    public static class MenuState
    {
        private static int openCount;
        private static float hitStopScale = 1f;

        /// <summary>
        /// 時間の速さは、ここ1か所で決める。画面が開いている間は必ず 0。
        /// 閉じたら、当たりの一瞬止め（GameFeel）が続いていればその速さ、無ければ 1。
        /// </summary>
        public static void SetHitStopScale(float scale)
        {
            hitStopScale = scale;
            ApplyTimeScale();
        }

        private static void ApplyTimeScale()
        {
            Time.timeScale = openCount > 0 ? 0f : hitStopScale;
        }

        public static bool Open => openCount > 0;

        /// <summary>いま開いている画面の数（F3 の表示用）。</summary>
        public static int OpenCount => openCount;

        private static int closedFrame = -1;

        /// <summary>この同じコマで、画面が閉じたところか（Esc で閉じた直後に、ポーズが開いてしまわないように）。</summary>
        public static bool ClosedThisFrame => closedFrame == Time.frameCount;

        /// <summary>左上・左下の表示を隠す（タイトルの間）。</summary>
        public static bool HideHud { get; set; }

        public static void Push()
        {
            if (openCount == 0)
            {
                Player.PlayerInputReader.MenuBlock = true;
                Player.PlayerInputReader.LookBlocked = true;
            }
            openCount++;
            ApplyTimeScale();
            ShowCursor(true);
        }

        public static void Pop()
        {
            if (openCount == 0)
            {
                return;
            }
            openCount--;
            ApplyTimeScale();
            if (openCount == 0)
            {
                closedFrame = Time.frameCount;
                Player.PlayerInputReader.MenuBlock = false;
                Player.PlayerInputReader.LookBlocked = false;
                ShowCursor(false);
            }
        }

        /// <summary>テストのあとに元へ戻す。</summary>
        public static void ResetAll()
        {
            openCount = 0;
            HideHud = false;
            hitStopScale = 1f;
            Time.timeScale = 1f;
            Player.PlayerInputReader.MenuBlock = false;
            Player.PlayerInputReader.LookBlocked = false;
            Player.PlayerInputReader.ResetLock();
        }

        public static void ShowCursor(bool show)
        {
            if (Application.isBatchMode)
            {
                return;
            }
            Cursor.lockState = show ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = show;
        }
    }
}
