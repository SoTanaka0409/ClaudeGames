namespace SkyCrossing.Data
{
    /// <summary>武器の種類（役職の「得意な武器」に使う）。設計図 第9版 第2章。</summary>
    public enum WeaponKind
    {
        Sword,
        Staff,
        ShortStaff,
        /// <summary>槍と盾（盾使い）。</summary>
        Shield,
        /// <summary>弓（弓使い）。</summary>
        Bow,
    }

    /// <summary>通常の攻撃（左クリック）の種類。</summary>
    public enum BasicAttackKind
    {
        /// <summary>剣の3段攻撃（長押しで、ため攻撃）。</summary>
        SwordCombo,
        /// <summary>風の弾を撃つ（3発まで連続）。</summary>
        WindBolt,
        /// <summary>短杖で叩く（弱い1撃）。</summary>
        StaffStrike,
        /// <summary>盾で押す2連打（敵の構えを崩す）。</summary>
        ShieldBash,
        /// <summary>矢を撃つ（長押しで、つらぬく矢）。</summary>
        ArrowShot,
    }

    /// <summary>技（右クリック＝技1、Q＝技2）の中身。</summary>
    public enum SkillKind
    {
        WindBlade,
        ChargeStrike,
        Gust,
        Vortex,
        HealWind,
        GuardWind,
        /// <summary>前に風の壁を出し、飛んでくる矢と弾を止める。</summary>
        WindWall,
        /// <summary>まわりの敵を自分に向かせる。</summary>
        CallVoice,
        /// <summary>扇の形に矢を3本。</summary>
        TripleArrow,
        /// <summary>後ろへ跳んで、少しのあいだ足が速くなる。</summary>
        WindStep,
    }

    /// <summary>常に効く力。</summary>
    public enum PassiveKind
    {
        None,
        /// <summary>敵に狙われやすい（剣士）。</summary>
        Taunt,
        /// <summary>風の力が早くたまる（魔法使い）。</summary>
        FastEnergy,
        /// <summary>倒れた仲間を起こせる（ヒーラー）。</summary>
        Revive,
    }
}
