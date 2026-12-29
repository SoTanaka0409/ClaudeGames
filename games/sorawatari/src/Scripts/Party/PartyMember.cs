using SkyCrossing.Combat;
using SkyCrossing.Core;
using SkyCrossing.Data;
using SkyCrossing.Player;
using UnityEngine;

namespace SkyCrossing.Party
{
    /// <summary>
    /// 仲間の1人。主人公も仲間も、同じ部品（動き・戦い・体力・組み合わせ）を持ち、
    /// 人が操作するか、AIが操作するかだけが違う（設計図 第9版 第3章）。
    /// </summary>
    public sealed class PartyMember : MonoBehaviour
    {
        [SerializeField] private string memberId = "hero";
        [SerializeField] private string displayName = "旅人";

        public string MemberId => memberId;
        public string DisplayName => displayName;
        // 部品は、初めて使うときに探す（PartyManager の Awake が、この Awake より先に動いても困らないように）
        private HealthComponent health;
        private PlayerController controller;
        private PlayerCombat combat;
        private PlayerInputReader input;
        private BuildApplier build;
        public HealthComponent Health => health != null ? health : (health = GetComponent<HealthComponent>());
        public PlayerController Controller => controller != null ? controller : (controller = GetComponent<PlayerController>());
        public PlayerCombat Combat => combat != null ? combat : (combat = GetComponent<PlayerCombat>());
        public PlayerInputReader Input => input != null ? input : (input = GetComponent<PlayerInputReader>());
        public BuildApplier Build => build != null ? build : (build = GetComponent<BuildApplier>());

        /// <summary>今、人が操作しているか。</summary>
        public bool IsControlled => Input != null && !Input.IsVirtual;

        /// <summary>剣士の「狙われやすい」が効いているか。</summary>
        public bool IsTaunting => Build != null && Build.Job != null && Build.Job.passive == PassiveKind.Taunt;

        /// <summary>「呼びの声」で、敵に狙われやすくなっている間（Time.time の終わり）。</summary>
        public float TauntUntil { get; private set; }

        /// <summary>しばらくのあいだ、敵に強く狙われる（盾使いの「呼びの声」）。</summary>
        public void Taunt(float seconds) => TauntUntil = Mathf.Max(TauntUntil, Time.time + seconds);

        public bool IsShouting => Time.time < TauntUntil;

        public void Configure(string id, string name)
        {
            memberId = id;
            displayName = name;
        }

        private void OnEnable() => PartyRoster.Add(this);

        private void OnDisable() => PartyRoster.Remove(this);
    }
}
