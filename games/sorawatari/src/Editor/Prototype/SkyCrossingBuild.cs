using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SkyCrossing.EditorTools
{
    /// <summary>
    /// Windows 版を書き出す（Mono 方式）。出力：プロジェクト直下の Builds/Windows/SkyCrossing.exe（GitHub に載せない）。
    /// </summary>
    public static class SkyCrossingBuild
    {
        public const string DefaultOutputPath = "Builds/Windows/SkyCrossing.exe";

        /// <summary>書き出し先。「-buildOut パス」で変えられる（作者が遊んでいる版を上書きしないため）。</summary>
        public static string OutputPath
        {
            get
            {
                string[] args = System.Environment.GetCommandLineArgs();
                for (int i = 0; i < args.Length - 1; i++)
                {
                    if (args[i] == "-buildOut")
                    {
                        return args[i + 1];
                    }
                }
                return DefaultOutputPath;
            }
        }

        [MenuItem("SkyCrossing/Prototype/Build Windows (Mono)")]
        public static void BuildWindows()
        {
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.productName = "空渡り（仮）試作";
            PlayerSettings.companyName = "SkyCrossingPrototype";
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;

            if (!File.Exists(PrototypeSceneBuilder.ScenePath))
            {
                PrototypeSceneBuilder.Build();
            }

            string output = OutputPath;
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var options = new BuildPlayerOptions
            {
                // 最初に開くのは始まりの島（タイトル画面がある）。試作の島は「-scene Prototype」で開く
                scenes = new[] { TerrainIslandBuilder.ScenePath, PrototypeSceneBuilder.ScenePath, AnimeLookSampleBuilder.ScenePath, AnimeLookSample2Builder.ScenePath }.Where(File.Exists).ToArray(),
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary s = report.summary;
            Debug.Log($"[Build] 結果 {s.result} / 大きさ {s.totalSize / (1024f * 1024f):0.0} MB / エラー {s.totalErrors} / 注意 {s.totalWarnings} / {Path.GetFullPath(output)}");
            if (Application.isBatchMode && s.result != BuildResult.Succeeded)
            {
                EditorApplication.Exit(1);
            }
        }
    }
}
