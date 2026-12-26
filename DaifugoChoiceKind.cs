namespace Zizo.Daifugo
{
    // カードを出した後に、選ぶこと（EightCutCounter・PassAroundCards 以外は、出したプレイヤーが選ぶ。BlastCards は、場が流れた後に選ぶ）
    public enum DaifugoChoiceKind
    {
        // 7 渡し: 次のプレイヤーに渡すカードを選ぶ（DaifugoGame.GiveCards()）
        GiveCards,

        // 9 戻し: 前のプレイヤーに渡すカードを選ぶ（DaifugoGame.ReturnCards()）
        ReturnCards,

        // K 牧師: まだ上がっていない全員が、次のプレイヤーに渡すカードを 1 人ずつ選ぶ（DaifugoGame.PassAroundCards()）
        // 選ぶのは PendingChoice.Player（出したプレイヤーから、手番の回る順）。全員が選び終わってから、同時に渡す
        PassAroundCards,

        // 10 捨て: 捨てるカードを選ぶ（DaifugoGame.DiscardCards()）
        DiscardCards,

        // Q ボンバー: 全員が捨てる数字を選ぶ（DaifugoGame.BombRanks()）
        BombRanks,

        // 9 もらい: カードをもらう相手（他のまだ上がっていないプレイヤー）と、もらう数字（またはジョーカー）を 1 つ選ぶ（DaifugoGame.DemandCards()）
        DemandCards,

        // 4 爆破: 4 を含む手で場を取った後、次に出す前に、捨てるカードを選ぶ（DaifugoGame.BlastCards()）
        BlastCards,

        // 4 止め・10 返し・7 カウンター: 誰かが 8 切りをした時に、出せるカードを持っている他のプレイヤーが、出すかどうかを選ぶ
        // （DaifugoGame.CounterEightCut()。出せる手は DaifugoGame.GetEightCutCounters() / DaifugoRules.GetEightCutCounters()）
        EightCutCounter,
    }
}
