using System.Collections;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SkyCrossing.Core
{
    /// <summary>
    /// 手ごたえの演出：当てた瞬間に、ほんの少し時間を止める（ヒットストップ）／画面をゆらす。
    /// </summary>
    [NoAutoStaticsCleanup] // Instance は Awake で毎回入れ直す
    public sealed class GameFeel : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] private float stopTimeScale = 0.05f;

        private float shakeAmount;
        private float shakeUntil;
        private float shakeDuration = 0.2f;
        private Coroutine stopRoutine;

        public static GameFeel Instance { get; private set; }

        /// <summary>カメラに足す、ゆれの量。</summary>
        public static Vector3 ShakeOffset
        {
            get
            {
                if (Instance == null || Time.unscaledTime >= Instance.shakeUntil)
                {
                    return Vector3.zero;
                }
                float t = (Instance.shakeUntil - Time.unscaledTime) / Instance.shakeDuration;
                return Random.insideUnitSphere * Instance.shakeAmount * t;
            }
        }

        private float kickAmount;
        private float kickStart = -10f;
        private float kickDuration = 0.3f;

        /// <summary>カメラの視野に足す量（度）。回避や必殺技で、ぐっと広がって戻る。</summary>
        public static float FovOffset
        {
            get
            {
                if (Instance == null)
                {
                    return 0f;
                }
                float t = (Time.unscaledTime - Instance.kickStart) / Instance.kickDuration;
                return t >= 1f ? 0f : Instance.kickAmount * (1f - t) * (1f - t);
            }
        }

        /// <summary>視野をいったん広げて（または狭めて）戻す。</summary>
        public static void FovKick(float degrees, float seconds)
        {
            if (Instance == null)
            {
                return;
            }
            Instance.kickAmount = degrees;
            Instance.kickDuration = Mathf.Max(0.05f, seconds);
            Instance.kickStart = Time.unscaledTime;
        }

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                SkyCrossing.UI.MenuState.SetHitStopScale(1f);
            }
        }

        /// <summary>ほんの少し時間を止める（秒は実時間）。</summary>
        public static void HitStop(float seconds)
        {
            if (Instance == null || seconds <= 0f)
            {
                return;
            }
            if (Instance.stopRoutine != null)
            {
                Instance.StopCoroutine(Instance.stopRoutine);
            }
            Instance.stopRoutine = Instance.StartCoroutine(Instance.StopFor(seconds));
        }

        /// <summary>画面をゆらす。</summary>
        public static void Shake(float amount, float seconds)
        {
            if (Instance == null)
            {
                return;
            }
            amount *= GameSettings.ShakeScale;   // 設定「画面のゆれ」
            if (amount <= 0f)
            {
                return;
            }
            if (Time.unscaledTime >= Instance.shakeUntil || amount > Instance.shakeAmount)
            {
                Instance.shakeAmount = amount;
                Instance.shakeDuration = Mathf.Max(0.01f, seconds);
                Instance.shakeUntil = Time.unscaledTime + seconds;
            }
        }

        private IEnumerator StopFor(float seconds)
        {
            SkyCrossing.UI.MenuState.SetHitStopScale(stopTimeScale);   // 時間の速さは MenuState が1か所で決める
            yield return new WaitForSecondsRealtime(seconds);
            SkyCrossing.UI.MenuState.SetHitStopScale(1f);
            stopRoutine = null;
        }
    }
}
