using SkyCrossing.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SkyCrossing.Party
{
    /// <summary>
    /// 3人分の顔・体力・技の待ち時間を、画面の左下に並べる（操作中のキャラは大きく・明るく）。
    /// 顔をクリックすると、そのキャラに切り替わる（Alt を押している間は、マウスの矢印が出る）。
    /// 操作中のキャラの足もとには、光の輪を出す（設計図 第9版 3-3）。
    /// </summary>
    public sealed class PartyHud : MonoBehaviour
    {
        private Canvas canvas;

        private sealed class Slot
        {
            public RectTransform root;
            public Image frame;
            public Image face;
            public Text name;
            public Text job;
            public Image hp;
            public Image[] cd = new Image[2];
            public Text key;
        }

        private PartyManager party;
        private Slot[] slots;
        private Transform ring;
        private MaterialPropertyBlock ringBlock;
        private bool cursorShown;

        private void Start()
        {
            party = PartyManager.Instance;
            if (party == null)
            {
                enabled = false;
                return;
            }
            canvas = UiKit.Canvas("PartyHudCanvas", 10);
            canvas.transform.SetParent(transform, false);
            int n = party.Members.Count;
            slots = new Slot[n];
            for (int i = 0; i < n; i++)
            {
                int index = i;
                var s = new Slot();
                Button b = UiKit.Button("Member" + (i + 1), canvas.transform, null, 18, new Color(0.08f, 0.12f, 0.18f, 0.72f),
                    Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, () => party.SwitchTo(index));
                s.root = (RectTransform)b.transform;
                s.frame = b.GetComponent<Image>();
                UiArt.Skin(s.frame, "panel_dark", 3f, Color.white);
                s.face = UiKit.Panel("Face", s.root, Color.white, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(8f, 8f), new Vector2(64f, -8f));
                s.face.raycastTarget = false;
                s.key = UiKit.Label("Key", s.face.transform, (i + 1).ToString(), 22, new Color(1f, 1f, 1f, 0.9f), TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                s.name = UiKit.Label("Name", s.root, "", 20, Color.white, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(74f, -32f), new Vector2(-8f, -6f));
                s.job = UiKit.Label("Job", s.root, "", 16, new Color(1f, 1f, 1f, 0.8f), TextAnchor.UpperRight, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(74f, -32f), new Vector2(-10f, -8f));
                s.hp = UiKit.Bar("HP", s.root, new Color(0f, 0f, 0f, 0.6f), new Color(0.35f, 0.9f, 0.45f), new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(74f, 30f), new Vector2(-10f, 44f));
                for (int k = 0; k < 2; k++)
                {
                    float x0 = k == 0 ? 74f : 0f;
                    s.cd[k] = UiKit.Bar("Skill" + (k + 1), s.root, new Color(0f, 0f, 0f, 0.6f), new Color(0.6f, 0.9f, 1f),
                        new Vector2(k * 0.5f, 0f), new Vector2(k * 0.5f + 0.5f, 0f), new Vector2(x0 + 2f, 10f), new Vector2(-6f, 22f));
                }
                slots[i] = s;
            }

            var ringGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ringGo.name = "ControlledRing";
            Destroy(ringGo.GetComponent<Collider>());
            ring = ringGo.transform;
            ring.localScale = new Vector3(1.3f, 0.01f, 1.3f);
            Combat.FxMaterial.Apply(ringGo);
            var r = ringGo.GetComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ringBlock = new MaterialPropertyBlock();
            Layout();
        }

        private void Layout()
        {
            float y = 44f;   // いちばん下の操作の説明の行と重ならないように
            for (int i = slots.Length - 1; i >= 0; i--)
            {
                bool big = party.ControlledIndex == i;
                float w = big ? 380f : 320f;
                float h = big ? 96f : 76f;
                RectTransform rt = slots[i].root;
                rt.anchorMin = rt.anchorMax = Vector2.zero;
                rt.pivot = Vector2.zero;
                rt.anchoredPosition = new Vector2(24f, y);
                rt.sizeDelta = new Vector2(w, h);
                y += h + 8f;
            }
        }

        private const int NameSlots = 8;
        private readonly int[] nameMode = { -1, -1, -1, -1, -1, -1, -1, -1 };
        private readonly string[] nameBase = new string[NameSlots];
        private readonly string[] nameCache = new string[NameSlots];

        private void Update()
        {
            if (party == null)
            {
                return;
            }
            UpdateCursor();
            if (canvas != null && canvas.enabled == UI.MenuState.HideHud)
            {
                canvas.enabled = !UI.MenuState.HideHud;
            }
            Layout();
            for (int i = 0; i < slots.Length; i++)
            {
                PartyMember m = party.Members[i];
                Slot s = slots[i];
                if (m == null)
                {
                    continue;
                }
                bool controlled = party.ControlledIndex == i;
                Color jobColor = m.Build != null && m.Build.Job != null ? m.Build.Job.color : Color.gray;
                s.face.color = m.Health.IsDead ? new Color(0.3f, 0.3f, 0.3f) : jobColor;
                s.frame.color = UiArt.Available ? (controlled ? Color.white : new Color(0.78f, 0.8f, 0.86f, 0.85f)) : controlled ? new Color(0.16f, 0.24f, 0.34f, 0.9f) : new Color(0.08f, 0.12f, 0.18f, 0.7f);
                // 状態が変わったときだけ文字を作る（毎コマ作らない）
                int mode = m.Health.IsDead ? 1 : controlled ? 2 : 0;
                if (i < NameSlots && (nameMode[i] != mode || !ReferenceEquals(nameBase[i], m.DisplayName)))
                {
                    nameMode[i] = mode;
                    nameBase[i] = m.DisplayName;
                    nameCache[i] = m.DisplayName + (mode == 1 ? "（倒れている）" : mode == 2 ? "（操作中）" : "");
                }
                s.name.text = i < NameSlots ? nameCache[i] : m.DisplayName;
                s.job.text = m.Build != null && m.Build.Job != null ? m.Build.Job.displayName : "";
                float hpRatio = m.Health.Max > 0f ? m.Health.Current / m.Health.Max : 0f;
                UiKit.SetBar(s.hp, hpRatio);
                s.hp.color = hpRatio < 0.4f ? new Color(0.95f, 0.35f, 0.3f) : new Color(0.35f, 0.9f, 0.45f);
                for (int k = 0; k < 2; k++)
                {
                    var skill = m.Combat != null ? m.Combat.SkillAt(k) : null;
                    float ratio = skill == null ? 0f : skill.cooldown <= 0f ? 1f : 1f - m.Combat.CooldownLeft(k) / skill.cooldown;
                    UiKit.SetBar(s.cd[k], ratio);
                    s.cd[k].color = skill == null ? Color.clear : ratio >= 1f && m.Combat.Energy >= skill.energyCost ? skill.color : skill.color * 0.5f;
                }
            }

            PartyMember c = party.Controlled;
            if (ring != null && c != null)
            {
                ring.position = c.transform.position + Vector3.up * 0.04f;
                float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 4f);
                Color col = (c.Build != null && c.Build.Job != null ? c.Build.Job.color : Color.white) * pulse;
                ringBlock.SetColor("_BaseColor", col);
                ring.GetComponent<MeshRenderer>().SetPropertyBlock(ringBlock);
            }
        }

        /// <summary>Alt を押している間だけ、マウスの矢印を出して、顔をクリックできるようにする。</summary>
        private void UpdateCursor()
        {
            if (Application.isBatchMode || Keyboard.current == null)
            {
                return;
            }
            if (UI.MenuState.Open)
            {
                cursorShown = false;
                return;
            }
            bool alt = Keyboard.current.leftAltKey.isPressed || Keyboard.current.rightAltKey.isPressed;
            if (alt != cursorShown)
            {
                cursorShown = alt;
                Player.PlayerInputReader.LookBlocked = alt;
                Cursor.lockState = alt ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = alt;
            }
        }
    }
}
