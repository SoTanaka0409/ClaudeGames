using SkyCrossing.Combat;
using SkyCrossing.Data;
using SkyCrossing.Dialogue;
using SkyCrossing.Player;
using SkyCrossing.World;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SkyCrossing.UI
{
    /// <summary>
    /// 光の道案内（A-3）：G キーを押したときだけ、足もとから目的地へ向かって、小さな光の粒が最大12個、流れる。
    /// いつも出すと景色のじゃまになるため、押したときだけ（改善案 2-2 の4・作者の決定）。
    /// 粒は最初に12個だけ作って使い回す（作って捨てない）。出している間だけ、粒ごとに地面の高さを調べる。
    /// </summary>
    [NoAutoStaticsCleanup]
    public sealed class GuideTrail : MonoBehaviour
    {
        public const int MaxDots = 12;
        public const float Spacing = 3f;
        public const float ShowSeconds = 8f;

        /// <summary>G を押したが、案内する場所が無かったとき。</summary>
        public static event System.Action NoTarget;

        private Transform[] dots;
        private MeshRenderer[] renderers;
        private MaterialPropertyBlock block;
        private float showUntil = -1f;
        private int visible;

        /// <summary>光の道案内を出している最中か。</summary>
        public bool IsShowing => Time.time < showUntil;

        /// <summary>いま見えている粒の数（試験用）。</summary>
        public int VisibleDots => IsShowing ? visible : 0;

        /// <summary>光の道案内を出す（G キー）／試験から呼べる。</summary>
        public void Show()
        {
            showUntil = Time.time + ShowSeconds;
            EnsureDots();
        }

        public void Hide()
        {
            showUntil = -1f;
            if (dots != null)
            {
                foreach (Transform t in dots)
                {
                    t.gameObject.SetActive(false);
                }
            }
            visible = 0;
        }

        private void EnsureDots()
        {
            if (dots != null)
            {
                return;
            }
            dots = new Transform[MaxDots];
            renderers = new MeshRenderer[MaxDots];
            block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", new Color(1f, 0.86f, 0.4f));
            var root = new GameObject("GuideTrailDots");
            root.transform.SetParent(transform, false);
            for (int i = 0; i < MaxDots; i++)
            {
                GameObject feather = Resources.Load<GameObject>("Props/FeatherMarker");   // 風の羽（game-3dmodel）。無ければ球
                GameObject dot;
                MeshRenderer r;
                if (feather != null)
                {
                    dot = Instantiate(feather);
                    dot.name = "GuideDot";
                    dot.transform.SetParent(root.transform, false);
                    r = dot.GetComponentInChildren<MeshRenderer>();
                }
                else
                {
                    dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    dot.name = "GuideDot";
                    Destroy(dot.GetComponent<Collider>());
                    dot.transform.SetParent(root.transform, false);
                    FxMaterial.Apply(dot);
                    r = dot.GetComponent<MeshRenderer>();
                    r.SetPropertyBlock(block);
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                dot.SetActive(false);
                dots[i] = dot.transform;
                renderers[i] = r;
            }
        }

        private bool KeyPressed()
        {
            Keyboard kb = Keyboard.current;
            PlayerController player = PlayerController.Controlled;
            return kb != null && kb.gKey.wasPressedThisFrame && !MenuState.Open && player != null && player.Input != null && !player.Input.IsVirtual
                && !(DialogueRunner.Instance != null && DialogueRunner.Instance.IsOpen);
        }

        private void Update()
        {
            if (KeyPressed())
            {
                if (IsShowing)
                {
                    Hide();
                }
                else if (PlayerController.Main != null && NavTargets.TryGetObjective(PlayerController.Main.transform.position, out _))
                {
                    Show();
                }
                else
                {
                    NoTarget?.Invoke();
                }
            }
            if (!IsShowing)
            {
                if (visible > 0)
                {
                    Hide();
                }
                return;
            }
            PlayerController player = PlayerController.Main;
            if (player == null || !NavTargets.TryGetObjective(player.transform.position, out NavMarker target))
            {
                Hide();
                return;
            }
            Place(player.transform.position, target.Position);
        }

        /// <summary>from から to へ、3m おきに最大12個の粒を並べる（時間でゆっくり前へ流れる）。</summary>
        private void Place(Vector3 from, Vector3 to)
        {
            Vector3 flat = new Vector3(to.x - from.x, 0f, to.z - from.z);
            float total = flat.magnitude;
            if (total < Spacing)
            {
                for (int i = 0; i < MaxDots; i++)
                {
                    dots[i].gameObject.SetActive(false);
                }
                visible = 0;
                return;
            }
            Vector3 dir = flat / total;
            float phase = Mathf.Repeat(Time.time * 2.5f, Spacing);
            float pulse = 0.8f + 0.2f * Mathf.Sin(Time.time * 6f);
            visible = 0;
            for (int i = 0; i < MaxDots; i++)
            {
                float d = 2f + i * Spacing + phase;
                if (d > total - 1.5f)
                {
                    dots[i].gameObject.SetActive(false);
                    continue;
                }
                Vector3 p = from + dir * d;
                // 地面の上を這わせる。足場の無い所（島と島のあいだ）は、出発と目的地を結ぶ線の高さ
                float lineY = Mathf.Lerp(from.y, to.y, d / total);
                if (Physics.Raycast(new Vector3(p.x, Mathf.Max(from.y, lineY) + 6f, p.z), Vector3.down, out RaycastHit hit, 40f, ~(1 << GameData.CharacterLayer), QueryTriggerInteraction.Ignore))
                {
                    p.y = hit.point.y + 0.5f;
                }
                else
                {
                    p.y = lineY + 0.5f;
                }
                dots[i].position = p;
                dots[i].rotation = Quaternion.Euler(0f, Time.time * 90f + i * 40f, 0f);
                // 先へいくほど小さく（遠くを指す矢のように見える）。出入りでふくらみ・縮みもする
                float fade = Mathf.Clamp01(1f - i / (float)MaxDots * 0.6f) * Mathf.Clamp01(d / 4f);
                dots[i].localScale = Vector3.one * 0.5f * fade * pulse;
                dots[i].gameObject.SetActive(true);
                visible++;
            }
        }
    }
}
