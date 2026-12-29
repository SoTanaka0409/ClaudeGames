using SkyCrossing.Combat;
using SkyCrossing.Core;
using SkyCrossing.Dialogue;
using SkyCrossing.Enemies;
using SkyCrossing.Player;
using SkyCrossing.World;
using UnityEngine;

namespace SkyCrossing.UI
{
    /// <summary>
    /// 試作用の画面表示（体力・滑空の体力・風の力・今やること・話しかける案内・FPS）。
    /// 見た目は段階2で作り直す。
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class PrototypeHud : MonoBehaviour
    {
        [SerializeField] private PlayerController player;
        [SerializeField] private PlayerCombat combat;
        [SerializeField] private HealthComponent health;

        private bool showFps = true;
        private float fpsSmoothed = 60f;
        private string toast;
        private float toastUntil;
        private GUIStyle label;
        private GUIStyle big;
        private GUIStyle small;
        private Texture2D white;
        private float hurtFlashUntil;
        private EnemyBrain[] enemies = new EnemyBrain[0];

        public void Configure(PlayerController newPlayer, PlayerCombat newCombat, HealthComponent newHealth)
        {
            player = newPlayer;
            combat = newCombat;
            health = newHealth;
        }

        private void OnEdgeWind() => Toast("風が強くて、これ以上は進めない");

        private void OnDestroy()
        {
            SkyCrossing.World.IslandBoundary.Warned -= OnEdgeWind;
            GuideTrail.NoTarget -= OnNoGuideTarget;
        }

        private void Start()
        {
            enemies = FindObjectsByType<EnemyBrain>();
            if (health != null)
            {
                health.Damaged += _ => hurtFlashUntil = Time.unscaledTime + 0.25f;
            }
            SkyCrossing.World.IslandBoundary.Warned += OnEdgeWind;
            GuideTrail.NoTarget += OnNoGuideTarget;
            if (RespawnService.Instance != null)
            {
                RespawnService.Instance.Respawned += fall => Toast(fall ? "雲の下へ落ちた…灯台から再開" : "倒れた…灯台から再開");
            }
            if (ObjectiveBoard.Instance != null)
            {
                ObjectiveBoard.Instance.Advanced += i => Toast(ObjectiveBoard.Instance.IsLast ? "目的を達成！ あとは自由に探検できます" : "目的を達成！ 次の目的が出ました");
            }
            if (QuestLog.Instance != null)
            {
                QuestLog.Instance.StateChanged += s =>
                {
                    if (s == QuestState.Active) Toast("依頼を受けた：陣地を解放せよ");
                    if (s == QuestState.ReadyToReport) Toast("陣地を解放した！ 風の道が動き出した");
                    if (s == QuestState.Done) Toast("依頼完了");
                };
            }
        }

        private float fpsTextAt;
        private string fpsText = string.Empty;
        private string switchText = string.Empty;
        private static readonly string[] ChargeTexts = new string[11];

        private static string ChargeText(int percent)
        {
            int i = Mathf.Clamp(percent / 10, 0, 10);
            return ChargeTexts[i] ??= $"ため中 {i * 10}%";
        }

        private float dimUntil;

        /// <summary>画面を少し暗くする（ボスの必殺技のため）。</summary>
        public void Dim(float seconds) => dimUntil = Time.unscaledTime + seconds;

        public void Toast(string text)
        {
            toast = text;
            toastUntil = Time.unscaledTime + 3.5f;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt > 0f)
            {
                fpsSmoothed = Mathf.Lerp(fpsSmoothed, 1f / dt, 0.05f);
            }
            if (player != null && player.Input != null && player.Input.DebugFpsPressed)
            {
                showFps = !showFps;
            }
        }

