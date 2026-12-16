namespace Zizo.Daifugo
{
    // カードを出した後に、出したプレイヤーが選ぶこと
    public enum DaifugoChoiceKind
    {
        // 7 渡し: 次のプレイヤーに渡すカードを選ぶ（DaifugoGame.GiveCards()）
        GiveCards,

        // 10 捨て: 捨てるカードを選ぶ（DaifugoGame.DiscardCards()）
        DiscardCards,

        // Q ボンバー: 全員が捨てる数字を選ぶ（DaifugoGame.BombRanks()）
        BombRanks,
    }
}
