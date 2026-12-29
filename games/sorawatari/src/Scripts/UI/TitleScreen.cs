using System;
using SkyCrossing.Core;
using SkyCrossing.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SkyCrossing.UI
{
    /// <summary>
    /// タイトル画面（設計図 第9版 1-1）。始まりの島の上を、カメラがゆっくり回る。
    /// はじめから（難しさと主人公を1画面で選ぶ）／つづきから（保存があるときだけ）／設定（音量・画面・操作）／おわる。
    /// マウスのクリック、またはキーボードの上下と Enter で選べる。
    /// 書き出した版で、自動確認（-smoketest・-showcaseShot）と -skipTitle が無いときだけ、最初に出る。
    /// </summary>
    public sealed class TitleScreen : MonoBehaviour
    {
        public static TitleScreen Instance { get; private set; }

        /// <summary>テストで、エディタの中でも出す。</summary>
        public static bool ForceShow { get; set; }

        public bool IsOpen { get; private set; }

        private Canvas canvas;
        private RectTransform mainPanel, newPanel, settingsPanel;
        private Button continueButton, firstMain, firstNew, firstSettings;
        private Difficulty pickDifficulty = Difficulty.Normal;
        private bool pickGirl;
        private Image[] difficultyMarks = new Image[2];
        private Image[] heroMarks = new Image[2];
        private OrbitCamera orbit;
        private Camera cam;
        private float angle;
        private Vector3 center;

        private static readonly Color Back = new Color(0.05f, 0.09f, 0.16f, 0.78f);
        private static readonly Color ButtonColor = new Color(0.14f, 0.3f, 0.46f, 0.95f);
        private static readonly Color Pick = new Color(1f, 0.74f, 0.3f, 1f);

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
            if (IsOpen)
            {
                MenuState.Pop();
                MenuState.HideHud = false;
            }
        }

        private void Start()
        {
            if (ShouldShow())
            {
                Open();
                Debug.Log("[Title] タイトル画面を出しました");
            }
            else
            {
                Debug.Log("[Title] タイトル画面は出しません（エディター・自動確認・-skipTitle）");
            }
            // 自動確認用：「-titleShot 保存先.png」で、起動して少し待ってから画面を保存して終わる（遊ぶ操作はしない）
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-titleShot")
                {
                    StartCoroutine(ShotAndQuit(args[i + 1]));
                }
            }
        }

        private System.Collections.IEnumerator ShotAndQuit(string path)
        {
            yield return new WaitForSecondsRealtime(3f);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log($"[Title] 画面を保存：{path}（タイトル表示中＝{IsOpen}）");
            yield return new WaitForSecondsRealtime(1.5f);
            Application.Quit();
        }

        private static bool ShouldShow()
        {
            if (ForceShow)
            {
                return true;
            }
            if (Application.isEditor || Application.isBatchMode)
            {
                return false;
            }
            foreach (string a in Environment.GetCommandLineArgs())
            {
                if (a == "-smoketest" || a == "-showcaseShot" || a == "-skipTitle")
                {
                    return false;
                }
            }
            return true;
        }

        public void Open()
        {
            if (IsOpen)
            {
                return;
            }
            if (canvas == null)
            {
                Build();
            }
            IsOpen = true;
            canvas.enabled = true;
            MenuState.Push();
            MenuState.HideHud = true;
            cam = Camera.main;
            orbit = cam != null ? cam.GetComponent<OrbitCamera>() : null;
            if (orbit != null)
            {
                orbit.enabled = false;
            }
            center = PlayerController.Main != null ? PlayerController.Main.transform.position : Vector3.zero;
            angle = 0f;
            ShowPanel(mainPanel, firstMain);
        }

        /// <summary>何も始めずに閉じる（写真の撮影用）。</summary>
        public void Close()
        {
            IsOpen = false;
            canvas.enabled = false;
            MenuState.HideHud = false;
            MenuState.Pop();
            if (orbit != null)
            {
                orbit.enabled = true;
            }
        }

        private void Update()
        {
            if (!IsOpen)
            {
                return;
            }
            MenuState.ShowCursor(true);
            if (cam != null)
            {
                // 島の上を、ゆっくり回る（時間は止めているので、止めない時計で動かす）
                angle += Time.unscaledDeltaTime * 4f;
                Quaternion r = Quaternion.Euler(0f, angle, 0f);
                Vector3 pos = center + r * new Vector3(0f, 14f, -34f);
                cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(center + Vector3.up * 4f - pos));
            }
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame && !mainPanel.gameObject.activeSelf)
            {
                ShowPanel(mainPanel, firstMain);
            }
            // マウスで何も選んでいないときは、キーボードの上下で選べるよう、最初のボタンを選び直す
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null && Keyboard.current != null
                && (Keyboard.current.upArrowKey.wasPressedThisFrame || Keyboard.current.downArrowKey.wasPressedThisFrame))
            {
                EventSystem.current.SetSelectedGameObject(CurrentFirst()?.gameObject);
            }
        }

        private Button CurrentFirst() => newPanel.gameObject.activeSelf ? firstNew : settingsPanel.gameObject.activeSelf ? firstSettings : firstMain;

        // ================= 画面を組む =================

        private void Build()
        {
            canvas = UiKit.Canvas("TitleCanvas", 50);
            canvas.transform.SetParent(transform, false);
            Transform root = canvas.transform;
            UiKit.Panel("Shade", root, new Color(0.02f, 0.05f, 0.1f, 0.25f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).raycastTarget = false;
            if (UiArt.Get("emblem") != null)
            {
                Image em = UiKit.Panel("Emblem", root, Color.white, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-700f, -400f), new Vector2(-480f, -180f));
                em.sprite = UiArt.Get("emblem");
                em.type = Image.Type.Simple;
                em.preserveAspect = true;
                em.raycastTarget = false;
            }
            Text title = UiKit.Label("Title", root, "空渡り（仮）", 120, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-700f, -380f), new Vector2(700f, -170f));
            var shadow = title.gameObject.AddComponent<Outline>();
            shadow.effectColor = new Color(0.05f, 0.15f, 0.3f, 0.9f);
            shadow.effectDistance = new Vector2(4f, -4f);
            UiKit.Label("Sub", root, "風に乗って、島から島へ", 34, new Color(0.85f, 0.95f, 1f), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-600f, -440f), new Vector2(600f, -380f));

            // --- 最初の一覧 ---
            mainPanel = Panel("Main", 460f);
            float y = -30f;
            firstMain = MenuButton(mainPanel, "はじめから", ref y, () => ShowPanel(newPanel, firstNew));
            continueButton = MenuButton(mainPanel, "つづきから", ref y, OnContinue);
            MenuButton(mainPanel, "設定（音量・画面・操作）", ref y, () => ShowPanel(settingsPanel, firstSettings));
            MenuButton(mainPanel, "おわる", ref y, OnQuit);

            // --- はじめから：難しさと主人公 ---
            newPanel = Panel("New", 560f);
            UiKit.Label("D", newPanel, "難しさ", 30, Color.white, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(40f, -80f), new Vector2(-40f, -30f));
            firstNew = Choice(newPanel, "ふつう", 0, -130f, difficultyMarks, 0, () => { pickDifficulty = Difficulty.Normal; RefreshMarks(); });
            Choice(newPanel, "やさしい（受ける傷が少ない）", 1, -130f, difficultyMarks, 1, () => { pickDifficulty = Difficulty.Easy; RefreshMarks(); });
            UiKit.Label("H", newPanel, "主人公", 30, Color.white, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(40f, -240f), new Vector2(-40f, -190f));
            Choice(newPanel, "男の子", 0, -290f, heroMarks, 0, () => { pickGirl = false; RefreshMarks(); });
            Choice(newPanel, "女の子", 1, -290f, heroMarks, 1, () => { pickGirl = true; RefreshMarks(); });
            UiKit.Label("Note", newPanel, "選ばなかった方は、仲間（魔法使い）になります", 22, new Color(0.8f, 0.88f, 0.95f), TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(40f, -380f), new Vector2(-40f, -340f));
            UiKit.Button("Start", newPanel, "この内容で はじめる", 32, new Color(0.85f, 0.5f, 0.15f, 1f), new Vector2(0f, 0f), new Vector2(0.62f, 0f), new Vector2(40f, 30f), new Vector2(-10f, 110f), OnStartNew);
            UiKit.Button("Back", newPanel, "もどる", 28, ButtonColor, new Vector2(0.62f, 0f), new Vector2(1f, 0f), new Vector2(10f, 30f), new Vector2(-40f, 110f), () => ShowPanel(mainPanel, firstMain));
            RefreshMarks();

            // --- 設定 ---
            settingsPanel = Panel("Settings", 780f);
            float vol = PlayerPrefs.GetFloat("volume", 1f);
            AudioListener.volume = vol;
            firstSettings = SliderRow(settingsPanel, "全体の音量", -60f, vol, v => { AudioListener.volume = v; PlayerPrefs.SetFloat("volume", v); });
            SliderRow(settingsPanel, "音楽", -145f, PlayerPrefs.GetFloat("vol_music", 1f), v => AudioService.SetMusicSetting(v));
            SliderRow(settingsPanel, "効果音・足音", -230f, PlayerPrefs.GetFloat("vol_sfx", 1f), v => AudioService.SetSfxSetting(v));
            SliderRow(settingsPanel, "声", -315f, PlayerPrefs.GetFloat("vol_voice", 1f), v => AudioService.SetVoiceSetting(v));
            float sens = PlayerPrefs.GetFloat("sensitivity", 0.12f);
            ApplySensitivity(sens);
            SliderRow(settingsPanel, "マウスの感度", -400f, Mathf.InverseLerp(0.04f, 0.3f, sens), v => { float s = Mathf.Lerp(0.04f, 0.3f, v); ApplySensitivity(s); PlayerPrefs.SetFloat("sensitivity", s); });
            UiKit.Label("Screen", settingsPanel, "画面", 28, Color.white, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0.3f, 1f), new Vector2(40f, -490f), new Vector2(0f, -430f));
            UiKit.Button("Full", settingsPanel, "全画面", 26, ButtonColor, new Vector2(0.3f, 1f), new Vector2(0.65f, 1f), new Vector2(0f, -490f), new Vector2(-10f, -430f), () => Screen.fullScreenMode = FullScreenMode.FullScreenWindow);
            UiKit.Button("Window", settingsPanel, "窓", 26, ButtonColor, new Vector2(0.65f, 1f), new Vector2(1f, 1f), new Vector2(10f, -490f), new Vector2(-40f, -430f), () => Screen.fullScreenMode = FullScreenMode.Windowed);
            UiKit.Label("Keys", settingsPanel, "操作：WASD 移動 / Space ジャンプ・滑空 / Shift 回避 / 左クリック 攻撃\n右クリック 技1 / Q 技2 / Tab・1・2・3 仲間の切り替え / I 装備", 21, new Color(0.85f, 0.92f, 1f), TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(40f, -610f), new Vector2(-40f, -520f)).horizontalOverflow = HorizontalWrapMode.Wrap;
            UiKit.Button("Back", settingsPanel, "もどる", 28, ButtonColor, new Vector2(0.25f, 0f), new Vector2(0.75f, 0f), new Vector2(0f, 30f), new Vector2(0f, 100f), () => { PlayerPrefs.Save(); ShowPanel(mainPanel, firstMain); });
        }

        private static void ApplySensitivity(float s)
        {
            var o = FindFirstObjectByType<OrbitCamera>(FindObjectsInactive.Include);
            if (o != null)
            {
                o.Sensitivity = s;
            }
        }

        private RectTransform Panel(string name, float height)
        {
            Image p = UiKit.Panel(name, canvas.transform, Back, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-360f, 90f), new Vector2(360f, 90f + height));
            UiArt.Skin(p, "panel_dark", 1.4f, Color.white);
            return p.rectTransform;
        }

        private static Button MenuButton(RectTransform panel, string text, ref float y, UnityEngine.Events.UnityAction onClick)
        {
            Button b = UiKit.Button(text, panel, text, 34, ButtonColor, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(40f, y - 82f), new Vector2(-40f, y), onClick);
            y -= 104f;
            return b;
        }

        private Button Choice(RectTransform panel, string text, int column, float y, Image[] marks, int index, UnityEngine.Events.UnityAction onClick)
        {
            Vector2 min = new Vector2(column == 0 ? 0f : 0.5f, 1f);
            Vector2 max = new Vector2(column == 0 ? 0.5f : 1f, 1f);
            Button b = UiKit.Button(text, panel, text, 26, ButtonColor, min, max, new Vector2(column == 0 ? 40f : 10f, y - 70f), new Vector2(column == 0 ? -10f : -40f, y), onClick);
            marks[index] = UiKit.Panel("Mark", b.transform, Pick, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(0f, 6f));
            marks[index].raycastTarget = false;
            return b;
        }

        private Button SliderRow(RectTransform panel, string label, float y, float value, Action<float> onChange)
        {
            UiKit.Label(label, panel, label, 28, Color.white, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0.4f, 1f), new Vector2(40f, y - 60f), new Vector2(0f, y));
            RectTransform area = UiKit.Rect(label + "Slider", panel, new Vector2(0.4f, 1f), new Vector2(1f, 1f), new Vector2(0f, y - 50f), new Vector2(-40f, y - 10f));
            Image back = area.gameObject.AddComponent<Image>();
            back.color = new Color(0.1f, 0.18f, 0.28f, 1f);
            RectTransform fillArea = UiKit.Rect("FillArea", area, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Image fill = UiKit.Panel("Fill", fillArea, Pick, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            fill.raycastTarget = false;
            RectTransform handleArea = UiKit.Rect("HandleArea", area, Vector2.zero, Vector2.one, new Vector2(10f, 0f), new Vector2(-10f, 0f));
            Image handle = UiKit.Panel("Handle", handleArea, Color.white, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(-10f, -6f), new Vector2(10f, 6f));
            var s = area.gameObject.AddComponent<Slider>();
            s.fillRect = fill.rectTransform;
            s.handleRect = handle.rectTransform;
            s.targetGraphic = handle;
            s.minValue = 0f;
            s.maxValue = 1f;
            s.value = value;
            s.onValueChanged.AddListener(v => onChange(v));
            // 一覧の「最初のボタン」として返す型をそろえるため、スライダーの横に小さな印のボタンは作らず、null を返す
            return null;
        }

        private void RefreshMarks()
        {
            difficultyMarks[0].enabled = pickDifficulty == Difficulty.Normal;
            difficultyMarks[1].enabled = pickDifficulty == Difficulty.Easy;
            heroMarks[0].enabled = !pickGirl;
            heroMarks[1].enabled = pickGirl;
        }

        private void ShowPanel(RectTransform panel, Button first)
        {
            mainPanel.gameObject.SetActive(panel == mainPanel);
            newPanel.gameObject.SetActive(panel == newPanel);
            settingsPanel.gameObject.SetActive(panel == settingsPanel);
            continueButton.interactable = GameSession.HasSave;
            continueButton.GetComponentInChildren<Text>().color = GameSession.HasSave ? Color.white : new Color(1f, 1f, 1f, 0.35f);
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(first != null ? first.gameObject : null);
            }
        }

        // ================= 押したとき =================

        /// <summary>はじめから（テストからも呼ぶ）。</summary>
        public void StartNew(Difficulty difficulty, bool girl)
        {
            pickDifficulty = difficulty;
            pickGirl = girl;
            OnStartNew();
        }

        public void ShowNewGamePanel() => ShowPanel(newPanel, firstNew);
        public void ShowSettingsPanel() => ShowPanel(settingsPanel, firstSettings);

        public void PickDifficulty(Difficulty d) { pickDifficulty = d; RefreshMarks(); }
        public void PickHero(bool girl) { pickGirl = girl; RefreshMarks(); }

        private void OnStartNew()
        {
            Close();
            GameSession.StartNew(pickDifficulty, pickGirl);
        }

        private void OnContinue()
        {
            if (!GameSession.HasSave)
            {
                return;
            }
            Close();
            GameSession.Continue();
        }

        private static void OnQuit()
        {
            PlayerPrefs.Save();
            Application.Quit();
        }
    }
}
