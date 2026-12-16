namespace Zizo.Daifugo
{
    // カードを出した後に、出したプレイヤーが選ぶのを待っていること（7 渡し・10 捨て・Q ボンバー）
    // 選び終わるまで、手番は進まない（DaifugoGame.Play() / Pass() はできない）
    public sealed class DaifugoPendingChoice
    {
        public DaifugoChoiceKind Kind { get; }

        // 選ぶプレイヤー（カードを出したプレイヤー）
        public int Player { get; }

        // 選ぶ枚数（GiveCards / DiscardCards。手札の枚数を超えない）、または選ぶ数字の数（BombRanks）
        public int Count { get; }

        // カードを受け取るプレイヤー（GiveCards の場合。それ以外は DaifugoGame.NoPlayer）
        public int Receiver { get; }

        internal DaifugoPendingChoice(DaifugoChoiceKind kind, int player, int count, int receiver)
        {
            Kind = kind;
            Player = player;
            Count = count;
            Receiver = receiver;
        }

        // デバッグ用の文字列（例: "GiveCards(Player 0 -> Player 1, 2)"）。表示用の文章は利用側で作る
        public override string ToString()
        {
            return Kind == DaifugoChoiceKind.GiveCards
                ? $"{Kind}(Player {Player} -> Player {Receiver}, {Count})"
                : $"{Kind}(Player {Player}, {Count})";
        }
    }
}
