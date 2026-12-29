using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SkyCrossing.EditorTools
{
    /// <summary>
    /// 段階0（準備）用の、プロジェクト設定をそろえるエディタ専用の道具。
    /// URP の設定（Pipeline Asset と Renderer）を作って Graphics と全 Quality 段階に割り当て、
    /// 色の扱いを Linear にし、自作用・外部素材用のフォルダを作る。
    /// 何度実行しても、既にあるものは作り直さない（上書きしない）。
    /// </summary>
    public static class SkyCrossingProjectSetup
    {
        private const string SettingsFolder = "Assets/_Project/Settings";
        private const string PipelineAssetPath = SettingsFolder + "/SkyCrossing_URP.asset";
        private const string RendererAssetPath = SettingsFolder + "/SkyCrossing_URP_Renderer.asset";

        private static readonly string[] ProjectFolders =
        {
            "Assets/_Project/Scenes",
            "Assets/_Project/Scripts",
            "Assets/_Project/ScriptableObjects",
            "Assets/_Project/Prefabs",
            "Assets/_Project/Materials",
            "Assets/_Project/Models/Islands",
            "Assets/_Project/UI",
            "Assets/_Project/Audio",
            SettingsFolder,
            "Assets/ThirdParty",
        };

        /// <summary>
        /// メニューから、またはコマンド（-executeMethod）から呼ぶ入口。
        /// </summary>
        [MenuItem("SkyCrossing/Setup/Apply Project Settings")]
        public static void Apply()
        {
            CreateFolders();
            UniversalRenderPipelineAsset pipeline = GetOrCreatePipelineAsset();
            if (pipeline == null)
            {
                Debug.LogError("[SkyCrossingProjectSetup] URP の設定を用意できなかったため、割り当てを中止しました。");
                return;
            }

            AssignPipeline(pipeline);
            PlayerSettings.colorSpace = ColorSpace.Linear;

            AssetDatabase.SaveAssets();
            Debug.Log("[SkyCrossingProjectSetup] 完了：URP の割り当て・Linear・フォルダ作成。");
        }

        private static void CreateFolders()
        {
            foreach (string folder in ProjectFolders)
            {
                if (!AssetDatabase.IsValidFolder(folder))
                {
                    Directory.CreateDirectory(folder);
                }
            }
            AssetDatabase.Refresh();
        }

        private static UniversalRenderPipelineAsset GetOrCreatePipelineAsset()
        {
            var existing = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelineAssetPath);
            if (existing != null)
            {
                return existing;
            }

            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererAssetPath);
            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, RendererAssetPath);
            }

            UniversalRenderPipelineAsset pipeline = UniversalRenderPipelineAsset.Create(renderer);
            AssetDatabase.CreateAsset(pipeline, PipelineAssetPath);
            return pipeline;
        }

        private static void AssignPipeline(RenderPipelineAsset pipeline)
        {
            GraphicsSettings.defaultRenderPipeline = pipeline;

            int current = QualitySettings.GetQualityLevel();
            for (int level = 0; level < QualitySettings.names.Length; level++)
            {
                QualitySettings.SetQualityLevel(level, false);
                QualitySettings.renderPipeline = pipeline;
            }
            QualitySettings.SetQualityLevel(current, false);
        }
    }
}
