using SkyCrossing.Dialogue;
using SkyCrossing.Enemies;
using SkyCrossing.Player;
using SkyCrossing.World;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SkyCrossing.UI
{
    /// <summary>
    /// 右上の小さな丸い地図（G1）。自分を中心に、まわり 80m を、向いている方向を上にして出す。
    /// 地面の絵は使わず、印（目的地・灯台・町の人・近くの敵）だけを点で描く（軽くするため）。M で大きさを切り替える。
    /// </summary>
    [NoAutoStaticsCleanup]
    public sealed class MiniMap : MonoBehaviour
    {
        public const float Range = 80f;
        private const float Size = 170f;

        private readonly System.Collections.Generic.List<NavMarker> markers = new System.Collections.Generic.List<NavMarker>(4);
        private float nextCollectAt;
        private Texture2D white;
        private bool big;

        /// <summary>地図に出す点の数（試験用）。</summary>
        public int DotCount { get; private set; }


        private void Update()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.mKey.wasPressedThisFrame)
            {
                big = !big;
            }
            if (Time.unscaledTime < nextCollectAt)
            {
                return;
            }
            nextCollectAt = Time.unscaledTime + 0.25f;
            PlayerController p = PlayerController.Main;
            if (p != null)
            {
                NavTargets.Collect(p.transform.position, markers);
            }
            int n = markers.Count + TownFolk.Instances.Count;
            foreach (EnemyBrain e in EnemyBrain.Active)
            {
                if (e != null && !e.IsDead) n++;
            }
            DotCount = n;
        }

        private void OnGUI()
        {
            PlayerController player = PlayerController.Controlled != null ? PlayerController.Controlled : PlayerController.Main;
            Camera cam = Camera.main;
            if (MenuState.HideHud || MenuState.Open || player == null || cam == null || Event.current.type != EventType.Repaint)
            {
                return;
            }
            if (white == null)
            {
                white = Texture2D.whiteTexture;
            }
            float size = big ? Size * 1.6f : Size;
            var area = new Rect(Screen.width - size - 20f, 20f, size, size);
            // 空の色の枠と、うすい雲の色の線（空・風の見た目）
            bool art = UiArt.Get("panel_frame") != null;
            if (!art)
            {
                GUI.color = new Color(0.85f, 0.95f, 1f, 0.75f);
                GUI.DrawTexture(new Rect(area.x - 2f, area.y - 2f, size + 4f, size + 4f), white);
            }
            GUI.color = new Color(0.08f, 0.16f, 0.3f, 0.7f);
            GUI.DrawTexture(area, white);
            if (art)
            {
                // 毛並みの枠（地図の上にかぶせる）
                UiArt.DrawSliced(new Rect(area.x - 14f, area.y - 14f, size + 28f, size + 28f), "panel_frame", Color.white, 0.4f);
            }
            GUI.color = new Color(1f, 1f, 1f, 0.5f);
            GUI.DrawTexture(new Rect(area.center.x - 0.5f, area.y, 1f, size), white);
            GUI.DrawTexture(new Rect(area.x, area.center.y - 0.5f, size, 1f), white);

            Vector3 origin = player.transform.position;
            Vector3 fwd = cam.transform.forward;
            fwd.y = 0f;
            fwd = fwd.sqrMagnitude > 0.001f ? fwd.normalized : Vector3.forward;
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            int dots = 0;

            foreach (NavMarker m in markers)
            {
                if (m.Kind == NavKind.Updraft)
                {
                    Vector3 dd = m.Position - origin;
                    dd.y = 0f;
                    if (dd.sqrMagnitude > 80f * 80f)
                    {
                        continue;   // 上昇気流は、近く（80m 以内）だけ出す
                    }
                    dots += Dot(area, origin, fwd, right, m.Position, new Color(0.45f, 0.85f, 1f), 9f);
                    continue;
                }
                dots += Dot(area, origin, fwd, right, m.Position, m.Kind == NavKind.Objective ? new Color(1f, 0.82f, 0.25f) : m.Kind == NavKind.Lighthouse ? new Color(1f, 0.95f, 0.55f) : Color.white, 9f);
            }
            foreach (TownFolk f in TownFolk.Instances)
            {
                dots += Dot(area, origin, fwd, right, f.transform.position, new Color(0.5f, 0.9f, 0.6f), 6f);
            }
            foreach (EnemyBrain e in EnemyBrain.Active)
            {
                if (e != null && !e.IsDead)
                {
                    dots += Dot(area, origin, fwd, right, e.transform.position, new Color(0.95f, 0.3f, 0.3f), 6f);
                }
            }
            // 自分（中心）
            GUI.color = new Color(0.4f, 0.8f, 1f);
            GUI.DrawTexture(new Rect(area.center.x - 5f, area.center.y - 5f, 10f, 10f), white);
            GUI.color = Color.white;
        }

        private int Dot(Rect area, Vector3 origin, Vector3 fwd, Vector3 right, Vector3 world, Color color, float px)
        {
            Vector3 d = world - origin;
            d.y = 0f;
            float x = Vector3.Dot(d, right);
            float y = Vector3.Dot(d, fwd);
            float half = area.width * 0.5f - 6f;
            Vector2 v = new Vector2(x, y) / Range * half;
            if (v.magnitude > half)
            {
                v = v.normalized * half;   // 範囲の外は、縁に寄せる
            }
            GUI.color = color;
            GUI.DrawTexture(new Rect(area.center.x + v.x - px * 0.5f, area.center.y - v.y - px * 0.5f, px, px), white);
            return 1;
        }
    }
}
