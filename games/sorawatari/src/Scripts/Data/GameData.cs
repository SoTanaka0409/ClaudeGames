namespace SkyCrossing.Data
{
    /// <summary>
    /// 試作で共通に使う決まった値。
    /// （データの型は、Unity の決まりで「型の名前＝ファイル名」にする必要があるため、
    /// PlayerMovementSettings.cs などに1つずつ分けた。2026-12-28）
    /// </summary>
    public static class GameData
    {
        /// <summary>人物を入れる層（敵の歩ける場所を作るとき、人物を除く）。</summary>
        public const int CharacterLayer = 8;
    }
}
