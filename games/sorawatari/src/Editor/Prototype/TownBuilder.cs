using System.Collections.Generic;
using System.IO;
using System.Linq;
using SkyCrossing.Dialogue;
using SkyCrossing.Party;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace SkyCrossing.EditorTools
{
    /// <summary>
    /// 町（G1）：game-3dmodel の家・小物・町の人の模型を、RPG の町並み（広場・大通り・柵・街灯）に並べる。
    /// 家は軽い形（LOD）つき、当たりは模型の _Col（箱の組み合わせ）を使う。同じ模型は同じ材質を使い回す。
    /// </summary>
    internal static class TownBuilder
    {
        private const string ModelFolder = "Assets/_Project/Models/Town";
        private const string MotionSource = "<動きのFBXを置いたフォルダ>"; // 公開版では場所を伏せています

        private static readonly Dictionary<string, string> MaterialHex = new Dictionary<string, string>
        {
            { "wall", "F2E7CC" }, { "wood", "8A5A3C" }, { "roof", "4C8DB8" }, { "stone", "A7ABB6" }, { "glass", "9ED9EA" },
            { "brass", "C99B46" }, { "cloth", "E0734B" }, { "light", "FFE79A" }, { "iron", "5E6673" },
        };

        // 陣地・嵐の島・目印（game-3dmodel 2026-12-28 の色の表）。町と同じ名前の材質は、町のほうの色を使い回す
        private static readonly Dictionary<string, string> ExtraHex = new Dictionary<string, string>
        {
            { "canvas", "B9A684" }, { "patch", "7D5A4A" }, { "rope", "8E7A55" }, { "flag", "C8432B" }, { "ember", "FFD35A" }, { "fire", "FF8A2A" },
            { "stormgrass", "4F7355" }, { "pave", "8B91A6" }, { "pave2", "70768C" }, { "rock", "50546A" }, { "deeprock", "34364A" }, { "feather", "4C8DB8" },
        };
        private static bool IsUnlit(string key) => key == "light" || key == "fire" || key == "ember";

        private static Material Mat(string key, string roofHex)
        {
            string hex = key == "roof" && roofHex != null ? roofHex : (MaterialHex.TryGetValue(key, out string h) ? h : (ExtraHex.TryGetValue(key, out string h2) ? h2 : "CCCCCC"));
            ColorUtility.TryParseHtmlString("#" + hex, out Color c);
            Material made = IsUnlit(key) ? PrototypeSceneBuilder.Unlit("Town_" + key, c) : PrototypeSceneBuilder.Lit("Town_" + key + (key == "roof" && roofHex != null ? "_" + roofHex : ""), c);
            if (key == "flag" && made != null)
            {
                made.SetFloat("_Cull", 0f);   // 旗の布は1枚の面なので、裏からも見えるように
                EditorUtility.SetDirty(made);
            }
            return made;
        }

        /// <summary>模型を1つ置く。_Col を当たりに、_LOD0/_LOD1 を距離で切り替え。</summary>
        internal static GameObject Place(string file, Vector3 pos, Quaternion rot, Transform parent, string roofHex = null, string folder = null, float switchDistance = 55f)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>((folder ?? ModelFolder) + "/" + file + ".fbx");
            if (prefab == null)
            {
                Debug.LogWarning("[Town] 模型が無い：" + file);
                return null;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = file.Replace("_v1", "");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            // 取り込みで自動で付いた LODGroup は外す。距離の切り替えは DistanceDetail 1つにそろえる
            // （二重だと、お互いに消し合って、ある距離帯で何も描かれなくなる。2026-12-29 の試験で再現）
            foreach (LODGroup lg in go.GetComponentsInChildren<LODGroup>(true))
            {
                Object.DestroyImmediate(lg);
            }
            var lod0 = new List<Renderer>();
            var lod1 = new List<Renderer>();
            var always = new List<Renderer>();
            foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                string n = mf.gameObject.name;
                var r = mf.GetComponent<MeshRenderer>();
                if (n.EndsWith("_Col"))
                {
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    if (r != null) Object.DestroyImmediate(r);
                    continue;
                }
                if (r == null) continue;
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    string key = mats[i] != null ? mats[i].name.Split(' ')[0].Split('.')[0] : "wall";
                    mats[i] = Mat(key, roofHex);
                }
                r.sharedMaterials = mats;
                r.shadowCastingMode = ShadowCastingMode.On;
                if (n.EndsWith("_LOD0")) lod0.Add(r);
                else if (n.EndsWith("_LOD1")) lod1.Add(r);
                else always.Add(r);
            }
            if (lod0.Count > 0 && lod1.Count > 0)
            {
                // 近くは細かい形、遠くは軽い形（距離で切り替え）
                var near = new List<Renderer>(lod0);
                var far = new List<Renderer>(lod1);
                var d = go.AddComponent<SkyCrossing.World.DistanceDetail>();
                d.Configure(near.ToArray(), far.ToArray(), switchDistance);
                foreach (Renderer x in far) x.enabled = false;
            }
            return go;
        }

        private static void DestroyComponent(Component c) { if (c != null) Object.DestroyImmediate(c); }

        // ---------------- 町の人 ----------------
        private static AnimationClip Clip(string name, bool loop)
        {
            string dst = ModelFolder + "/Motions/" + name + ".fbx";
            string src = MotionSource + "/" + name + ".fbx";
            Directory.CreateDirectory(ModelFolder + "/Motions");
            if (!File.Exists(dst) && File.Exists(src))
            {
                File.Copy(src, dst);
                AssetDatabase.ImportAsset(dst);
            }
            var imp = AssetImporter.GetAtPath(dst) as ModelImporter;
            if (imp == null) return null;
            if (imp.animationType != ModelImporterAnimationType.Generic || imp.avatarSetup != ModelImporterAvatarSetup.NoAvatar || !imp.importAnimation)
            {
                imp.animationType = ModelImporterAnimationType.Generic;
                imp.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
                imp.importAnimation = true;
                imp.SaveAndReimport();
            }
            string clipPath = ModelFolder + "/Motions/" + name + ".anim";
            var copy = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(dst).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (clip == null) return null;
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
            return copy;
        }

        private static AnimatorController FolkController(string id, string idleClip, string talkClip)
        {
            string path = ModelFolder + "/Folk_" + id + ".controller";
            AssetDatabase.DeleteAsset(path);
            var c = AnimatorController.CreateAnimatorControllerAtPath(path);
            c.AddParameter("talk", AnimatorControllerParameterType.Bool);
            AnimatorStateMachine sm = c.layers[0].stateMachine;
            AnimatorState idle = sm.AddState("Idle");
            idle.motion = Clip(idleClip, true);
            AnimatorState talk = sm.AddState("Talk");
            talk.motion = Clip(talkClip, true);
            sm.defaultState = idle;
            var toTalk = idle.AddTransition(talk);
            toTalk.AddCondition(AnimatorConditionMode.If, 0f, "talk");
            toTalk.hasExitTime = false;
            toTalk.duration = 0.2f;
            var toIdle = talk.AddTransition(idle);
            toIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "talk");
            toIdle.hasExitTime = false;
            toIdle.duration = 0.2f;
            return c;
        }

        internal static GameObject Folk(string objName, string displayName, string modelFile, string id, string idleClip, string talkClip, Vector3 pos, Quaternion rot, Transform parent,
            string[] lines, string flag, string dialoguePath, float scale, Dictionary<string, string> hex, bool staff)
        {
            string modelPath = ModelFolder + "/" + modelFile + ".fbx";
            AnimeMainBuilder.SetupImporter(modelPath);
            var data = AssetDatabase.LoadAssetAtPath<SkyCrossing.Data.DialogueData>(dialoguePath);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<SkyCrossing.Data.DialogueData>();
                AssetDatabase.CreateAsset(data, dialoguePath);
            }
            data.speaker = displayName;
            data.lines = lines;
            EditorUtility.SetDirty(data);

            var root = new GameObject("Folk_" + objName);
            root.transform.SetParent(parent);
            root.transform.SetPositionAndRotation(pos, rot);
            AnimatorController ctrl = FolkController(id, idleClip, talkClip);
            GameObject visual = PrototypeSceneBuilder.Character(modelPath, ctrl, root.transform, "Visual");
            visual.transform.localScale = Vector3.one * scale;
            AnimeLookSample2Builder.ApplyToonMaterials(visual.GetComponentsInChildren<Renderer>(), null, hex, "_" + id);
            var cap = root.AddComponent<CapsuleCollider>();
            cap.height = 1.6f;
            cap.radius = 0.4f;
            cap.center = new Vector3(0f, 0.8f, 0f);
            var folk = root.AddComponent<TownFolk>();
            folk.Configure(displayName, data, flag);
            folk.SetAnimator(visual.GetComponent<Animator>());
            if (staff)
            {
                var staffPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelFolder + "/Prop_ElderStaff_v1.fbx");
                Transform hand = FindDeep(visual.transform, "hand_r");
                if (staffPrefab != null && hand != null)
                {
                    var st = (GameObject)PrefabUtility.InstantiatePrefab(staffPrefab);
                    PrefabUtility.UnpackPrefabInstance(st, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                    st.name = "Weapon_ElderStaff";
                    st.transform.SetParent(hand, false);
                    st.transform.position = hand.position;
                    foreach (Renderer r in st.GetComponentsInChildren<Renderer>())
                    {
                        Material[] ms = r.sharedMaterials;
                        for (int i = 0; i < ms.Length; i++) ms[i] = Mat(ms[i] != null ? ms[i].name.Split(' ')[0].Split('.')[0] : "wood", null);
                        r.sharedMaterials = ms;
                    }
                    st.AddComponent<KeepUpright>().Configure(root.transform, KeepUpright.Mode.Staff, 0f);
                }
            }
            return root;
        }

        private static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                Transform r = FindDeep(c, name);
                if (r != null) return r;
            }
            return null;
        }

        internal static readonly Dictionary<string, string> ElderHex = new Dictionary<string, string>
        { {"hair","E6E2D6"},{"hairdark","BFB8A8"},{"fur","CDBFA6"},{"brow","CFC8B8"},{"iris","6E8CA0"},{"irisdark","33485A"},{"irislight","A8C8D8"},{"plum","5A3550"},{"moss","5E7440"},{"wheat","C9A35A"} };
        internal static readonly Dictionary<string, string> MechanicHex = new Dictionary<string, string>
        { {"hair","B4532F"},{"hairdark","7E3820"},{"fur","B4643A"},{"brow","7E3820"},{"iris","4E8C6A"},{"irisdark","24503A"},{"irislight","8FD0A8"},{"plum","5A3550"},{"moss","5E7440"},{"wheat","C9A35A"} };
        internal static readonly Dictionary<string, string> WatcherHex = new Dictionary<string, string>
        { {"hair","D9A95B"},{"hairdark","A87A38"},{"fur","D9A95B"},{"brow","8A6434"},{"iris","7A62C0"},{"irisdark","3C2E70"},{"irislight","B8A4F0"},{"plum","5A3550"},{"moss","5E7440"},{"wheat","C9A35A"} };
    }
}
