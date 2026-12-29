using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace SkyCrossing.EditorTools
{
    /// <summary>
    /// game-3dmodel が作った動き（空渡り（仮）/3Dモデル/動き/）を、動きの表（Character_Prototype.controller）に足す。
    /// 元の FBX は読むだけで、Assets/_Project/Models/Animations/ に写して使う。中の動きの名前は「Armature|ファイル名」。
    /// 足すのは「無い状態だけ」（今の動きは変えない）。動きのファイルが新しくなったら、中身だけ写し直す。
    /// </summary>
    public static class ExtraAnimations
    {
        private const string SourceFolder = "../空渡り（仮）/3Dモデル/動き";
        private const string Folder = "Assets/_Project/Models/Animations";

        private static readonly (string name, bool loop)[] Clips =
        {
            ("Hero_Glide_Loop", true), ("Hero_Glide_Start", false), ("Hero_WindRide_Loop", true),
            ("Hero_Charge_Loop", true), ("Hero_Charge_Release", false), ("Enemy_Bow_Draw", false),
            ("Staff_Idle_Loop", true), ("Pray", false), ("Revive_Ally", false),
            ("Shield_Guard_Loop", true), ("Shield_Bash", false), ("Player_Bow_Shoot", false),
            ("Dodge_Step_F", false), ("Dodge_Roll", false), ("Sword_Combo_A_v2", false),
            ("Sword_Combo_B_v2", false), ("Sword_Combo_C_v2", false), ("Hit_React_Light", false),
        };

        public static int Install(AnimatorController controller)
        {
            Directory.CreateDirectory(Folder + "/Clips");
            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            int added = 0;
            foreach (var (name, loop) in Clips)
            {
                string src = Path.Combine(SourceFolder, name + ".fbx");
                string dst = Folder + "/" + name + ".fbx";
                if (File.Exists(src) && (!File.Exists(dst) || File.GetLastWriteTimeUtc(src) > File.GetLastWriteTimeUtc(dst)))
                {
                    File.Copy(src, dst, true);
                    AssetDatabase.ImportAsset(dst);
                }
                if (!File.Exists(dst))
                {
                    Debug.LogWarning($"[Anim] 動きのファイルが無い：{name}");
                    continue;
                }
                var imp = (ModelImporter)AssetImporter.GetAtPath(dst);
                if (imp.animationType != ModelImporterAnimationType.Generic || imp.avatarSetup != ModelImporterAvatarSetup.NoAvatar || !imp.importAnimation)
                {
                    imp.animationType = ModelImporterAnimationType.Generic;
                    imp.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
                    imp.importAnimation = true;
                    imp.SaveAndReimport();
                }
                AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(dst).OfType<AnimationClip>()
                    .FirstOrDefault(c => c.name == "Armature|" + name || c.name == name)
                    ?? AssetDatabase.LoadAllAssetsAtPath(dst).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
                if (clip == null)
                {
                    Debug.LogWarning($"[Anim] 動きが見つからない：{name}");
                    continue;
                }
                string clipPath = $"{Folder}/Clips/{name}.anim";
                var copy = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
                if (copy == null)
                {
                    copy = Object.Instantiate(clip);
                    AssetDatabase.CreateAsset(copy, clipPath);
                }
                else
                {
                    EditorUtility.CopySerialized(clip, copy);
                }
                copy.name = name;
                AnimationClipSettings s = AnimationUtility.GetAnimationClipSettings(copy);
                s.loopTime = loop;
                AnimationUtility.SetAnimationClipSettings(copy, s);
                EditorUtility.SetDirty(copy);

                AnimatorState state = sm.states.Select(c => c.state).FirstOrDefault(st => st.name == name);
                if (state == null)
                {
                    state = sm.AddState(name);
                    added++;
                }
                state.motion = copy;
                state.writeDefaultValues = true;
                // 転がり（0.6秒）は、回避の0.4秒に合わせて1.5倍速
                state.speed = name == "Dodge_Roll" ? 1.5f : 1f;
            }
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Anim] 動きの表に {added} 個 足した（全部で {sm.states.Length}）");
            return added;
        }
    }
}
