using System;
using SkyCrossing.Core;
using SkyCrossing.Data;
using SkyCrossing.Player;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SkyCrossing.Dialogue
{
    /// <summary>
    /// 会話を1行ずつ見せる（E か クリックで次へ）。会話中は主人公の操作を止める。
    /// 見た目は試作用の簡単な箱（段階2で作り直す）。
    /// </summary>
    // 静的な値は Awake/OnEnable で毎回入れ直すので、自動の片付けは使わない。
    [NoAutoStaticsCleanup]
    public sealed class DialogueRunner : MonoBehaviour
    {
        [SerializeField] private PlayerInputReader input;

        private DialogueData current;
        private int index;
        private Action onFinished;
        private int openedFrame;
        private float lineShownAt;

        /// <summary>待てば自動で次へ進むまでの秒数（0 以下で自動送りなし）。</summary>
        public static float AutoAdvanceSeconds = 4f;
        private GUIStyle boxStyle;
        private GUIStyle nameStyle;

        public static DialogueRunner Instance { get; private set; }
        public bool IsOpen => current != null;
        public string CurrentLine => IsOpen && index < current.lines.Length ? current.lines[index] : string.Empty;

        public void Configure(PlayerInputReader newInput)
        {
            input = newInput;
        }

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>会話を始める。終わったら finished を呼ぶ。</summary>
        public void Open(DialogueData data, Action finished)
        {
            if (data == null || data.lines == null || data.lines.Length == 0)
            {
                finished?.Invoke();
                return;
            }
            current = data;
            index = 0;
            onFinished = finished;
            openedFrame = Time.frameCount;
            lineShownAt = Time.unscaledTime;
            if (input != null)
            {
                input.Locked = true;
            }
        }

        /// <summary>次の行へ（試験からも呼べる）。</summary>
        public void Advance()
        {
            if (!IsOpen)
            {
                return;
            }
            index++;
            lineShownAt = Time.unscaledTime;
            AudioService.Play(SoundId.DialogueNext, Camera.main != null ? Camera.main.transform.position : Vector3.zero);
            if (index >= current.lines.Length)
            {
                Close();
            }
        }

        /// <summary>最後に会話を閉じたフレーム（同じボタンで、すぐまた話しかけないため）。</summary>
        public int ClosedFrame { get; private set; } = -1;

        private void Close()
        {
            current = null;
            ClosedFrame = Time.frameCount;
            if (input != null)
            {
                input.Locked = false;
            }
            Action done = onFinished;
            onFinished = null;
            done?.Invoke();
        }

        private void Update()
        {
            if (!IsOpen || Time.frameCount == openedFrame || SkyCrossing.UI.MenuState.Open)
            {
                return;   // ポーズなどの画面が開いている間は、会話も進めない
            }
            // 待てば自動で進む（止まらない仕組み）
            if (AutoAdvanceSeconds > 0f && Time.unscaledTime - lineShownAt >= AutoAdvanceSeconds)
            {
                Advance();
                return;
            }
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.backspaceKey.wasPressedThisFrame)
            {
                // Backspace で会話ぜんぶ飛ばす（Esc はポーズ）
                index = current.lines.Length - 1;
                Advance();
                return;
            }
            if (input == null)
            {
                return;
            }
            bool click = UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame;
            if (input.InteractPressed || click)
            {
                Advance();
            }
        }

        private void OnGUI()
        {
            if (!IsOpen)
            {
                return;
            }
            if (boxStyle == null)
            {
                boxStyle = new GUIStyle(GUI.skin.box) { fontSize = 26, alignment = TextAnchor.UpperLeft, wordWrap = true, padding = new RectOffset(28, 28, 48, 20) };
                nameStyle = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold };
                nameStyle.normal.textColor = new Color(1f, 0.9f, 0.55f);
            }
            float w = Screen.width * 0.7f;
            float h = 190f;
            var rect = new Rect((Screen.width - w) * 0.5f, Screen.height - h - 40f, w, h);
            bool art = SkyCrossing.UI.UiArt.Get("panel_fur") != null;
            if (art)
            {
                SkyCrossing.UI.UiArt.DrawSliced(new Rect(rect.x - 12f, rect.y - 12f, rect.width + 24f, rect.height + 24f), "panel_fur", Color.white, 0.8f);
                boxStyle.normal.background = null;
                boxStyle.normal.textColor = new Color(0.35f, 0.27f, 0.21f);
                nameStyle.normal.textColor = new Color(0.8f, 0.36f, 0.12f);
            }
            GUI.Box(rect, CurrentLine, boxStyle);
            GUI.Label(new Rect(rect.x + 24f, rect.y + 10f, w, 34f), current.speaker, nameStyle);
            GUI.Label(new Rect(rect.xMax - 460f, rect.yMax - 34f, 450f, 30f), "E / クリックで次へ ▶（待てば自動／Backspace で飛ばす）");
        }
    }
}
