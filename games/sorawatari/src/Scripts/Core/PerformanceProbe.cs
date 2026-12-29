using System;
using System.Collections;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SkyCrossing.Core
{
    /// <summary>
    /// 動作の確認用。
    /// ・Esc でマウスを解放、クリックで戻す。
    /// ・起動のときに「-smoketest」を付けると、自動で FPS を測り、遠くの島へ移って測り、
    ///   エラーの数と一緒に「-smokeReport 保存先」へ書き出して終わる（完了条件 4・5・6 の確認）。
    /// </summary>
    public sealed class PerformanceProbe : MonoBehaviour
    {
        [SerializeField] private Transform player;
        [SerializeField] private Vector3 farTestPosition = new Vector3(600f, 150f, 3880f);

        private int errorCount;
        private int warningCount;
        private readonly StringBuilder firstErrors = new StringBuilder();

        [SerializeField] private string farLabel = "4km先の島の近く";

        public void Configure(Transform newPlayer, Vector3 farPosition, string newFarLabel = "4km先の島の近く")
        {
            player = newPlayer;
            farTestPosition = farPosition;
            farLabel = newFarLabel;
        }

        private void Awake()
        {
            Application.logMessageReceived += OnLog;
        }

        private void OnDestroy()
        {
            Application.logMessageReceived -= OnLog;
        }

        private void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                errorCount++;
                if (errorCount <= 10)
                {
                    firstErrors.AppendLine($"[{type}] {condition}");
                }
            }
            else if (type == LogType.Warning)
            {
                warningCount++;
            }
        }

        private void Start()
        {
            if (HasArg("-smoketest"))
            {
                StartCoroutine(SmokeTest());
            }
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;
            // Esc はポーズ画面（PauseScreen）が受け持つ。ここでは、クリックで操作に戻すだけ
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked && !Application.isBatchMode && !UI.MenuState.Open)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private static bool HasArg(string name)
        {
            foreach (string a in Environment.GetCommandLineArgs())
            {
                if (string.Equals(a, name, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static string ArgValue(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                {
                    return args[i + 1];
                }
            }
            return null;
        }

        /// <summary>「-smokeShot フォルダ」があれば、画面を画像に保存する。</summary>
        private static IEnumerator Shot(string name)
        {
            string folder = ArgValue("-smokeShot");
            if (string.IsNullOrEmpty(folder))
            {
                yield break;
            }
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"smoke_{name}.png"));
            yield return null;
            yield return null;
        }

        private IEnumerator Measure(float seconds, Action<float, float, float> done)
        {
            int frames = 0;
            float worst = 0f;
            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < seconds)
            {
                yield return null;
                frames++;
                worst = Mathf.Max(worst, Time.unscaledDeltaTime);
            }
            float elapsed = Time.realtimeSinceStartup - start;
            done(frames / elapsed, worst * 1000f, elapsed);
        }

        /// <summary>120 FPS の上限で測る：平均、遅いほうから1%の平均、10ms をこえたフレームの数、1フレームあたりのメモリの確保。</summary>
        private IEnumerator MeasureCapped(float seconds, StringBuilder report, string label)
        {
            var times = new System.Collections.Generic.List<float>(4096);
            using var gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            long gcTotal = 0;
            int gcFrames = 0;
            int gcRuns = GC.CollectionCount(0);
            long heapStart = GC.GetTotalMemory(false);
            long heapGrow = 0;
            long heapPrev = heapStart;
            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < seconds)
            {
                yield return null;
                times.Add(Time.unscaledDeltaTime * 1000f);
                long heap = GC.GetTotalMemory(false);
                if (heap > heapPrev)
                {
                    heapGrow += heap - heapPrev;
                }
                heapPrev = heap;
                if (gc.Valid)
                {
                    gcTotal += gc.LastValue;
                    gcFrames++;
                }
            }
            float elapsed = Time.realtimeSinceStartup - start;
            times.Sort();
            int n = times.Count;
            int low = Mathf.Max(1, n / 100);
            float lowAvg = 0f;
            for (int i = n - low; i < n; i++)
            {
                lowAvg += times[i];
            }
            lowAvg /= low;
            int over = times.FindAll(t => t > 10f).Count;
            gcRuns = GC.CollectionCount(0) - gcRuns;
            string gcText = gcFrames > 0 ? $"{gcTotal / (float)gcFrames:0} バイト／フレーム" : $"約 {heapGrow / (float)n:0} バイト／フレーム・掃除 {gcRuns} 回";
            report.AppendLine($"{label}（上限120）：平均 {n / elapsed:0.0} FPS / 遅い1%の平均 {1000f / lowAvg:0.0} FPS（{lowAvg:0.0} ms） / いちばん遅い {times[n - 1]:0.0} ms / 10msをこえたフレーム {over}/{n} / メモリの確保 {gcText}");
        }

        private IEnumerator SmokeTest()
        {
            var report = new StringBuilder();
            report.AppendLine($"SkyCrossing 自動確認 {DateTime.Now:yyyy-MM-dd HH:mm:ss} / 場面 {UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}");
            report.AppendLine($"画面 {Screen.width}x{Screen.height} / {SystemInfo.graphicsDeviceName} / {SystemInfo.processorType}");

            yield return new WaitForSecondsRealtime(3f);
            yield return Shot("start");
            var orbit = FindAnyObjectByType<Player.OrbitCamera>();
            if (orbit != null && player != null)
            {
                orbit.LookTowards(farTestPosition - player.position, 2f);
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Shot("start_look_4km");
                orbit.LookTowards(player.forward, 15f);
            }
            // まず 120 の上限のまま測り、次に上限を外して、どこまで余裕があるかを測る
            yield return MeasureCapped(10f, report, "始まりの島");
            Application.targetFrameRate = -1;
            float avgStart = 0f;
            float worstStart = 0f;
            yield return Measure(5f, (avg, worst, t) => { avgStart = avg; worstStart = worst; });
            report.AppendLine($"始まりの島（上限なし）：平均 {avgStart:0.0} FPS / いちばん遅いフレーム {worstStart:0.0} ms");
            Application.targetFrameRate = FrameRateSettings.TargetFps;

            float avgFar = 0f;
            float worstFar = 0f;
            if (player != null)
            {
                var pc = player.GetComponent<Player.PlayerController>();
                if (pc != null)
                {
                    pc.Teleport(farTestPosition, Quaternion.identity);
                    pc.SetDebugFly(true);
                    if (orbit != null)
                    {
                        orbit.LookTowards(Vector3.forward, 5f);
                    }
                }
                yield return new WaitForSecondsRealtime(2f);
                yield return MeasureCapped(5f, report, farLabel);
                Application.targetFrameRate = -1;
                yield return Measure(5f, (avg, worst, t) => { avgFar = avg; worstFar = worst; });
                Application.targetFrameRate = FrameRateSettings.TargetFps;
                yield return Shot("far4km");
                report.AppendLine($"{farLabel}（上限なし）：平均 {avgFar:0.0} FPS / いちばん遅いフレーム {worstFar:0.0} ms / 位置 {player.position}");
            }

            report.AppendLine($"エラー {errorCount} 件 / 注意 {warningCount} 件");
            if (firstErrors.Length > 0)
            {
                report.AppendLine("最初のエラー：");
                report.Append(firstErrors);
            }

            string text = report.ToString();
            Debug.Log("[SkyCrossing] " + text);
            string path = ArgValue("-smokeReport");
            if (!string.IsNullOrEmpty(path))
            {
                try
                {
                    File.WriteAllText(path, text, Encoding.UTF8);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("報告を書き出せませんでした：" + e.Message);
                }
            }
            Application.Quit(errorCount == 0 ? 0 : 1);
        }
    }
}
