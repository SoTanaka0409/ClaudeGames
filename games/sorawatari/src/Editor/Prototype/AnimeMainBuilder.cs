using SkyCrossing.Player;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SkyCrossing.EditorTools
{
    /// <summary>
    /// 本番の場面（StartIsland_Terrain）を、画風 第6版（アニメ調）で作る。
    /// 元にするのは写実の場面（StartIsland_Terrain_Realistic。最初の1回は、今の本番の場面を写して残す）。
    /// ・見本1：空・光・影・色・輪郭線・地形の質感
    /// ・見本2：滑らかな木・草花・岩（当たりも同じ形）
    /// ・主人公：game-3dmodel の案（男の子 v3・アニメ調の顔）を骨つきで書き出した模型に替える。骨の名前と親子が今の主人公と同じなので、今の動きがそのまま使える。
    /// 体の当たり（円柱形の体）と剣の範囲は変えない。女の子版は、選ぶ画面（R5）で入れる。
    /// </summary>
    public static class AnimeMainBuilder
    {
        private const string Folder = "Assets/_Project/Terrain/StartIsland_Anime";
        // 軽量版（三角形 3.5万以下・尻尾5本と耳4本の骨つき、骨 74本。game-3dmodel 2026-12-28）。前の版（_Anime_Rigged）も残す。
        public const string BoyPath = PrototypeSceneBuilder.CharactersFolder + "/Hero_Beast_v3_Anime_Light.fbx";
        // 女の子 v3（丸い耳・高いひとつ結び・長いすそ。game-3dmodel 2026-12-28）。v2 の FBX も残す。
        public const string GirlPath = PrototypeSceneBuilder.CharactersFolder + "/Hero_Beast_Girl_v3_Anime_Light.fbx";

        [MenuItem("SkyCrossing/Terrain/Build Start Island (Anime, main)")]
        public static void Build()
        {
            SetupImporter(BoyPath);
            SetupImporter(GirlPath);

            Scene scene = AnimeLookSampleBuilder.ApplyLook(Folder, out int rendererIndex);
            Terrain terrain = Object.FindFirstObjectByType<Terrain>();
            AnimeLookSample2Builder.ApplyNature(Folder, terrain, out int trees, out int details, out int rocks);

            // ---- 遠景の島を、なめらかな第2版に替える（無ければそのまま） ----
            foreach (string far in new[] { "FarIsland_1", "FarIsland_2" })
            {
                GameObject oldFar = GameObject.Find(far + "_v1");
                if (oldFar == null || AssetDatabase.LoadAssetAtPath<GameObject>(PrototypeSceneBuilder.IslandsFolder + "/" + far + "_v2.fbx") == null) continue;
                Vector3 farPos = oldFar.transform.position;
                Transform farParent = oldFar.transform.parent;
                Object.DestroyImmediate(oldFar);
                PrototypeSceneBuilder.FarIsland(far, farPos, farParent);
            }

            // ---- 主人公の見た目を替える（動き・当たりはそのまま） ----
            PlayerController pc = Object.FindFirstObjectByType<PlayerController>();
            Transform old = pc.transform.Find("Visual");
            var controller = (AnimatorController)old.GetComponent<Animator>().runtimeAnimatorController;
            Object.DestroyImmediate(old.gameObject);
            GameObject visual = PrototypeSceneBuilder.Character(BoyPath, controller, pc.transform, "Visual");
            AnimeLookSample2Builder.ApplyToonMaterials(visual.GetComponentsInChildren<Renderer>(), Folder);
            pc.GetComponent<CharacterAnimator>().Configure(visual.GetComponent<Animator>());
            PrototypeSceneBuilder.AttachProp(visual, "hand_r", PrototypeSceneBuilder.CharactersFolder + "/Prop_HeroSword_v1.fbx", new Color(0.85f, 0.9f, 1f));

            // ---- 役職・装備（設計図 第9版 P2） ----
            visual.AddComponent<SpringBones>();
            PartySceneSetup.SetupParty(pc, Folder);

            AnimeLookSampleBuilder.SaveSample(scene, TerrainIslandBuilder.ScenePath);
            Debug.Log($"[AnimeMain] 本番の場面を保存：{TerrainIslandBuilder.ScenePath}（元：{TerrainIslandBuilder.RealisticScenePath}）/ 描き方 {rendererIndex} / 木 {trees} 種 / 草花 {details} / 岩 {rocks} / 主人公 {BoyPath}");
        }

        /// <summary>今の主人公（Hero_v1）と同じ読み込み方（骨の名前で動きを当てる方式）にする。</summary>
        internal static void SetupImporter(string path)
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(path);
            if (imp == null) return;
            if (imp.animationType == ModelImporterAnimationType.Generic && imp.avatarSetup == ModelImporterAvatarSetup.NoAvatar && !imp.importAnimation
                && imp.importNormals == ModelImporterNormals.Import) return;
            // 顔の影のために整えた面の向き（法線）を、そのまま読み込む
            imp.importNormals = ModelImporterNormals.Import;
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            imp.importAnimation = false;
            imp.SaveAndReimport();
        }
    }
}
