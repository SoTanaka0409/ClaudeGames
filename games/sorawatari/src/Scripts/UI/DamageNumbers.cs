using System.Collections.Generic;
using SkyCrossing.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SkyCrossing.UI
{
    /// <summary>
    /// ダメージ・会心・回復・受けた傷の数字（設計案13 の第4章）。
    /// 24個の数字を最初に作って使い回す（作って捨てない）。0.3秒以内に同じ相手へ続けて当たったら1つにまとめる。
    /// 30mより先・カメラの後ろ・設定で「出さない」のときは出さない。時間が止まっている間は、数字も止まる。
    /// </summary>
    public sealed class DamageNumbers : MonoBehaviour
    {
        public const int PoolSize = 24;
        public const float MaxDistance = 30f;
        public const float MergeSeconds = 0.3f;

        public enum Kind { Normal, Crit, Heal, Taken }

        private sealed class Entry
        {
            public GameObject Go;
            public RectTransform Rect;
            public Text Label;
            public Outline Outline;
            public Text Tag;
            public bool Active;
            public Kind Kind;
            public float Value;
            public float Born;     // Time.time（時間が止まれば止まる）
            public float Life;
            public Vector3 World;
            public float JitterX;
            public float Tilt;
            public HealthComponent Target;
            public float LastHitAt;
        }

        private static readonly string[] Cache = new string[10000];

        private readonly Entry[] pool = new Entry[PoolSize];
        private Canvas canvas;
        private Camera cam;
        private int next;

        /// <summary>いま出ている数字の数（試験用）。</summary>
        public int ActiveCount
        {
            get
            {
                int n = 0;
                foreach (Entry e in pool) if (e != null && e.Active) n++;
                return n;
            }
        }

        /// <summary>最後に出した数字の文字（試験用）。</summary>
        public string LastText { get; private set; } = string.Empty;
        public Kind LastKind { get; private set; }

        private void Awake()
        {
            canvas = UiKit.Canvas("DamageNumbersCanvas", 40);
            canvas.transform.SetParent(transform, false);
            canvas.GetComponent<GraphicRaycaster>().enabled = false;
            for (int i = 0; i < PoolSize; i++)
            {
                var e = new Entry();
                e.Rect = UiKit.Rect("Num" + i, canvas.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), Vector2.zero, new Vector2(240f, 80f));
                e.Go = e.Rect.gameObject;
                e.Label = e.Go.AddComponent<Text>();
                e.Label.font = UiKit.Font;
                e.Label.alignment = TextAnchor.MiddleCenter;
                e.Label.raycastTarget = false;
                e.Label.horizontalOverflow = HorizontalWrapMode.Overflow;
                e.Label.verticalOverflow = VerticalWrapMode.Overflow;
                e.Label.fontStyle = FontStyle.Bold;
                e.Outline = e.Go.AddComponent<Outline>();
                e.Outline.effectDistance = new Vector2(2f, -2f);
                RectTransform tag = UiKit.Rect("Tag", e.Rect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-80f, -4f), new Vector2(80f, 36f));
                e.Tag = tag.gameObject.AddComponent<Text>();
                e.Tag.font = UiKit.Font;
                e.Tag.alignment = TextAnchor.MiddleCenter;
                e.Tag.raycastTarget = false;
                e.Tag.fontSize = 22;
                e.Tag.fontStyle = FontStyle.Bold;
                e.Tag.text = "会心！";
                e.Tag.color = Color.white;
                var tagOutline = tag.gameObject.AddComponent<Outline>();
                tagOutline.effectColor = new Color(0.7f, 0.31f, 0.12f, 1f);
                tagOutline.effectDistance = new Vector2(1.5f, -1.5f);
                e.Go.SetActive(false);
                pool[i] = e;
            }
        }

        private void OnEnable()
        {
            HealthComponent.AnyDamaged += OnDamaged;
            HealthComponent.AnyHealed += OnHealed;
        }

        private void OnDisable()
        {
            HealthComponent.AnyDamaged -= OnDamaged;
            HealthComponent.AnyHealed -= OnHealed;
        }

        private static string Text(float value)
        {
            int n = Mathf.Clamp(Mathf.RoundToInt(value), 0, 9999);
            return Cache[n] ?? (Cache[n] = n.ToString());
        }

        private void OnDamaged(HealthComponent target, float amount, DamageInfo info)
        {
            if (target == null || amount < 1f)
            {
                return;
            }
            if (target.Team == Team.Player)
            {
                Show(Kind.Taken, amount, target.transform.position + Vector3.up * 2.2f, target);
            }
            else
            {
                Vector3 p = info.HitPoint + Vector3.up * 0.3f + Vector3.up * (info.IsCrit ? 0.3f : 0f);
                Show(info.IsCrit ? Kind.Crit : Kind.Normal, amount, p, target);
            }
        }

        private void OnHealed(HealthComponent target, float amount)
        {
            if (target == null || amount < 1f || target.Team != Team.Player)
            {
                return;
            }
            Show(Kind.Heal, amount, target.transform.position + Vector3.up * 2.2f, target);
        }

        /// <summary>数字を1つ出す（試験からも呼べる）。出さなかったら false。</summary>
        public bool Show(Kind kind, float value, Vector3 world, HealthComponent target)
        {
            if (!GameSettings.ShowDamageNumbers)
            {
                return false;
            }
            if (cam == null) cam = Camera.main;
            if (cam == null)
            {
                return false;
            }
            Vector3 toPoint = world - cam.transform.position;
            if (toPoint.sqrMagnitude > MaxDistance * MaxDistance || Vector3.Dot(cam.transform.forward, toPoint) <= 0f)
            {
                return false;
            }
            // 0.3秒以内に同じ相手へ続けて当たった（会心でない）ふつうの傷は、1つにまとめる
            if (kind == Kind.Normal || kind == Kind.Taken)
            {
                foreach (Entry m in pool)
                {
                    if (m.Active && m.Kind == kind && m.Target == target && Time.time - m.LastHitAt <= MergeSeconds)
                    {
                        m.Value += value;
                        m.LastHitAt = Time.time;
                        m.World = world;
                        m.Born = Mathf.Max(m.Born, Time.time - 0.1f);   // 少し弾ませる
                        m.Label.text = (kind == Kind.Taken ? "-" : "") + Text(m.Value);
                        LastText = m.Label.text;
                        LastKind = kind;
                        return true;
                    }
                }
            }
            Entry e = null;
            for (int i = 0; i < PoolSize; i++)
            {
                Entry c = pool[(next + i) % PoolSize];
                if (!c.Active) { e = c; next = (next + i + 1) % PoolSize; break; }
            }
            if (e == null)
            {
                // いっぱいなら、いちばん古い物を消して使う
                e = pool[0];
                foreach (Entry c in pool) if (c.Born < e.Born) e = c;
            }
            e.Active = true;
            e.Go.SetActive(true);
            e.Kind = kind;
            e.Value = value;
            e.Born = Time.time;
            e.LastHitAt = Time.time;
            e.Target = target;
            e.World = world;
            e.JitterX = kind == Kind.Heal || kind == Kind.Taken ? 0f : Random.Range(-0.4f, 0.4f);
            e.Tilt = kind == Kind.Crit ? Random.Range(-8f, 8f) : 0f;
            e.Life = kind == Kind.Crit ? 0.9f : kind == Kind.Heal ? 0.8f : 0.7f;
            Style(e);
            string prefix = kind == Kind.Heal ? "+" : kind == Kind.Taken ? "-" : "";
            e.Label.text = prefix + Text(value);
            e.Tag.gameObject.SetActive(kind == Kind.Crit);
            LastText = e.Label.text;
            LastKind = kind;
            return true;
        }

        private static void Style(Entry e)
        {
            Color fill, edge;
            switch (e.Kind)
            {
                case Kind.Crit: fill = UiKit.Mofu.Hex("FFC93C"); edge = UiKit.Mofu.Hex("B4501E"); e.Label.fontSize = 60; break;
                case Kind.Heal: fill = UiKit.Mofu.Hex("8EF08A"); edge = UiKit.Mofu.Hex("2F7A3A"); e.Label.fontSize = 40; break;
                case Kind.Taken: fill = UiKit.Mofu.Hex("FF6B6B"); edge = UiKit.Mofu.Hex("5A1E1E"); e.Label.fontSize = 44; break;
                default: fill = Color.white; edge = UiKit.Mofu.Brown; e.Label.fontSize = 40; break;
            }
            e.Label.color = fill;
            e.Outline.effectColor = edge;
        }

        private void LateUpdate()
        {
            if (cam == null) cam = Camera.main;
            if (cam == null)
            {
                return;
            }
            float scale = canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
            foreach (Entry e in pool)
            {
                if (!e.Active)
                {
                    continue;
                }
                float age = Time.time - e.Born;
                if (age >= e.Life)
                {
                    e.Active = false;
                    e.Go.SetActive(false);
                    continue;
                }
                float t = age / e.Life;
                float rise = e.Kind == Kind.Crit ? 1.0f : e.Kind == Kind.Heal ? 0.6f : 0.8f;
                float up = rise * (1f - Mathf.Pow(1f - Mathf.Clamp01(age / 0.35f), 2f));
                if (e.Kind == Kind.Taken) up = -0.3f * Mathf.Clamp01(age / 0.2f) + 0.2f;   // 少し下へ落ちる
                Vector3 world = e.World + Vector3.up * up + cam.transform.right * e.JitterX;
                Vector3 sp = cam.WorldToScreenPoint(world);
                if (sp.z <= 0f)
                {
                    e.Go.SetActive(false);
                    continue;
                }
                e.Go.SetActive(true);
                // 弾み：0.1秒で 0.6→1.15→1.0（会心は 0.5→1.4→1.1）
                float pop = e.Kind == Kind.Crit
                    ? (age < 0.12f ? Mathf.Lerp(0.5f, 1.4f, age / 0.12f) : Mathf.Lerp(1.4f, 1.1f, Mathf.Clamp01((age - 0.12f) / 0.1f)))
                    : (age < 0.1f ? Mathf.Lerp(0.6f, 1.15f, age / 0.1f) : Mathf.Lerp(1.15f, 1f, Mathf.Clamp01((age - 0.1f) / 0.1f)));
                float dist = Mathf.Max(1f, (world - cam.transform.position).magnitude);
                float distScale = Mathf.Clamp(12f / dist, 0.6f, 1f);   // 遠いほど小さく（最小で 24px 相当）
                float fade = t > 0.65f ? 1f - (t - 0.65f) / 0.35f : 1f;   // 最後の部分で消える
                e.Rect.position = new Vector3(sp.x, sp.y, 0f);
                e.Rect.localScale = Vector3.one * (pop * distScale);
                e.Rect.localRotation = Quaternion.Euler(0f, 0f, e.Tilt);
                SetAlpha(e, fade);
            }
        }

        private static void SetAlpha(Entry e, float a)
        {
            Color c = e.Label.color;
            c.a = a;
            e.Label.color = c;
            Color o = e.Outline.effectColor;
            o.a = a;
            e.Outline.effectColor = o;
            Color t = e.Tag.color;
            t.a = a;
            e.Tag.color = t;
        }
    }
}
