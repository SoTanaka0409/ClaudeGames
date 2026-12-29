namespace SkyCrossing.UI
{
    /// <summary>操作の一覧を1か所にまとめた表。ポーズの操作説明・画面の下の1行・タイトルの設定が、同じ表を使う。</summary>
    public static class ControlsTable
    {
        public readonly struct Entry
        {
            public readonly string[] Keys;
            public readonly string What;
            public Entry(string what, params string[] keys) { Keys = keys; What = what; }
        }

        public readonly struct Group
        {
            public readonly string Name;
            public readonly Entry[] Entries;
            public Group(string name, params Entry[] entries) { Name = name; Entries = entries; }
        }

        public static readonly Group[] Groups =
        {
            new Group("動く",
                new Entry("移動", "W", "A", "S", "D"),
                new Entry("ジャンプ・滑空", "Space"),
                new Entry("回避", "Shift")),
            new Group("戦う",
                new Entry("攻撃（長押しでため）", "左クリック"),
                new Entry("技1", "右クリック"),
                new Entry("技2", "Q"),
                new Entry("必殺技", "R")),
            new Group("仲間",
                new Entry("切り替え", "Tab", "1", "2", "3"),
                new Entry("顔で切り替え", "Alt", "クリック")),
            new Group("そのほか",
                new Entry("話す", "E"),
                new Entry("装備（村・灯台）", "I"),
                new Entry("光の道案内", "G"),
                new Entry("地図を大きく", "M"),
                new Entry("会話を飛ばす", "Backspace"),
                new Entry("ポーズ", "Esc")),
        };

        /// <summary>画面の下に出す1行。</summary>
        public static string OneLine()
        {
            var sb = new System.Text.StringBuilder();
            foreach (Group g in Groups)
            {
                foreach (Entry e in g.Entries)
                {
                    if (sb.Length > 0) sb.Append(" / ");
                    sb.Append(string.Join("", e.Keys.Length > 1 && e.Keys[0] == "W" ? new[] { "WASD" } : new[] { string.Join("＋", e.Keys) })).Append(' ').Append(e.What);
                }
            }
            return sb.ToString();
        }
    }
}
