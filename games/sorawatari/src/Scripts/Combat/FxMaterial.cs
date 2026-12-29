using UnityEngine;

namespace SkyCrossing.Combat
{
    /// <summary>
    /// 実行中に作る形（技の光・弾・杖・足もとの輪）に使う材質。
    /// 書き出した版では、その場で作った形の標準の材質が描けない（紫色になる）ため、Resources に置いた材質を使う。
    /// </summary>
    public static class FxMaterial
    {
        private static Material unlit;

        public static Material Unlit => unlit != null ? unlit : (unlit = Resources.Load<Material>("FxUnlit"));

        /// <summary>形の材質を、この材質に替える（色は MaterialPropertyBlock の _BaseColor で付ける）。</summary>
        public static void Apply(GameObject go)
        {
            if (Unlit == null)
            {
                return;
            }
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterial = Unlit;
            }
        }
    }
}
