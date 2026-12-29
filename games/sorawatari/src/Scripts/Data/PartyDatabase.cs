using System.Collections.Generic;
using UnityEngine;

namespace SkyCrossing.Data
{
    /// <summary>役職・武器・技の表をまとめて持つ（名前から探す）。</summary>
    [CreateAssetMenu(menuName = "SkyCrossing/Party/Database", fileName = "PartyDatabase")]
    public sealed class PartyDatabase : ScriptableObject
    {
        public List<JobDefinition> jobs = new List<JobDefinition>();
        public List<WeaponDefinition> weapons = new List<WeaponDefinition>();
        public List<SkillDefinition> skills = new List<SkillDefinition>();

        public JobDefinition Job(string id) => jobs.Find(j => j != null && j.id == id);
        public WeaponDefinition Weapon(string id) => weapons.Find(w => w != null && w.id == id);
        public SkillDefinition Skill(string id) => skills.Find(s => s != null && s.id == id);

        private static PartyDatabase loaded;

        /// <summary>Resources/PartyDatabase から読む（場面に置き忘れても動くように）。</summary>
        public static PartyDatabase Load()
        {
            if (loaded == null)
            {
                loaded = Resources.Load<PartyDatabase>("PartyDatabase");
            }
            return loaded;
        }
    }
}
