using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SkyCrossing.Core
{
    /// <summary>
    /// 起動のときに「-scene 場面の名前」を付けると、その場面から始める（例：-scene StartIsland_Terrain）。
    /// 付けなければ、いつもの最初の場面のまま。
    /// </summary>
    public static class SceneArgLoader
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void LoadFromArgs()
        {
            if (Application.isEditor)
            {
                return;
            }
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "-scene", StringComparison.OrdinalIgnoreCase))
                {
                    string name = args[i + 1];
                    if (SceneManager.GetActiveScene().name != name && Application.CanStreamedLevelBeLoaded(name))
                    {
                        SceneManager.LoadScene(name);
                    }
                    return;
                }
            }
        }
    }
}
