namespace Zizo.Daifugo
{
    // カードを出した後に、選ぶのを待っていること（7 渡し・9 戻し・10 捨て・Q ボンバー・9 もらいは出したプレイヤー、K 牧師は全員が 1 人ずつ、4 止め・10 返し・7 カウンターは他のプレイヤー、4 爆破は場を取ったプレイヤーが選ぶ）
    // 選び終わるまで、手番は進まない（DaifugoGame.Play() / Pass() はできない）
    public sealed class DaifugoPendingChoice
    {
        public DaifugoChoiceKind Kind { get; }

        // 選ぶプレイヤー（EightCutCounter は 8 切りを返せるプレイヤー、BlastCards は場を取ったプレイヤー、PassAroundCards は今選ぶ番のプレイヤー、それ以外はカードを出したプレイヤー）
        public int Player { get; }

        // 選ぶ枚数（GiveCards / ReturnCards / PassAroundCards / DiscardCards / BlastCards。手札の枚数を超えない）、選ぶ数字の数（BombRanks。DemandCards は相手と数字を 1 つずつなので 1）、
        // または 4 止めで出す枚数（EightCutCounter。出た 8 の枚数の 2 倍。7 カウンターは 1 枚）
        public int Count { get; }

        // カードを受け取るプレイヤー（GiveCards / ReturnCards / PassAroundCards の場合。それ以外は DaifugoGame.NoPlayer）
        public int Receiver { get; }

        // 選ぶきっかけになったカードを出した場の番号
        public int Field { get; }

        internal DaifugoPendingChoice(
            DaifugoChoiceKind kind,
            int player,
            int count,
            int receiver,
            int field = 0
        )
        {
            Field = field;
            Kind = kind;
            Player = player;
            Count = count;
            Receiver = receiver;
        }

        // デバッグ用の文字列（例: "GiveCards(Player 0 -> Player 1, 2)"）。表示用の文章は利用側で作る
        public override string ToString()
        {
            return
                Kind == DaifugoChoiceKind.GiveCards
                || Kind == DaifugoChoiceKind.ReturnCards
                || Kind == DaifugoChoiceKind.PassAroundCards
                ? $"{Kind}(Player {Player} -> Player {Receiver}, {Count})"
                : $"{Kind}(Player {Player}, {Count})";
        }
    }
}
