using System.Collections.Generic;
using SkyCrossing.Core;
using SkyCrossing.Data;
using SkyCrossing.Party;
using SkyCrossing.Player;
using SkyCrossing.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SkyCrossing.UI
{
    /// <summary>
    /// 装備画面（設計図 第9版 1-2）。マウスのクリックだけで、役職・武器・技1・技2 を替えられる。
    /// ・左：キャラの姿（ドラッグで回る、待機の動き）。右：持ち物の一覧。真ん中：数値（一覧にマウスを乗せると「前→後」）。
    /// ・下：顔をクリックして、見るキャラを替える。
    /// ・開けるのは、村（最初の場所の近く）と再開の灯台の近くだけ。I キーで開く／Esc か「×閉じる」で閉じる。
    /// ・開いている間は、ゲームの時間を止める。替えた物は、その場で姿と遊びの中の数値・技・動きに反映する。閉じると保存する。
    /// </summary>
    public sealed class EquipmentScreen : MonoBehaviour
    {
        public enum Tab { Members, Weapon, Job, Skill }

        public static EquipmentScreen Instance { get; private set; }

        [SerializeField] private float checkpointRadius = 10f;
        [SerializeField] private float villageRadius = 40f;

        public bool IsOpen { get; private set; }
        public Tab CurrentTab { get; private set; } = Tab.Weapon;
        public int SkillSlot { get; private set; }
        public PartyMember Viewed { get; private set; }

        /// <summary>今の一覧のボタン（テストで、クリックの代わりに押す）。</summary>
        public IReadOnlyList<Button> ListButtons => listButtons;
        public IReadOnlyList<Button> FaceButtons => faceButtons;
        public Button CloseButton { get; private set; }
        public string StatsText => statsText != null ? statsText.text : "";
        public Button RemoveButton { get; private set; }
        public Button[] TabButtons { get; } = new Button[4];
        public Button[] SlotButtons { get; } = new Button[4];

        private Canvas canvas;
        private RectTransform listRoot;
        private readonly List<Button> listButtons = new List<Button>();
        private readonly List<Button> faceButtons = new List<Button>();
        private Text nameText, statsText, descText, toastText;
        private readonly Text[] slotTexts = new Text[4];
        private RawImage preview;
        private Camera previewCam;
        private RenderTexture previewTexture;
        private float previewYaw = 200f;
        private float toastUntil;
        private Animator viewedAnimator;
        private AnimatorUpdateMode savedUpdateMode;
        private string hoverDescription;

        private static readonly Color Back = new Color(0.05f, 0.08f, 0.14f, 0.92f);
        private static readonly Color Box = new Color(0.1f, 0.15f, 0.24f, 0.95f);
        /// <summary>自作の絵のボタンは、選ばれている物は明るく、ほかは少し落とした色にする。</summary>
        private static Color ArtTint(bool on, Color selected) => UiArt.Available ? (on ? Color.white : new Color(0.82f, 0.74f, 0.66f, 1f)) : (on ? selected : ButtonColor);

        private static readonly Color ButtonColor = new Color(0.15f, 0.28f, 0.42f, 1f);
        private static readonly Color Selected = new Color(0.85f, 0.52f, 0.18f, 1f);
        private static readonly Color Up = new Color(0.45f, 1f, 0.5f);
        private static readonly Color Down = new Color(1f, 0.45f, 0.4f);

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
                MenuState.HideHud = false;
                MenuState.Pop();
            }
            if (previewTexture != null)
            {
                previewTexture.Release();
            }
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && !(TitleScreen.Instance != null && TitleScreen.Instance.IsOpen))
            {
                if (!IsOpen && kb.iKey.wasPressedThisFrame)
                {
                    TryOpen();
                }
                else if (IsOpen && (kb.escapeKey.wasPressedThisFrame || kb.iKey.wasPressedThisFrame))
                {
                    Close();
                }
            }
            if (toastText != null)
            {
                toastText.enabled = Time.unscaledTime < toastUntil;
            }
            if (IsOpen)
            {
                MenuState.ShowCursor(true);
                PlacePreviewCamera();
            }
        }

        /// <summary>今いる場所で開けるか（村の中か、再開の灯台の近く）。</summary>
        public bool CanOpenHere()
        {
            PlayerController pc = PlayerController.Controlled;
            if (pc == null)
            {
                return false;
            }
            Vector3 p = pc.transform.position;
            foreach (Checkpoint cp in FindObjectsByType<Checkpoint>(FindObjectsInactive.Exclude))
            {
                if ((cp.transform.position - p).sqrMagnitude <= checkpointRadius * checkpointRadius)
                {
                    return true;
                }
            }
            Transform village = RespawnService.Instance != null ? RespawnService.Instance.DefaultPoint : null;
            return village != null && (village.position - p).sqrMagnitude <= villageRadius * villageRadius;
        }

        /// <summary>I キー：開けない場所なら、短い案内を出す。</summary>
        public bool TryOpen()
        {
            if (!CanOpenHere())
            {
                Toast("装備は、村か再開の灯台の近くで変えられます");
                return false;
            }
            Open();
            return true;
        }

        public void Open()
        {
            if (IsOpen || PartyManager.Instance == null)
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
            previewCam.enabled = previewTexture != null;
            View(PartyManager.Instance.Controlled ?? PartyManager.Instance.Members[0]);
            SelectTab(Tab.Weapon);
        }

        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }
            IsOpen = false;
            canvas.enabled = false;
            previewCam.enabled = false;
            RestoreAnimator();
            MenuState.HideHud = false;
            MenuState.Pop();
            GameSession.Save();
        }

        private void Toast(string message)
        {
            if (canvas == null)
            {
                Build();
                canvas.enabled = false;
            }
            toastText.text = message;
            toastUntil = Time.unscaledTime + 2.5f;
        }

        // ================= 見るキャラ・一覧 =================

        public void View(PartyMember m)
        {
            if (m == null)
            {
                return;
            }
            RestoreAnimator();
            Viewed = m;
            // 時間を止めていても、姿は待機の動きをする
            viewedAnimator = m.GetComponentInChildren<Animator>();
            if (viewedAnimator != null)
            {
                savedUpdateMode = viewedAnimator.updateMode;
                viewedAnimator.updateMode = AnimatorUpdateMode.UnscaledTime;
            }
            previewYaw = 200f;
            Refresh();
        }

        private void RestoreAnimator()
        {
            if (viewedAnimator != null)
            {
                viewedAnimator.updateMode = savedUpdateMode;
                viewedAnimator = null;
            }
        }

        public void SelectTab(Tab tab)
        {
            CurrentTab = tab;
            Refresh();
        }

        public void SelectSkillSlot(int slot)
        {
            SkillSlot = Mathf.Clamp(slot, 0, 1);
            CurrentTab = Tab.Skill;
            Refresh();
        }

        private void Refresh()
        {
            if (Viewed == null || canvas == null)
            {
                return;
            }
            BuildApplier b = Viewed.Build;
            hoverDescription = null;
            nameText.text = $"{Viewed.DisplayName}　／　役職：{(b.Job != null ? b.Job.displayName : "なし")}";
            ShowStats(null);
            slotTexts[0].text = "役職\n" + (b.Job != null ? b.Job.displayName : "－");
            slotTexts[1].text = "武器\n" + (b.Weapon != null ? b.Weapon.displayName : "－");
            slotTexts[2].text = "技1\n" + (b.Skills[0] != null ? b.Skills[0].displayName : "（空き）");
            slotTexts[3].text = "技2\n" + (b.Skills[1] != null ? b.Skills[1].displayName : "（空き）");
            for (int i = 0; i < 4; i++)
            {
                bool on = (i == 0 && CurrentTab == Tab.Job) || (i == 1 && CurrentTab == Tab.Weapon) || (CurrentTab == Tab.Skill && i == 2 + SkillSlot);
                SlotButtons[i].image.color = on ? Selected : ButtonColor;
                TabButtons[i].image.color = ArtTint((int)CurrentTab == i, Selected);
            }
            RemoveButton.gameObject.SetActive(CurrentTab == Tab.Skill);
            for (int i = 0; i < faceButtons.Count; i++)
            {
                faceButtons[i].image.color = ArtTint(PartyManager.Instance.Members[i] == Viewed, Selected);
            }
            RebuildList();
            descText.text = DefaultDescription();
        }

        private string DefaultDescription()
        {
            BuildApplier b = Viewed.Build;
            switch (CurrentTab)
            {
                case Tab.Job: return b.Job != null ? b.Job.description : "";
                case Tab.Weapon: return b.Weapon != null ? b.Weapon.description : "";
                case Tab.Skill: return b.Skills[SkillSlot] != null ? b.Skills[SkillSlot].description : "この枠は空いています";
                default: return "見るキャラを選びます（下の顔でも替えられます）";
            }
        }

        private void RebuildList()
        {
            foreach (Button old in listButtons)
            {
                old.gameObject.SetActive(false);
                Destroy(old.gameObject);
            }
            listButtons.Clear();
            BuildApplier b = Viewed.Build;
            PartyDatabase db = b.Database;
            float y = -10f;
            switch (CurrentTab)
            {
                case Tab.Members:
                    foreach (PartyMember m in PartyManager.Instance.Members)
                    {
                        PartyMember target = m;
                        AddItem(ref y, m.DisplayName + "（" + (m.Build.Job != null ? m.Build.Job.displayName : "") + "）", m == Viewed, () => View(target), null, null);
                    }
                    break;
                case Tab.Job:
                    foreach (JobDefinition job in db.jobs)
                    {
                        if (job == null) continue;
                        JobDefinition j = job;
                        WeaponDefinition w = j.defaultWeapon != null ? j.defaultWeapon : b.Weapon;
                        PartyMember holder = PartyRules.HolderOf(PartyManager.Instance.Members, j.id, Viewed);
                        string label = j.displayName + (holder != null ? $"　（{holder.DisplayName}が使用中・選ぶと入れ替え）" : "");
                        AddItem(ref y, label, b.Job == j, () => PickJob(j),
                            () => { ShowStats(StatBlock.Compute(j, w)); descText.text = j.description + (holder != null ? $"\n（同じ役職は2人で使えません。選ぶと、{holder.DisplayName}と役職を入れ替えます）" : "\n（役職を替えると、武器と技は その役職の最初の物になります）"); }, j.color, holder != null);
                    }
                    break;
                case Tab.Weapon:
                    foreach (WeaponDefinition weapon in OwnedWeapons(db))
                    {
                        WeaponDefinition w = weapon;
                        bool fits = b.Job == null || w.kind == b.Job.preferredWeapon;
                        AddItem(ref y, w.displayName + (fits ? "" : "（不得意：攻撃 2割減）"), b.Weapon == w, () => EquipWeapon(w),
                            () => { ShowStats(StatBlock.Compute(b.Job, w)); descText.text = w.description; }, null);
                    }
                    break;
                case Tab.Skill:
                    foreach (SkillDefinition skill in Learnable(b.Job, db))
                    {
                        SkillDefinition s = skill;
                        bool inThis = b.Skills[SkillSlot] == s;
                        bool inOther = b.Skills[1 - SkillSlot] == s;
                        string mark = inOther ? $"（技{2 - SkillSlot}に入っている）" : "";
                        AddItem(ref y, $"{s.displayName}　風の力 {s.energyCost:0}・待ち {s.cooldown:0.#}秒{mark}", inThis, () => EquipSkill(s),
                            () => { ShowStats(null); descText.text = s.description; }, null);
                    }
                    break;
            }
        }

        private static IEnumerable<WeaponDefinition> OwnedWeapons(PartyDatabase db)
        {
            // 持ち物（店や宝箱は G1 以降）。今は表の武器をすべて持っている扱い。
            foreach (WeaponDefinition w in db.weapons)
            {
                if (w != null) yield return w;
            }
        }

        private static IEnumerable<SkillDefinition> Learnable(JobDefinition job, PartyDatabase db)
        {
            if (job != null && job.learnableSkills != null && job.learnableSkills.Length > 0)
            {
                foreach (SkillDefinition s in job.learnableSkills)
                {
                    if (s != null) yield return s;
                }
                yield break;
            }
            foreach (SkillDefinition s in db.skills)
            {
                if (s != null) yield return s;
            }
        }

        private void AddItem(ref float y, string text, bool equipped, UnityEngine.Events.UnityAction onClick, System.Action onHover, Color? accent, bool dim = false)
        {
            Color bg = equipped ? new Color(0.25f, 0.42f, 0.3f, 1f) : dim ? new Color(0.09f, 0.09f, 0.11f, 0.95f) : ButtonColor;
            Button btn = UiKit.Button("Item", listRoot, null, 24, bg,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(10f, y - 60f), new Vector2(-10f, y), onClick);
            UiKit.Label("Text", btn.transform, (equipped ? "★ " : "▸ ") + text + (equipped ? "　装備中" : ""), 24, dim ? new Color(0.55f, 0.55f, 0.58f) : Color.white, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(accent.HasValue ? 34f : 16f, 0f), new Vector2(-10f, 0f));
            if (accent.HasValue)
            {
                UiKit.Panel("Color", btn.transform, accent.Value, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(10f, 12f), new Vector2(24f, -12f)).raycastTarget = false;
            }
            if (onHover != null)
            {
                var relay = btn.gameObject.AddComponent<UiPointerRelay>();
                relay.Enter = onHover;
                relay.Exit = () => { ShowStats(null); descText.text = DefaultDescription(); };
            }
            listButtons.Add(btn);
            y -= 68f;
        }

        /// <summary>役職を選ぶ。ほかの仲間が使っている役職なら、その仲間と入れ替える（同じ役職は2人で使えない）。</summary>
        public void PickJob(JobDefinition j)
        {
            BuildApplier b = Viewed.Build;
            if (j == null || b.Job == j)
            {
                Refresh();
                return;
            }
            PartyMember holder = PartyRules.HolderOf(PartyManager.Instance.Members, j.id, Viewed);
            string mine = b.Job != null ? b.Job.id : null;
            b.ChangeJob(j.id);
            if (holder != null && mine != null)
            {
                holder.Build.ChangeJob(mine);
            }
            PartyRules.EnsureUniqueJobs(PartyManager.Instance.Members);
            Refresh();
        }

        public void EquipWeapon(WeaponDefinition w)
        {
            MemberBuild nb = Viewed.Build.Current.Clone();
            nb.weaponId = w.id;
            Viewed.Build.Apply(nb);
            Refresh();
        }

        public void EquipSkill(SkillDefinition s)
        {
            MemberBuild nb = Viewed.Build.Current.Clone();
            if (nb.skillIds == null || nb.skillIds.Length < 2)
            {
                nb.skillIds = new string[2];
            }
            int other = 1 - SkillSlot;
            if (nb.skillIds[other] == s.id)
            {
                // もう片方の枠に入っている技なら、入れ替える
                nb.skillIds[other] = nb.skillIds[SkillSlot];
            }
            nb.skillIds[SkillSlot] = s.id;
            Viewed.Build.Apply(nb);
            Refresh();
        }

        public void RemoveSkill()
        {
            MemberBuild nb = Viewed.Build.Current.Clone();
            if (nb.skillIds != null && SkillSlot < nb.skillIds.Length)
            {
                nb.skillIds[SkillSlot] = null;
            }
            Viewed.Build.Apply(nb);
            Refresh();
        }

        // ================= 数値の表示 =================

        private void ShowStats(StatBlock? after)
        {
            BuildApplier b = Viewed.Build;
            StatBlock now = b.Stats;
            float energy = Viewed.Combat != null ? Viewed.Combat.MaxEnergy : 100f;
            string Row(string label, float a, float? z, string fmt)
            {
                string head = $"{label}　{a.ToString(fmt)}";
                if (!z.HasValue || Mathf.Abs(z.Value - a) < 0.05f)
                {
                    return z.HasValue ? head + $" → {z.Value.ToString(fmt)}" : head;
                }
                float d = z.Value - a;
                string col = ColorUtility.ToHtmlStringRGB(d > 0 ? Up : Down);
                return head + $" → <color=#{col}>{z.Value.ToString(fmt)}（{(d > 0 ? "＋" : "－")}{Mathf.Abs(d).ToString(fmt)}）</color>";
            }
            statsText.text =
                Row("体力", now.MaxHealth, after?.MaxHealth, "0") + $"　　風の力 {energy:0}\n" +
                "――――――――――――――――\n" +
                Row("攻撃", now.Attack, after?.Attack, "0.#") + "\n" +
                Row("守り", now.Defense, after?.Defense, "0.#") + "\n" +
                Row("速さ", now.RunSpeed, after?.RunSpeed, "0.#");
        }

        // ================= 姿のカメラ =================

        private void PlacePreviewCamera()
        {
            if (Viewed == null || previewCam == null)
            {
                return;
            }
            Vector3 root = Viewed.transform.position;
            Quaternion r = Quaternion.Euler(0f, Viewed.transform.eulerAngles.y + previewYaw, 0f);
            Vector3 pos = root + Vector3.up * 1.1f + r * Vector3.forward * -3.2f;
            previewCam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(root + Vector3.up * 0.95f - pos));
        }

        // ================= 画面を組む =================

        private void Build()
        {
            canvas = UiKit.Canvas("EquipmentCanvas", 40);
            canvas.transform.SetParent(transform, false);
            Transform root = canvas.transform;
            toastText = UiKit.Label("Toast", root, "", 30, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-600f, 120f), new Vector2(600f, 180f));
            toastText.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
            // 案内（toast）だけは、画面が閉じていても出すため、別の板に置く
            Canvas toastCanvas = UiKit.Canvas("EquipmentToast", 41);
            toastCanvas.transform.SetParent(transform, false);
            toastText.transform.SetParent(toastCanvas.transform, false);

            Image screen = UiKit.Panel("Screen", root, Back, Vector2.zero, Vector2.one, new Vector2(40f, 40f), new Vector2(-40f, -40f));
            Transform s = screen.transform;

            // 上：分類のつまみと、閉じる
            string[] tabNames = { "仲間", "装備", "役職", "技" };
            for (int i = 0; i < 4; i++)
            {
                Tab t = (Tab)i;
                TabButtons[i] = UiKit.Button("Tab" + i, s, tabNames[i], 28, ButtonColor, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(20f + i * 170f, -80f), new Vector2(180f + i * 170f, -20f), () => { if (t == Tab.Skill) SelectSkillSlot(SkillSlot); else SelectTab(t); });
            }
            CloseButton = UiKit.Button("Close", s, "× 閉じる", 28, new Color(0.45f, 0.18f, 0.18f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-220f, -80f), new Vector2(-20f, -20f), Close);

            // 左：キャラの姿
            Image left = UiKit.Panel("Left", s, Box, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(20f, 140f), new Vector2(540f, -100f));
            UiArt.Skin(left, "panel_dark", 2f, Color.white);
            // 画面の無い裏の実行（自動テスト）では、姿の絵を作れないので作らない
            bool canRender = SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
            previewTexture = canRender ? new RenderTexture(520, 760, 24, RenderTextureFormat.ARGB32) { name = "EquipPreview" } : null;
            preview = new GameObject("Preview", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            preview.transform.SetParent(left.transform, false);
            var prt = preview.rectTransform;
            prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one; prt.offsetMin = new Vector2(6f, 6f); prt.offsetMax = new Vector2(-6f, -6f);
            preview.texture = previewTexture;
            preview.gameObject.AddComponent<UiPointerRelay>().Drag = d => previewYaw += d.x * 0.4f;
            UiKit.Label("Hint", left.transform, "ドラッグで回す", 20, new Color(1f, 1f, 1f, 0.7f), TextAnchor.LowerCenter, Vector2.zero, new Vector2(1f, 0f), new Vector2(0f, 10f), new Vector2(0f, 40f));
            var camGo = new GameObject("EquipPreviewCamera");
            camGo.transform.SetParent(transform, false);
            previewCam = camGo.AddComponent<Camera>();
            previewCam.targetTexture = previewTexture;
            previewCam.fieldOfView = 34f;
            previewCam.nearClipPlane = 0.1f;
            previewCam.farClipPlane = 400f;
            previewCam.clearFlags = CameraClearFlags.Skybox;
            previewCam.enabled = false;

            // 真ん中：名前・数値・枠
            Image mid = UiKit.Panel("Middle", s, Box, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(560f, 140f), new Vector2(1180f, -100f));
            UiArt.Skin(mid, "panel_dark", 2f, Color.white);
            nameText = UiKit.Label("Name", mid.transform, "", 30, Color.white, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -70f), new Vector2(-24f, -16f));
            statsText = UiKit.Label("Stats", mid.transform, "", 30, Color.white, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -330f), new Vector2(-24f, -90f));
            statsText.supportRichText = true;
            statsText.horizontalOverflow = HorizontalWrapMode.Wrap;
            UiKit.Label("SlotHint", mid.transform, "枠をクリック → 右の一覧から選ぶ", 22, new Color(0.8f, 0.88f, 0.95f), TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -380f), new Vector2(-24f, -340f));
            for (int i = 0; i < 4; i++)
            {
                int slot = i;
                float x0 = 24f + i * 146f;
                SlotButtons[i] = UiKit.Button("Slot" + i, mid.transform, null, 24, ButtonColor, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x0, -500f), new Vector2(x0 + 136f, -390f),
                    () => { if (slot == 0) SelectTab(Tab.Job); else if (slot == 1) SelectTab(Tab.Weapon); else SelectSkillSlot(slot - 2); });
                slotTexts[i] = UiKit.Label("Text", SlotButtons[i].transform, "", 22, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(4f, 0f), new Vector2(-4f, 0f));
                slotTexts[i].horizontalOverflow = HorizontalWrapMode.Wrap;
            }

            // 右：一覧と説明
            Image right = UiKit.Panel("Right", s, Box, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(1200f, 140f), new Vector2(-20f, -100f));
            UiArt.Skin(right, "panel_dark", 2f, Color.white);
            UiKit.Label("ListTitle", right.transform, "持ち物（クリックで選ぶ）", 24, new Color(0.8f, 0.88f, 0.95f), TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -50f), new Vector2(-20f, -10f));
            listRoot = UiKit.Rect("List", right.transform, new Vector2(0f, 0.36f), new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(0f, -56f));
            UiKit.Panel("Line", right.transform, new Color(1f, 1f, 1f, 0.2f), new Vector2(0f, 0.35f), new Vector2(1f, 0.35f), new Vector2(16f, -1f), new Vector2(-16f, 1f));
            descText = UiKit.Label("Desc", right.transform, "", 24, Color.white, TextAnchor.UpperLeft, new Vector2(0f, 0f), new Vector2(1f, 0.34f), new Vector2(20f, 90f), new Vector2(-20f, -10f));
            descText.horizontalOverflow = HorizontalWrapMode.Wrap;
            RemoveButton = UiKit.Button("Remove", right.transform, "外す", 26, new Color(0.4f, 0.25f, 0.2f, 1f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-200f, 16f), new Vector2(-20f, 74f), RemoveSkill);

            // 下：顔（見るキャラを替える）
            float fx = 20f;
            IReadOnlyList<PartyMember> members = PartyManager.Instance != null ? PartyManager.Instance.Members : new List<PartyMember>();
            foreach (PartyMember m in members)
            {
                PartyMember target = m;
                Button face = UiKit.Button("Face", s, m.DisplayName, 26, ButtonColor, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(fx, 30f), new Vector2(fx + 320f, 110f), () => View(target));
                faceButtons.Add(face);
                fx += 340f;
            }
            UiKit.Label("Help", s, "一覧にマウスを乗せると「今 → 替えた後」が出ます。I か Esc で閉じる", 22, new Color(0.8f, 0.88f, 0.95f), TextAnchor.MiddleRight,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-900f, 30f), new Vector2(-20f, 110f));
        }
    }
}
