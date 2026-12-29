using SkyCrossing.Player;
using UnityEngine;

namespace SkyCrossing.World
{
    /// <summary>
    /// その場で動けなくなったときの立て直し（2026-12-28 作者「止まったまま進まないことがないように」）。
    /// 移動キーを押し続けているのに、3秒で0.3mも動かず、
    /// 「前だけが壁」（ふつうに壁へ押しているだけ）ではないとき：
    ///   1回目 → 少し持ち上げて、近くの歩ける所へずらす。
    ///   さらに5秒動けない → 直前の灯台（再開地点）へ戻す。
    /// キーを押していないときは何もしない（立ち止まっているのと区別するため）。
    /// 場面に置かなくても、起動時に自分で1つ作られる。
    /// </summary>
    public sealed class StuckRecovery : MonoBehaviour
    {
        public const float CheckSeconds = 3f;
        public const float MinMove = 0.3f;
        public const float RespawnAfter = 5f;

        public static StuckRecovery Instance { get; private set; }
        public int NudgeCount { get; private set; }
        public int RespawnCount { get; private set; }

        private PlayerController watched;
        private Vector3 startPos;
        private float heldTime;
        private float sinceNudge = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (Instance == null)
            {
                var go = new GameObject("StuckRecovery");
                DontDestroyOnLoad(go);
                go.AddComponent<StuckRecovery>();
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void ResetCounts()
        {
            NudgeCount = 0;
            RespawnCount = 0;
            heldTime = 0f;
            sinceNudge = -1f;
        }

        private void Update()
        {
            PlayerController pc = PlayerController.Main;
            if (pc == null || pc.Input == null || Time.timeScale <= 0f)
            {
                heldTime = 0f;
                return;
            }
            if (pc != watched)
            {
                watched = pc;
                heldTime = 0f;
                sinceNudge = -1f;
            }
            bool holding = pc.Input.Move.sqrMagnitude > 0.25f;
            Vector3 p = pc.transform.position;
            if (!holding)
            {
                heldTime = 0f;
                sinceNudge = -1f;
                return;
            }
            if (heldTime <= 0f)
            {
                startPos = p;
            }
            heldTime += Time.deltaTime;
            if (sinceNudge >= 0f)
            {
                sinceNudge += Time.deltaTime;
            }
            Vector3 moved = p - startPos;
            moved.y = 0f;
            if (moved.magnitude >= MinMove)
            {
                // 動けている
                heldTime = 0f;
                sinceNudge = -1f;
                return;
            }
            if (sinceNudge >= RespawnAfter)
            {
                RespawnCount++;
                Debug.LogWarning("[Stuck] 動けないので、直前の灯台へ戻します");
                if (RespawnService.Instance != null) RespawnService.Instance.Respawn(false);
                heldTime = 0f;
                sinceNudge = -1f;
                return;
            }
            if (heldTime >= CheckSeconds && sinceNudge < 0f && !OnlyFrontWall(pc))
            {
                Nudge(pc);
                heldTime = 0f;
                sinceNudge = 0f;
            }
        }

        /// <summary>前にだけ壁がある（左右は空いている）＝ふつうに壁へ押しているだけ。</summary>
        private static bool OnlyFrontWall(PlayerController pc)
        {
            Transform t = pc.transform;
            Vector3 c = t.position + Vector3.up * 0.9f;
            bool front = Blocked(c, t.forward);
            bool left = Blocked(c, -t.right);
            bool right = Blocked(c, t.right);
            return front && !(left && right);
        }

        private static bool Blocked(Vector3 from, Vector3 dir)
        {
            return Physics.SphereCast(from, 0.25f, dir, out _, 0.7f, ~0, QueryTriggerInteraction.Ignore);
        }

        private void Nudge(PlayerController pc)
        {
            NudgeCount++;
            Transform t = pc.transform;
            Vector3 best = t.position + Vector3.up * 0.5f;
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f * Mathf.Deg2Rad;
                Vector3 probe = t.position + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 1.6f + Vector3.up * 3f;
                if (Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 6f, ~0, QueryTriggerInteraction.Ignore)
                    && hit.normal.y > 0.7f
                    && !Physics.CheckCapsule(hit.point + Vector3.up * 0.4f, hit.point + Vector3.up * 1.5f, 0.3f, ~0, QueryTriggerInteraction.Ignore))
                {
                    best = hit.point + Vector3.up * 0.1f;
                    break;
                }
            }
            Debug.LogWarning("[Stuck] 動けないので、近くの歩ける所へずらしました");
            var body = pc.GetComponent<CharacterController>();
            if (body != null) body.enabled = false;
            t.position = best;
            if (body != null) body.enabled = true;
        }
    }
}