        private void Bar(Rect r, float value, float max, Color color, string text)
        {
            float t = max > 0f ? Mathf.Clamp01(value / max) : 0f;
            if (UiArt.Get("bar_back") != null)
            {
                // 自作の絵：木と革の枠＋つやのある中身（9分割なので、どの長さでも崩れない）
                float sc = r.height / 32f;
                UiArt.DrawSliced(r, "bar_back", Color.white, sc);
                float pad = 3f * sc;
                var fr = new Rect(r.x + pad, r.y + pad, (r.width - pad * 2f) * t, r.height - pad * 2f);
                if (fr.width > 1f) UiArt.DrawSliced(fr, "bar_fill", color, sc * 0.8f);
                GUI.color = Color.white;
                Shadowed(new Rect(r.x + 10f, r.y + 2f, r.width, r.height), text, small);
                return;
            }
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(r, white);
            GUI.color = color;
            GUI.DrawTexture(new Rect(r.x + 2f, r.y + 2f, (r.width - 4f) * t, r.height - 4f), white);
            GUI.color = Color.white;
            Shadowed(new Rect(r.x + 8f, r.y + 2f, r.width, r.height), text, small);
        }

        /// <summary>雲の白い背景でも読めるよう、黒い影を付けて文字を書く。</summary>
        private static void Shadowed(Rect r, string text, GUIStyle style)
        {
            Color keep = style.normal.textColor;
            style.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
            GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, style);
            style.normal.textColor = keep;
            GUI.Label(r, text, style);
        }

        /// <summary>戦っている敵・傷ついた敵の頭の上に、体力の帯を出す。</summary>
        private void DrawEnemyBars()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                return;
            }
            foreach (EnemyBrain e in enemies)
            {
                if (e == null || e.IsDead || e.Health == null)
                {
                    continue;
                }
                bool hurt = e.Health.Current < e.Health.Max;
                if (!e.IsEngaged && !hurt)
                {
                    continue;
                }
                Vector3 head = e.transform.position + Vector3.up * 2.2f;
                Vector3 sp = cam.WorldToScreenPoint(head);
                if (sp.z <= 0f || sp.z > 60f)
                {
                    continue;
                }
                float w = Mathf.Lerp(90f, 40f, sp.z / 60f);
                var r = new Rect(sp.x - w * 0.5f, Screen.height - sp.y, w, 8f);
                GUI.color = new Color(0f, 0f, 0f, 0.6f);
                GUI.DrawTexture(r, white);
                GUI.color = e.IsWindingUp ? new Color(1f, 0.55f, 0.1f) : new Color(0.95f, 0.25f, 0.25f);
                GUI.DrawTexture(new Rect(r.x + 1f, r.y + 1f, (r.width - 2f) * (e.Health.Current / e.Health.Max), r.height - 2f), white);
                GUI.color = Color.white;
            }
        }

        // 毎コマ文字を作り直さない（メモリの確保を減らす）。値が変わったときだけ作る
        private int hpCur = -1, hpMax = -1;
        private string hpText = string.Empty;
        private string objSrc, objLine = string.Empty;

        private string HealthText(float cur, float max)
        {
            int c = Mathf.RoundToInt(cur), m = Mathf.RoundToInt(max);
            if (c != hpCur || m != hpMax)
            {
                hpCur = c;
                hpMax = m;
                hpText = $"体力 {c}/{m}";
            }
            return hpText;
        }

        /// <summary>画面に出す「今の目的」の元の文（依頼の表があればそれ、なければ掲示板）。</summary>
        public static string ObjectiveSource()
        {
            return QuestLog.Instance != null ? QuestLog.Instance.CurrentObjective : ObjectiveBoard.Instance != null ? ObjectiveBoard.Instance.CurrentText : string.Empty;
        }

        /// <summary>目的の1行を作る。（試験からも呼べる）</summary>
        public static string ComposeObjectiveLine(string objective, bool hasGuide)
        {
            string text = string.IsNullOrEmpty(objective) ? "まわりを歩いて、島を探検しよう" : objective;
            // 目的の文の中に、案内の言葉（「（G：…）」）が入っていたら、取り除く（表を書いた人が足しても二重にならない）
            int open = text.IndexOf("（G：", System.StringComparison.Ordinal);
            if (open >= 0)
            {
                int close = text.IndexOf('）', open);
                text = (close > open ? text.Remove(open, close - open + 1) : text.Substring(0, open)).TrimEnd();
            }
            // 案内先があるときだけ、1回だけ足す
            if (hasGuide && text.IndexOf('G') < 0)
            {
                return "▶ " + text + "　［G］案内";
            }
            return "▶ " + text;
        }

        private bool objGuide;
        private float objGuideCheckAt;
        private bool objGuideChanged;

        private string ObjectiveLine(string objective)
        {
            // 案内先があるかは、0.25秒おきにだけ調べる
            if (Time.unscaledTime >= objGuideCheckAt)
            {
                objGuideCheckAt = Time.unscaledTime + 0.25f;
                bool has = player != null && NavTargets.TryGetObjective(player.transform.position, out _);
                if (has != objGuide)
                {
                    objGuide = has;
                    objGuideChanged = true;
                }
            }
            if (objGuideChanged || !string.Equals(objective, objSrc))
            {
                objGuideChanged = false;
                objSrc = objective;
                objLine = ComposeObjectiveLine(objective, objGuide);
            }
            return objLine;
        }

        private float noGuideToastAt = -10f;

        private void OnNoGuideTarget()
        {
            if (Time.unscaledTime - noGuideToastAt < 4f)
            {
                return;
            }
            noGuideToastAt = Time.unscaledTime;
            Toast("今は案内する場所がありません");
        }

        private void OnGUI()
        {
            if (MenuState.HideHud || MenuState.Open)
            {
                return;
            }
            if (white == null)
            {
                white = Texture2D.whiteTexture;
                label = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold };
                label.normal.textColor = Color.white;
                small = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold };
                small.normal.textColor = Color.white;
                big = new GUIStyle(GUI.skin.label) { fontSize = 26, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                big.normal.textColor = Color.white;
            }

            DrawEnemyBars();
            if (SkyCrossing.World.IslandBoundary.Strength > 0.01f)
            {
                GUI.color = new Color(0.92f, 0.97f, 1f, 0.5f * SkyCrossing.World.IslandBoundary.Strength);   // 向かい風で、画面が白くかすむ
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), white);
                GUI.color = Color.white;
            }
            if (Time.unscaledTime < dimUntil)
            {
                GUI.color = new Color(0f, 0f, 0.05f, 0.4f);   // 必殺技のため：画面が暗くなる
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), white);
                GUI.color = Color.white;
            }
            if (Time.unscaledTime < hurtFlashUntil)
            {
                GUI.color = new Color(1f, 0f, 0f, 0.25f * (hurtFlashUntil - Time.unscaledTime) / 0.25f);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), white);
                GUI.color = Color.white;
            }

            float x = 24f;
            float y = 24f;
            if (health != null)
            {
                Bar(new Rect(x, y, 340f, 28f), health.Current, health.Max, new Color(0.9f, 0.3f, 0.3f), HealthText(health.Current, health.Max));
                y += 34f;
            }
            if (player != null)
            {
                Bar(new Rect(x, y, 340f, 28f), player.Stamina, player.MaxStamina, new Color(1f, 0.85f, 0.35f), "滑空の持久力（滑空・ダッシュで減る）");
                y += 34f;
            }
            if (combat != null)
            {
                Bar(new Rect(x, y, 340f, 28f), combat.Energy, combat.MaxEnergy, new Color(0.45f, 1f, 0.9f),
                    combat.Energy >= combat.BladeCost ? "風の力（右クリックで風の刃）" : "風の力（剣を当ててためる）");
                y += 34f;
                Bar(new Rect(x, y, 340f, 24f), combat.UltimateGauge, SkyCrossing.Combat.PlayerCombat.UltimateMax, combat.UltimateReady ? new Color(1f, 0.7f, 0.2f) : new Color(0.7f, 0.55f, 0.95f),
                    combat.UltimateReady ? "必殺技 ―― R で風の大爆発！" : "必殺技ゲージ（敵に当ててためる）");
                y += 36f;
            }

            // 今の目的は、いつも1行出す（依頼の前でも・目的の表が無くても）
            string objective = ObjectiveSource();
            Shadowed(new Rect(x, y, 700f, 30f), ObjectiveLine(objective), label);
            y += 30f;
            if (player != null)
            {
                string state = player.State switch
                {
                    MoveState.Glide => "滑空中（Space でやめる）",
                    MoveState.WindCurrent => "風の道",
                    MoveState.DebugFly => "試験飛行（F2 で戻る・Shift で速く）",
                    MoveState.Air => player.InUpdraft ? "上昇気流（Space で滑空すると上がる）" : "空中（Space で滑空）",
                    _ => string.Empty,
                };
                if (combat != null && combat.IsCharging && combat.ChargeRatio > 0.15f)
                {
                    state = combat.ChargeRatio >= 1f ? "ため攻撃（離すと強い一撃）" : ChargeText(Mathf.FloorToInt(combat.ChargeRatio * 10f) * 10);
                }
                if (!string.IsNullOrEmpty(state))
                {
                    Shadowed(new Rect(x, y, 700f, 30f), state, label);
                }
            }

            bool talking = DialogueRunner.Instance != null && DialogueRunner.Instance.IsOpen;
            if (!talking && NpcInteractable.Nearby != null)
            {
                Shadowed(new Rect(0f, Screen.height * 0.62f, Screen.width, 40f), "E：話しかける", big);
            }

            if (!string.IsNullOrEmpty(toast) && Time.unscaledTime < toastUntil)
            {
                Shadowed(new Rect(0f, Screen.height * 0.18f, Screen.width, 50f), toast, big);
            }

            if (showFps)
            {
                // 表示の文字は 0.25秒ごとに作り直す（毎フレーム作らない）
                if (Time.unscaledTime >= fpsTextAt)
                {
                    fpsTextAt = Time.unscaledTime + 0.25f;
                    string pos = player != null ? $"  位置 {player.transform.position.x:0},{player.transform.position.y:0},{player.transform.position.z:0}" : string.Empty;
                    Party.PartyManager pm = Party.PartyManager.Instance;
                    switchText = pm != null ? $"操作 {pm.ControlledIndex + 1} 止め {(PlayerInputReader.DialogueLocked ? "会話" : "なし")} 画面 {MenuState.OpenCount}" : string.Empty;
                    fpsText = $"FPS {fpsSmoothed:0}{pos}";
                }
                Shadowed(new Rect(Screen.width - 460f, 16f, 450f, 28f), fpsText, label);
                Shadowed(new Rect(Screen.width - 460f, 42f, 450f, 28f), switchText, label);   // 切り替えの状態（原因が分かるように）
            }

            Shadowed(new Rect(24f, Screen.height - 34f, Screen.width, 28f),
                (Party.PartyManager.Instance != null
                    ? "WASD 移動 / Space ジャンプ・滑空 / Shift 回避 / 左クリック 攻撃 / 右クリック 技1 / Q 技2 / Tab・1・2・3 仲間を切り替え / Alt＋クリック 顔で切り替え / E 話す / I 装備（村・灯台） / R 必殺技 / G 光の道案内 / F3 表示"
                    : "WASD 移動 / Space ジャンプ・滑空 / Shift 回避・ダッシュ / 左クリック 剣（長押しでため攻撃） / 右クリック 風の刃 / E 話す / F2 試験飛行 / F3 表示 / Esc ポーズ"), label);
        }
    }
}
