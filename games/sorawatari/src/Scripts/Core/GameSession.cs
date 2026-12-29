using System;
using System.IO;
using SkyCrossing.Data;
using SkyCrossing.Party;
using SkyCrossing.Player;
using SkyCrossing.World;
using UnityEngine;

namespace SkyCrossing.Core
{
    public enum Difficulty { Normal = 0, Easy = 1 }

    /// <summary>保存の中身（つづきから）。P5 でクエストの進み具合を足す。</summary>
    [Serializable]
    public sealed class SaveData
    {
        public int version = 1;
        public int difficulty;
        public bool heroIsGirl;
        public string checkpoint = "";
        public PartyBuild party = new PartyBuild();
        public string savedAt = "";
        public int questIndex;
        public string flags = "";
    }

    /// <summary>
    /// 1回の遊び（タイトルで「はじめから／つづきから」を押してから）の情報：難しさ・主人公・保存。
    /// 保存は、タイトルから始めたときだけ行う（自動テスト・自動確認では保存しない）。
    /// </summary>
    public static class GameSession
    {
        public static bool Active { get; private set; }
        public static Difficulty Difficulty { get; private set; } = Difficulty.Normal;
        public static bool HeroIsGirl { get; private set; }

        /// <summary>受ける傷の倍率（やさしい＝0.6）。仲間だけに効く。</summary>
        public static float DamageTakenMultiplier => Difficulty == Difficulty.Easy ? 0.6f : 1f;

        /// <summary>テスト用に、保存の場所を変える。</summary>
        public static string PathOverride { get; set; }

        public static string SavePath => !string.IsNullOrEmpty(PathOverride) ? PathOverride : Path.Combine(Application.persistentDataPath, "save_v1.json");

        public static bool HasSave => File.Exists(SavePath);

        public static void StartNew(Difficulty difficulty, bool heroIsGirl)
        {
            Difficulty = difficulty;
            SetHero(heroIsGirl);
            Active = true;
            ReapplyAll();
            Save();
        }

        public static bool Continue()
        {
            SaveData data = Load();
            if (data == null)
            {
                return false;
            }
            Difficulty = (Difficulty)data.difficulty;
            SetHero(data.heroIsGirl);
            Active = true;
            if (PartyManager.Instance != null && data.party != null)
            {
                foreach (PartyMember m in PartyManager.Instance.Members)
                {
                    MemberBuild b = data.party.Member(m.MemberId);
                    if (b != null && m.Build != null)
                    {
                        m.Build.Apply(b.Clone());
                    }
                }
                PartyRules.Validate(PartyManager.Instance.Members);
            }
            ReapplyAll();
            ObjectiveBoard.FlagsFromString(data.flags);
            if (ObjectiveBoard.Instance != null)
            {
                ObjectiveBoard.Instance.Restore(data.questIndex);
            }
            if (!string.IsNullOrEmpty(data.checkpoint) && RespawnService.Instance != null)
            {
                foreach (Checkpoint cp in UnityEngine.Object.FindObjectsByType<Checkpoint>(FindObjectsInactive.Exclude))
                {
                    if (cp.name == data.checkpoint)
                    {
                        RespawnService.Instance.SetCheckpoint(cp.SpawnPoint);
                        RespawnService.Instance.Respawn(false);
                        break;
                    }
                }
            }
            return true;
        }

        public static SaveData Load()
        {
            try
            {
                return HasSave ? JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath)) : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Save] 保存を読めませんでした：" + e.Message);
                return null;
            }
        }

        /// <summary>今の状態を保存する（タイトルから始めたときだけ）。</summary>
        public static bool Save()
        {
            if (!Active)
            {
                return false;
            }
            var data = new SaveData { difficulty = (int)Difficulty, heroIsGirl = HeroIsGirl, savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm") };
            if (PartyManager.Instance != null)
            {
                foreach (PartyMember m in PartyManager.Instance.Members)
                {
                    if (m.Build != null && m.Build.Current != null)
                    {
                        data.party.members.Add(m.Build.Current.Clone());
                    }
                }
            }
            data.flags = ObjectiveBoard.FlagsToString();
            data.questIndex = ObjectiveBoard.Instance != null ? ObjectiveBoard.Instance.Index : 0;
            if (RespawnService.Instance != null)
            {
                Transform point = RespawnService.Instance.CurrentPoint;
                foreach (Checkpoint cp in UnityEngine.Object.FindObjectsByType<Checkpoint>(FindObjectsInactive.Exclude))
                {
                    if (cp.SpawnPoint == point)
                    {
                        data.checkpoint = cp.name;
                    }
                }
            }
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SavePath));
                File.WriteAllText(SavePath, JsonUtility.ToJson(data, true));
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Save] 保存できませんでした：" + e.Message);
                return false;
            }
        }

        /// <summary>テストのあとに元へ戻す（場面は読み直すので、見た目は入れ替え直さない）。</summary>
        public static void ResetForTests()
        {
            Active = false;
            ObjectiveBoard.ClearFlags();
            HeroIsGirl = false;
            Difficulty = Difficulty.Normal;
        }

        /// <summary>
        /// 主人公の見た目を、男の子／女の子にする（設計図 3-1：仲間1は選ばなかった方）。
        /// 操作するキャラ（旅人・剣士）と仲間1（風見の見習い・魔法使い）の「見た目（Visual）」だけを入れ替える。
        /// 当たり判定・役職・名前はそのまま。
        /// </summary>
        public static void SetHero(bool girl)
        {
            if (girl == HeroIsGirl || PartyManager.Instance == null)
            {
                return;
            }
            PartyMember hero = null, mage = null;
            foreach (PartyMember m in PartyManager.Instance.Members)
            {
                if (m.MemberId == "hero") hero = m;
                else if (m.MemberId == "mage") mage = m;
            }
            if (hero == null || mage == null)
            {
                return;
            }
            Transform a = hero.transform.Find("Visual");
            Transform b = mage.transform.Find("Visual");
            if (a == null || b == null)
            {
                return;
            }
            a.SetParent(mage.transform, false);
            b.SetParent(hero.transform, false);
            hero.GetComponent<CharacterAnimator>()?.Configure(b.GetComponent<Animator>());
            mage.GetComponent<CharacterAnimator>()?.Configure(a.GetComponent<Animator>());
            HeroIsGirl = girl;
            hero.Build?.Apply(hero.Build.Current);
            mage.Build?.Apply(mage.Build.Current);
        }

        private static void ReapplyAll()
        {
            if (PartyManager.Instance == null)
            {
                return;
            }
            foreach (PartyMember m in PartyManager.Instance.Members)
            {
                m.Build?.Apply(m.Build.Current);
            }
        }
    }
}
