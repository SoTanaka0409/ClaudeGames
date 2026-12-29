using System.Collections.Generic;
using SkyCrossing.Player;
using SkyCrossing.World;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SkyCrossing.UI
{
    /// <summary>
    /// 画面の上の「コンパスの帯」（A-3）。東西南北と、目的地・村・いちばん近い灯台の印、そこまでの距離を出す。
    /// 画面の外の印は、帯の端で矢印（◀ ▶）になる。ミニマップより軽い（文字と小さな四角だけ）。
    /// 文字は距離が変わったときだけ作り直す（毎フレーム作らない＝120 FPS を守る）。
    /// </summary>
    [NoAutoStaticsCleanup]
    public sealed class CompassBar : MonoBehaviour
    {
        private const float VisibleHalfAngle = 90f;   // 帯に映る範囲：正面の左右 90度（全体で 180度）
        private static readonly string[] Cardinals = { "北", "北東", "東", "南東", "南", "南西", "西", "北西" };

        private readonly List<NavMarker> markers = new List<NavMarker>(4);
        private readonly string[] distanceText = new string[4];
        private readonly int[] distanceKey = { -1, -1, -1, -1 };
        private float nextCollectAt;
        private GUIStyle small;
        private GUIStyle smallCentered;
        private Texture2D white;

        /// <summary>今出している印の数（試験用）。</summary>
        public int MarkerCount => markers.Count;

        /// <summary>印の取得（試験用）。</summary>
        public IReadOnlyList<NavMarker> Markers => markers;

        private void Update()
        {
            if (Time.unscaledTime < nextCollectAt)
            {
                return;
            }
            nextCollectAt = Time.unscaledTime + 0.25f;   // 目的地は 1秒に4回だけ調べる
            PlayerController player = PlayerController.Main;
            if (player != null)
            {
                NavTargets.Collect(player.transform.position, markers);
            }
        }

        private static Color KindColor(NavKind kind)
        {
            switch (kind)
            {
                case NavKind.Objective: return new Color(1f, 0.82f, 0.25f);
                case NavKind.Lighthouse: return new Color(1f, 0.95f, 0.55f);
                case NavKind.Updraft: return new Color(0.45f, 0.85f, 1f);
                default: return new Color(0.92f, 0.95f, 1f);
            }
        }

        // 印の文字は、中身が変わったときだけ作り直す
        private readonly string[] textCache = new string[4], textLabel = new string[4], textDist = new string[4];
        private readonly int[] textMode = { -1, -1, -1, -1 };

        private string MarkerText(int index, string label, string dist, int mode)
        {
            if (index >= textCache.Length)
            {
                return (mode == 1 ? "◀ " : "") + label + " " + dist + (mode == 2 ? " ▶" : "");
            }
            if (textMode[index] != mode || !ReferenceEquals(textLabel[index], label) || !ReferenceEquals(textDist[index], dist))
            {
                textMode[index] = mode;
                textLabel[index] = label;
                textDist[index] = dist;
                textCache[index] = (mode == 1 ? "◀ " : "") + label + " " + dist + (mode == 2 ? " ▶" : "");
            }
            return textCache[index];
        }

        private string Distance(int index, float meters)
        {
            // 5m きざみで文字を作る（細かく変わっても作り直さない）
            int key = Mathf.Max(0, Mathf.RoundToInt(meters / 5f)) * 5;
            if (index >= distanceText.Length)
            {
                return key + "m";
            }
            if (distanceKey[index] != key)
            {
                distanceKey[index] = key;
                distanceText[index] = key + "m";
            }
            return distanceText[index];
        }

        private void OnGUI()
        {
            if (MenuState.HideHud || MenuState.Open || Event.current.type != EventType.Repaint)
            {
                return;
            }
            Camera cam = Camera.main;
            if (cam == null)
            {
                return;
            }
            if (white == null)
            {
                white = Texture2D.whiteTexture;
                small = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
                small.normal.textColor = Color.white;
                smallCentered = new GUIStyle(small) { alignment = TextAnchor.MiddleCenter };
            }

            float width = Mathf.Min(760f, Screen.width * 0.5f);
            float half = width * 0.5f;
            float cx = Screen.width * 0.5f;
            float top = 14f;
            float height = 30f;
            float yaw = cam.transform.eulerAngles.y;

            // 帯の背景
            if (UiArt.Get("panel_dark") != null)
            {
                UiArt.DrawSliced(new Rect(cx - half - 12f, top - 8f, width + 24f, height + 18f), "panel_dark", new Color(1f, 1f, 1f, 0.9f), 0.25f);
            }
            else
            {
                GUI.color = new Color(0f, 0f, 0f, 0.45f);
                GUI.DrawTexture(new Rect(cx - half, top, width, height), white);
            }
            GUI.color = new Color(1f, 1f, 1f, 0.9f);
            GUI.DrawTexture(new Rect(cx - 1f, top + height - 6f, 2f, 6f), white);   // 正面の目盛り

            // 目盛り（15度ごと）と東西南北（45度ごと）
            for (int deg = 0; deg < 360; deg += 15)
            {
                float delta = Mathf.DeltaAngle(yaw, deg);
                if (Mathf.Abs(delta) > VisibleHalfAngle)
                {
                    continue;
                }
                float x = cx + delta / VisibleHalfAngle * half;
                bool major = deg % 45 == 0;
                GUI.color = new Color(1f, 1f, 1f, major ? 0.9f : 0.4f);
                GUI.DrawTexture(new Rect(x - 0.5f, top + (major ? 20f : 24f), 1f, major ? 10f : 6f), white);
                if (major)
                {
                    string c = Cardinals[deg / 45];
                    GUI.color = deg % 90 == 0 ? Color.white : new Color(1f, 1f, 1f, 0.7f);
                    GUI.Label(new Rect(x - 20f, top, 40f, 20f), c, smallCentered);
                }
            }

            // 印
            PlayerController player = PlayerController.Main;
            if (player == null)
            {
                GUI.color = Color.white;
                return;
            }
            Vector3 from = player.transform.position;
            for (int i = 0; i < markers.Count; i++)
            {
                NavMarker m = markers[i];
                Vector3 to = m.Position - from;
                float meters = new Vector2(to.x, to.z).magnitude;
                float bearing = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                float delta = Mathf.DeltaAngle(yaw, bearing);
                bool off = Mathf.Abs(delta) > VisibleHalfAngle;
                float x = off ? cx + Mathf.Sign(delta) * (half - 12f) : cx + delta / VisibleHalfAngle * half;
                Color color = KindColor(m.Kind);
                float size = m.Kind == NavKind.Objective ? 14f : 10f;
                Vector2 pivot = new Vector2(x, top + height + 12f);

                GUI.color = color;
                Matrix4x4 keep = GUI.matrix;
                GUIUtility.RotateAroundPivot(45f, pivot);   // ひし形にする
                GUI.DrawTexture(new Rect(pivot.x - size * 0.5f, pivot.y - size * 0.5f, size, size), white);
                GUI.matrix = keep;

                string text = MarkerText(i, m.Label, Distance(i, meters), off ? (delta < 0f ? 1 : 2) : 0);
                GUI.color = new Color(0f, 0f, 0f, 0.85f);
                GUI.Label(new Rect(x - 80f + 1.5f, pivot.y + 8f + 1.5f, 160f, 22f), text, smallCentered);
                GUI.color = color;
                GUI.Label(new Rect(x - 80f, pivot.y + 8f, 160f, 22f), text, smallCentered);
            }
            GUI.color = Color.white;
        }
    }
}
