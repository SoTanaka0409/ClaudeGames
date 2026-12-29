using SkyCrossing.Data;
using UnityEngine;

namespace SkyCrossing.Party
{
    /// <summary>
    /// 役職に合わせて、マント（Char_cape）と服（Char_teal）の色を替える（2026-12-28：遠くからでも見分けられるように）。
    /// 役職の表の outfitCape／outfitCloth が「とうめい（a=0）」なら、模型のもとの色のまま。
    /// 模型そのものの作り分け（形・装備）は game-3dmodel が行う。それまでの、すぐ効く直し。
    /// </summary>
    [RequireComponent(typeof(BuildApplier))]
    public sealed class JobOutfit : MonoBehaviour
    {
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private BuildApplier build;
        private MaterialPropertyBlock block;

        public Color CapeColor { get; private set; }
        public Color ClothColor { get; private set; }

        public void Refresh()
        {
            if (build == null) build = GetComponent<BuildApplier>();
            if (block == null) block = new MaterialPropertyBlock();
            JobDefinition job = build != null ? build.Job : null;
            Transform visual = transform.Find("Visual");
            if (visual == null)
            {
                return;
            }
            Color cape = job != null ? job.outfitCape : Color.clear;
            Color cloth = job != null ? job.outfitCloth : Color.clear;
            CapeColor = cape;
            ClothColor = cloth;
            foreach (Renderer r in visual.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null)
                    {
                        continue;
                    }
                    string n = mats[i].name;
                    Color want = n.StartsWith("Char_cape") ? cape : n.StartsWith("Char_teal") ? cloth : Color.clear;
                    if (!n.StartsWith("Char_cape") && !n.StartsWith("Char_teal"))
                    {
                        continue;
                    }
                    r.GetPropertyBlock(block, i);
                    if (want.a > 0f)
                    {
                        block.SetColor(BaseColor, want);
                    }
                    else if (mats[i].HasProperty(BaseColor))
                    {
                        block.SetColor(BaseColor, mats[i].GetColor(BaseColor));
                    }
                    r.SetPropertyBlock(block, i);
                }
            }
        }
    }
}
