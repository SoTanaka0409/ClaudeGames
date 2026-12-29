using SkyCrossing.Core;
using SkyCrossing.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SkyCrossing.UI
{
    /// <summary>
    /// ポーズ画面（設計案13 の3章）。Esc で開閉。ゲームの時間は止まり（MenuState）、音楽は小さく、効果音は止まる。
    /// 左に項目（再開・操作説明・音量・画面・タイトルへ）、右に中身。会話中も開ける（会話を飛ばすのは Backspace）。
    /// </summary>
    public sealed class PauseScreen : MonoBehaviour
    {
        public static PauseScreen Instance { get; private set; }

        public bool IsOpen { get; private set; }

        /// <summary>いま右に出している中身（試験用）：controls／volume／screen／title。</summary>
        public string Page { get; private set; } = "controls";

        private Canvas canvas;
        private RectTransform dim, root;
        private readonly System.Collections.Generic.Dictionary<string, RectTransform> pages = new System.Collections.Generic.Dictionary<string, RectTransform>();
        private float openedAt;
        private float closing = -1f;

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
                ApplyAudio(false);
                MenuState.Pop();
            }
        }

        private bool EscPressed()
        {
            Keyboard kb = Keyboard.current;
            return kb != null && kb.escapeKey.wasPressedThisFrame;
        }

        private void Update()
        {
            if (IsOpen)
            {
                MenuState.ShowCursor(true);
                Animate();
            }
            if (!EscPressed())
            {
                return;
            }
            if (IsOpen)
            {
                Close();
            }
            else if (CanOpen())
            {
                Open();
            }
        }

        /// <summary>タイトル・装備などが開いている間、ほかの画面を閉じた同じコマには開かない。</summary>
        private static bool CanOpen()
        {
            if (MenuState.Open || MenuState.ClosedThisFrame)
            {
                return false;
            }
            if (TitleScreen.Instance != null && TitleScreen.Instance.IsOpen)
            {
                return false;
            }
            return PlayerController.Main != null;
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
            closing = -1f;
            canvas.enabled = true;
            openedAt = Time.unscaledTime;
            MenuState.Push();
            ApplyAudio(true);
            ShowPage("controls");
        }

        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }
            IsOpen = false;
            canvas.enabled = false;
            PlayerPrefs.Save();
            ApplyAudio(false);
            MenuState.Pop();   // すぐに時間が動き出す（ゆっくり戻さない）
        }

        private static void ApplyAudio(bool paused)
        {
            AudioService.SetMusicDuck(paused ? 0.3f : 1f);
            AudioListener.pause = paused;
        }

        private void Animate()
        {
            // 開くとき：パネルが下から弾んで出る（0.2秒、実時間）
            float t = Mathf.Clamp01((Time.unscaledTime - openedAt) / 0.2f);
            float ease = 1f - Mathf.Pow(1f - t, 3f);
            root.anchoredPosition = new Vector2(0f, (1f - ease) * -80f);
            root.localScale = Vector3.one * Mathf.Lerp(0.94f, 1f, ease);
            dim.GetComponent<Image>().color = new Color(UiKit.Mofu.Night.r, UiKit.Mofu.Night.g, UiKit.Mofu.Night.b, 0.55f * ease);
        }

        // ================= 画面を組む =================

        private void Build()
        {
            canvas = UiKit.Canvas("PauseCanvas", 70);
            canvas.transform.SetParent(transform, false);
            Image dimImg = UiKit.Panel("Dim", canvas.transform, new Color(0.18f, 0.23f, 0.36f, 0.55f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            dimImg.sprite = null;
            dimImg.type = Image.Type.Simple;
            dim = dimImg.rectTransform;
            root = UiKit.Rect("Root", canvas.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-960f, -540f), new Vector2(960f, 540f));
            root.pivot = new Vector2(0.5f, 0.5f);

            // 左：項目
            UiKit.SoftPanel("Menu", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-840f, -300f), new Vector2(-420f, 300f));
            UiKit.Label("Head", root, "ポーズ", 44, UiKit.Mofu.Brown, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-840f, 205f), new Vector2(-420f, 285f));
            string[] names = { "再開", "操作説明", "音量", "画面", "タイトルへ" };
            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                float top = 190f - i * 92f;
                Color c = i == 0 ? UiKit.Mofu.Sunset : UiKit.Mofu.CreamEdge;
                UiKit.SoftButton(names[i], root, names[i], 30, c, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(-810f, top - 72f), new Vector2(-450f, top), () => OnMenu(index));
            }

            // 右：中身
            UiKit.SoftPanel("Body", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-390f, -320f), new Vector2(840f, 320f));
            BuildControlsPage();
            BuildVolumePage();
            BuildScreenPage();
            BuildTitlePage();
        }

        private RectTransform NewPage(string id, string title)
        {
            RectTransform page = UiKit.Rect("Page_" + id, root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-390f, -320f), new Vector2(840f, 320f));
            UiKit.Label("Title", page, title, 38, UiKit.Mofu.Brown, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(40f, -80f), new Vector2(-40f, -20f));
            pages[id] = page;
            return page;
        }

        private void OnMenu(int index)
        {
            switch (index)
            {
                case 0: Close(); break;
                case 1: ShowPage("controls"); break;
                case 2: ShowPage("volume"); break;
                case 3: ShowPage("screen"); break;
                case 4: ShowPage("title"); break;
            }
        }

        public void ShowPage(string id)
        {
            Page = id;
            foreach (var kv in pages)
            {
                kv.Value.gameObject.SetActive(kv.Key == id);
            }
        }

        private void BuildControlsPage()
        {
            RectTransform page = NewPage("controls", "操作説明");
            // 4つのグループを、2列×2段に並べる
            float[] colX = { 40f, 400f, 40f, 820f };      // 動く／戦う／仲間（動くの下）／そのほか
            float[] startY = { -100f, -100f, -300f, -100f };
            int gi = 0;
            foreach (ControlsTable.Group g in ControlsTable.Groups)
            {
                float x = colX[gi];
                float y = startY[gi];
                UiKit.Label("G_" + g.Name, page, "◆ " + g.Name, 26, UiKit.Mofu.Sky * 0.6f + UiKit.Mofu.Brown * 0.4f, TextAnchor.MiddleLeft,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, y - 36f), new Vector2(x + 500f, y));
                float rowY = y - 46f;
                foreach (ControlsTable.Entry e in g.Entries)
                {
                    float kx = x;
                    foreach (string k in e.Keys)
                    {
                        float w = Mathf.Max(40f, 14f + k.Length * 17f);
                        UiKit.KeyCap(k, page, new Vector2(kx, rowY), w);
                        kx += w + 6f;
                    }
                    UiKit.Label("W_" + e.What, page, e.What, 22, UiKit.Mofu.Brown, TextAnchor.MiddleLeft,
                        new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Mathf.Max(kx + 10f, x + 170f), rowY - 40f), new Vector2(x + 560f, rowY));
                    rowY -= 44f;
                }
                gi++;
            }
        }

        private void BuildVolumePage()
        {
            RectTransform page = NewPage("volume", "音量");
            SliderRow(page, "全体の音量", -120f, PlayerPrefs.GetFloat("volume", 1f), v => { AudioListener.volume = v; PlayerPrefs.SetFloat("volume", v); });
            SliderRow(page, "音楽", -230f, PlayerPrefs.GetFloat("vol_music", 1f), v => AudioService.SetMusicSetting(v));
            SliderRow(page, "効果音・足音", -340f, PlayerPrefs.GetFloat("vol_sfx", 1f), v => AudioService.SetSfxSetting(v));
            SliderRow(page, "声", -450f, PlayerPrefs.GetFloat("vol_voice", 1f), v => AudioService.SetVoiceSetting(v));
        }

        private Text shakeLabel, damageLabel;

        private void BuildScreenPage()
        {
            RectTransform page = NewPage("screen", "画面");
            UiKit.Label("Win", page, "ウィンドウ", 28, UiKit.Mofu.Brown, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -190f), new Vector2(240f, -120f));
            UiKit.SoftButton("Full", page, "全画面", 26, UiKit.Mofu.CreamEdge, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(260f, -190f), new Vector2(470f, -120f), () => Screen.fullScreenMode = FullScreenMode.FullScreenWindow);
            UiKit.SoftButton("Window", page, "窓", 26, UiKit.Mofu.CreamEdge, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(490f, -190f), new Vector2(700f, -120f), () => Screen.fullScreenMode = FullScreenMode.Windowed);

            UiKit.Label("Shake", page, "画面のゆれ", 28, UiKit.Mofu.Brown, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -300f), new Vector2(240f, -230f));
            Button shake = UiKit.SoftButton("ShakeBtn", page, "", 26, UiKit.Mofu.CreamEdge, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(260f, -300f), new Vector2(470f, -230f), () => { GameSettings.ShakeLevel = (GameSettings.ShakeLevel + 2) % 3; RefreshScreenLabels(); });
            shakeLabel = shake.GetComponentInChildren<Text>();

            UiKit.Label("Dmg", page, "ダメージの数字", 28, UiKit.Mofu.Brown, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -410f), new Vector2(250f, -340f));
            Button dmg = UiKit.SoftButton("DmgBtn", page, "", 26, UiKit.Mofu.CreamEdge, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(260f, -410f), new Vector2(470f, -340f), () => { GameSettings.ShowDamageNumbers = !GameSettings.ShowDamageNumbers; RefreshScreenLabels(); });
            damageLabel = dmg.GetComponentInChildren<Text>();
            RefreshScreenLabels();
        }

        private void RefreshScreenLabels()
        {
            if (shakeLabel != null) shakeLabel.text = GameSettings.ShakeLevel == 2 ? "ふつう" : GameSettings.ShakeLevel == 1 ? "弱い" : "切る";
            if (damageLabel != null) damageLabel.text = GameSettings.ShowDamageNumbers ? "出す" : "出さない";
        }

        private void BuildTitlePage()
        {
            RectTransform page = NewPage("title", "タイトルへ戻る");
            UiKit.Label("Ask", page, "保存して、タイトルへ戻りますか？", 30, UiKit.Mofu.Brown, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(40f, -230f), new Vector2(-40f, -150f));
            UiKit.SoftButton("Yes", page, "はい", 30, UiKit.Mofu.Sunset, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -380f), new Vector2(340f, -280f), ReturnToTitle);
            UiKit.SoftButton("No", page, "いいえ", 30, UiKit.Mofu.CreamEdge, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(370f, -380f), new Vector2(670f, -280f), () => ShowPage("controls"));
        }

        /// <summary>保存して、場面を読み直してタイトルへ（試験からも呼べる）。</summary>
        public void ReturnToTitle()
        {
            GameSession.Save();
            PlayerPrefs.Save();
            Close();
            MenuState.ResetAll();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private Button SliderRow(RectTransform panel, string label, float y, float value, System.Action<float> onChange)
        {
            UiKit.Label(label, panel, label, 28, UiKit.Mofu.Brown, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0.4f, 1f), new Vector2(40f, y - 60f), new Vector2(0f, y));
            RectTransform area = UiKit.Rect(label + "Slider", panel, new Vector2(0.4f, 1f), new Vector2(1f, 1f), new Vector2(0f, y - 50f), new Vector2(-40f, y - 10f));
            Image back = area.gameObject.AddComponent<Image>();
            back.sprite = UiKit.RoundedSprite;
            back.type = Image.Type.Sliced;
            back.color = new Color(UiKit.Mofu.CreamEdge.r, UiKit.Mofu.CreamEdge.g, UiKit.Mofu.CreamEdge.b, 1f);
            RectTransform fillArea = UiKit.Rect("FillArea", area, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Image fill = UiKit.Panel("Fill", fillArea, UiKit.Mofu.Sky, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            fill.raycastTarget = false;
            RectTransform handleArea = UiKit.Rect("HandleArea", area, Vector2.zero, Vector2.one, new Vector2(14f, 0f), new Vector2(-14f, 0f));
            Image handle = UiKit.Panel("Handle", handleArea, UiKit.Mofu.Cream, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(-14f, -4f), new Vector2(14f, 4f));
            var s = area.gameObject.AddComponent<Slider>();
            s.fillRect = fill.rectTransform;
            s.handleRect = handle.rectTransform;
            s.targetGraphic = handle;
            s.minValue = 0f;
            s.maxValue = 1f;
            s.value = value;
            s.onValueChanged.AddListener(v => onChange(v));
            return null;
        }
    }
}
