using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace SkyCrossing.UI
{
    /// <summary>
    /// uGUI の画面を、コードで組み立てるための小さな道具（設計図 第9版：画面は uGUI）。
    /// 文字は Windows に入っている字（游ゴシック・メイリオ）をその場で読む（字のファイルを配らないため）。
    /// </summary>
    public static class UiKit
    {
        private static Font font;

        public static Font Font
        {
            get
            {
                if (font == null)
                {
                    font = Font.CreateDynamicFontFromOSFont(new[] { "Yu Gothic UI", "Meiryo UI", "Meiryo", "MS Gothic", "Arial" }, 20);
                }
                return font;
            }
        }

        private static Sprite rounded;

        /// <summary>角の丸い四角（9分割で伸ばす）。画像ファイルは使わず、起動時に1枚だけ作る。</summary>
        public static Sprite RoundedSprite
        {
            get
            {
                if (rounded != null) return rounded;
                const int size = 32;
                const float radius = 9f;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "UiRounded" };
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                        float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                        float d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(radius - d + 0.5f)));
                    }
                }
                tex.Apply();
                rounded = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
                return rounded;
            }
        }

        private static Sprite roundedLarge;

        /// <summary>大きなパネル用の、角のもっと丸い四角（半径 24px）。</summary>
        public static Sprite RoundedLargeSprite
        {
            get
            {
                if (roundedLarge != null) return roundedLarge;
                const int size = 64;
                const float radius = 24f;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "UiRoundedLarge" };
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                        float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                        float d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(radius - d + 0.5f)));
                    }
                }
                tex.Apply();
                roundedLarge = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
                return roundedLarge;
            }
        }

        /// <summary>もふもふ調の色の表（設計案13 の 2-2）。</summary>
        public static class Mofu
        {
            public static readonly Color Cream = Hex("FFF6E9");
            public static readonly Color CreamEdge = Hex("F3D9B8");
            public static readonly Color Brown = Hex("5A4636");
            public static readonly Color Tan = Hex("9A8270");
            public static readonly Color Sky = Hex("8FD3F4");
            public static readonly Color Sunset = Hex("FFB36B");
            public static readonly Color SunsetPress = Hex("E8954A");
            public static readonly Color Green = Hex("A8D98A");
            public static readonly Color Pink = Hex("F7A8B8");
            public static readonly Color Red = Hex("F27A7A");
            public static readonly Color Night = Hex("2E3A5C");

            public static Color Hex(string hex)
            {
                ColorUtility.TryParseHtmlString("#" + hex, out Color c);
                return c;
            }
        }

        /// <summary>毛並みのパネル：やわらかい影＋クリーム色の地＋こげ茶の細い縁。</summary>
        public static Image SoftPanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, float alpha = 0.94f)
        {
            if (UiArt.Available)
            {
                // 自作の毛並みパネル（影・縫い目・肉球・羽根つき）
                Image art = Panel(name, parent, Color.white, anchorMin, anchorMax, offsetMin, offsetMax);
                UiArt.Skin(art, "panel_fur", 1f, new Color(1f, 1f, 1f, Mathf.Clamp01(alpha + 0.06f)));
                return art;
            }
            Image shade = Panel(name + "Shadow", parent, new Color(Mofu.Brown.r, Mofu.Brown.g, Mofu.Brown.b, 0.22f), anchorMin, anchorMax, offsetMin + new Vector2(0f, -8f), offsetMax + new Vector2(0f, -8f));
            shade.sprite = RoundedLargeSprite;
            shade.raycastTarget = false;
            Image p = Panel(name, parent, new Color(Mofu.Cream.r, Mofu.Cream.g, Mofu.Cream.b, alpha), anchorMin, anchorMax, offsetMin, offsetMax);
            p.sprite = RoundedLargeSprite;
            var o = p.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(Mofu.CreamEdge.r * 0.8f, Mofu.CreamEdge.g * 0.7f, Mofu.CreamEdge.b * 0.6f, 0.9f);
            o.effectDistance = new Vector2(3f, 3f);
            return p;
        }

        /// <summary>ボタンに自作の絵（ふつう・乗せた・押した）をはめる。絵が無ければ false。</summary>
        internal static bool SkinButton(Button b, Image img)
        {
            if (!UiArt.Available)
            {
                return false;
            }
            UiArt.Skin(img, "btn_n", 1f, Color.white);
            b.transition = Selectable.Transition.SpriteSwap;
            var ss = new SpriteState
            {
                highlightedSprite = UiArt.Get("btn_h"),
                selectedSprite = UiArt.Get("btn_h"),
                pressedSprite = UiArt.Get("btn_p"),
                disabledSprite = UiArt.Get("btn_p"),
            };
            b.spriteState = ss;
            return true;
        }

        /// <summary>やわらかいボタン：乗せると少しふくらみ、押すとへこみ、はなすと弾む（実時間で動くので、ポーズ中も動く）。</summary>
        public static Button SoftButton(string name, Transform parent, string text, int size, Color color, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 offsetMin, Vector2 offsetMax, UnityEngine.Events.UnityAction onClick)
        {
            Image img = Panel(name, parent, color, anchorMin, anchorMax, offsetMin, offsetMax);
            img.sprite = RoundedLargeSprite;
            var o = img.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(Mofu.Brown.r, Mofu.Brown.g, Mofu.Brown.b, 0.55f);
            o.effectDistance = new Vector2(2.5f, -2.5f);
            var b = img.gameObject.AddComponent<Button>();
            var colors = b.colors;
            colors.highlightedColor = new Color(1.06f, 1.06f, 1.06f, 1f);
            colors.pressedColor = new Color(0.9f, 0.82f, 0.74f, 1f);
            colors.selectedColor = new Color(1.04f, 1.04f, 1.04f, 1f);
            b.colors = colors;
            b.targetGraphic = img;
            if (SkinButton(b, img))
            {
                var oo = img.gameObject.GetComponent<Outline>();
                if (oo != null) Object.Destroy(oo);
            }
            if (onClick != null) b.onClick.AddListener(onClick);
            img.gameObject.AddComponent<SoftButtonFx>();
            if (!string.IsNullOrEmpty(text))
            {
                Text t = Label("Text", img.transform, text, size, Mofu.Brown, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                var sh = t.GetComponent<Shadow>();
                if (sh != null) sh.effectColor = new Color(1f, 1f, 1f, 0.35f);
            }
            return b;
        }

        /// <summary>キーの絵：クリーム地の小さな札、下に影。</summary>
        public static RectTransform KeyCap(string label, Transform parent, Vector2 anchoredPos, float width)
        {
            Image shade = Panel("KeyShadow", parent, new Color(Mofu.Brown.r, Mofu.Brown.g, Mofu.Brown.b, 0.45f), new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
            shade.raycastTarget = false;
            shade.rectTransform.pivot = new Vector2(0f, 1f);
            shade.rectTransform.anchoredPosition = anchoredPos + new Vector2(0f, -4f);
            shade.rectTransform.sizeDelta = new Vector2(width, 40f);
            Image cap = Panel("KeyCap_" + label, parent, Mofu.Cream, new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
            cap.raycastTarget = false;
            cap.rectTransform.pivot = new Vector2(0f, 1f);
            cap.rectTransform.anchoredPosition = anchoredPos;
            cap.rectTransform.sizeDelta = new Vector2(width, 40f);
            if (UiArt.Available)
            {
                shade.gameObject.SetActive(false);
                UiArt.Skin(cap, "keycap", 1f, Color.white);
            }
            else
            {
                var o = cap.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(Mofu.Brown.r, Mofu.Brown.g, Mofu.Brown.b, 0.7f);
                o.effectDistance = new Vector2(1.5f, -1.5f);
            }
            Text t = Label("Text", cap.transform, label, 22, Mofu.Brown, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(0f, 5f), Vector2.zero);
            t.GetComponent<Shadow>().enabled = false;
            return cap.rectTransform;
        }

        public static Canvas Canvas(string name, int order)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            EnsureEventSystem();
            return canvas;
        }

        /// <summary>マウスのクリックを受けるための部品（場面に1つ）。</summary>
        public static void EnsureEventSystem()
        {
            if (Object.FindAnyObjectByType<EventSystem>() != null)
            {
                return;
            }
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            Object.DontDestroyOnLoad(es);
        }

        public static RectTransform Rect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            return rt;
        }

        public static Image Panel(string name, Transform parent, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            RectTransform rt = Rect(name, parent, anchorMin, anchorMax, offsetMin, offsetMax);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = RoundedSprite;
            img.type = Image.Type.Sliced;
            img.color = color;
            return img;
        }

        /// <summary>横に伸びる棒（体力・待ち時間）。</summary>
        public static Image Bar(string name, Transform parent, Color back, Color fill, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            Image bg = Panel(name, parent, back, anchorMin, anchorMax, offsetMin, offsetMax);
            bool art = UiArt.Available && UiArt.Get("bar_back") != null;
            Image f = Panel("Fill", bg.transform, fill, Vector2.zero, Vector2.one, art ? new Vector2(3f, 3f) : Vector2.zero, art ? new Vector2(-3f, -3f) : Vector2.zero);
            f.rectTransform.pivot = new Vector2(0f, 0.5f);
            if (art)
            {
                UiArt.Skin(bg, "bar_back", 2.4f, Color.white);
                UiArt.Skin(f, "bar_fill", 2.4f, fill);
            }
            return f;
        }

        public static void SetBar(Image fill, float ratio)
        {
            fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(ratio), 1f);
        }

        public static Text Label(string name, Transform parent, string text, int size, Color color, TextAnchor align,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            RectTransform rt = Rect(name, parent, anchorMin, anchorMax, offsetMin, offsetMax);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            var shadow = rt.gameObject.AddComponent<Shadow>();   // 文字の下にやわらかい影（空の背景でも読める）
            shadow.effectColor = new Color(0.02f, 0.06f, 0.14f, 0.55f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
            return t;
        }

        public static Button Button(string name, Transform parent, string text, int size, Color color, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 offsetMin, Vector2 offsetMax, UnityEngine.Events.UnityAction onClick)
        {
            Image img = Panel(name, parent, color, anchorMin, anchorMax, offsetMin, offsetMax);
            var b = img.gameObject.AddComponent<Button>();
            var colors = b.colors;
            colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            b.colors = colors;
            b.targetGraphic = img;
            bool skinned = !string.IsNullOrEmpty(text) && SkinButton(b, img);
            if (skinned)
            {
                img.gameObject.AddComponent<SoftButtonFx>();
            }
            if (onClick != null)
            {
                b.onClick.AddListener(onClick);
            }
            if (!string.IsNullOrEmpty(text))
            {
                Label("Text", img.transform, text, size, skinned ? Mofu.Brown : Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            }
            return b;
        }
    }
}
