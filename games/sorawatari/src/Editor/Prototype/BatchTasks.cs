using UnityEditor;
using UnityEngine;

namespace SkyCrossing.EditorTools
{
    /// <summary>
    /// 窓を出さない裏の実行（-batchmode）から呼ぶ入り口。
    /// 例：Unity.exe -batchmode -nographics -projectPath … -executeMethod SkyCrossing.EditorTools.BatchTasks.RebuildMain -quit
    /// </summary>
    public static class BatchTasks
    {
        /// <summary>本番の場面にある、案内に関係する物（話す人・灯台・陣地・風の道・依頼）の一覧を記録に出す。</summary>
        public static void DumpNavigation()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(TerrainIslandBuilder.ScenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);
            foreach (var n in Object.FindObjectsByType<SkyCrossing.Dialogue.NpcInteractable>()) Debug.Log($"[Nav] NPC {n.name} {n.transform.position}");
            foreach (var c in Object.FindObjectsByType<SkyCrossing.World.Checkpoint>()) Debug.Log($"[Nav] 灯台 {c.name} {c.transform.position}");
            foreach (var c in Object.FindObjectsByType<SkyCrossing.Enemies.CampController>()) Debug.Log($"[Nav] 陣地 {c.name} {c.transform.position}");
            foreach (var w in Object.FindObjectsByType<SkyCrossing.World.WindCurrent>()) Debug.Log($"[Nav] 風の道 {w.name} active={w.IsActive}");
            foreach (var q in Object.FindObjectsByType<SkyCrossing.Dialogue.QuestLog>()) Debug.Log($"[Nav] 依頼 {q.name}");
            foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()) Debug.Log($"[Nav] 親 {go.name}");
        }

        /// <summary>役職・武器・技の表を作り直し（無い物だけ作る）、本番の場面を組み直す。</summary>
        public static void RebuildMain()
        {
            AssetDatabase.Refresh();
            PartyDataBuilder.Build();
            PropPrefabs.BuildAll();
            AnimeMainBuilder.Build();
            AssetDatabase.SaveAssets();
            Debug.Log("[Batch] 本番の場面の組み直しが終わった");
        }
    }
}
