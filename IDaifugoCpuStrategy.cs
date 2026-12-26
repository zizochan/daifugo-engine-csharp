using System.Collections.Generic;

namespace Zizo.Daifugo
{
    // CPU の考え方
    // カードを出した後に選ぶルールが増えても、メソッドは増やさず ChoosePendingChoice() で扱う
    // （このインターフェースにメソッドを足すのは、メジャーバージョンを上げる時だけ）
    public interface IDaifugoCpuStrategy
    {
        // 出す手を view.LegalPlays から選ぶ。パスする場合は null（view.CanPass が false の時は必ず選ぶ）
        CardPlay ChoosePlay(DaifugoPlayerView view);

        // カード交換で渡すカードを、view.Hand から count 枚選ぶ
        IReadOnlyList<Card> ChooseExchangeCards(DaifugoPlayerView view, int count);

        // カードを出した後に選ぶこと（view.PendingChoice）を選ぶ
        // ・GiveCards（7 渡し）/ ReturnCards（9 戻し）/ PassAroundCards（K 牧師）/ DiscardCards（10 捨て）/ BlastCards（4 爆破）: view.Hand から view.PendingChoice.Count 枚のカード（DaifugoChoiceAnswer.FromCards）
        // ・BombRanks（Q ボンバー）: 重ならない数字を view.PendingChoice.Count 個（DaifugoChoiceAnswer.FromRanks）
        // ・DemandCards（9 もらい）: もらう相手と数字（ジョーカーなら CardRank.None）を 1 つずつ（DaifugoChoiceAnswer.FromDemand。相手は DaifugoGame.GetDemandTargets() と同じ条件）
        // ・EightCutCounter（4 止め・10 返し・7 カウンター）: 8 切り（view.FieldPlay）を返すカード（DaifugoChoiceAnswer.FromCards。
        //   出せる手は DaifugoRules.GetEightCutCounters()）、出さないなら DaifugoChoiceAnswer.Pass()
        // 知らない種類（後のバージョンで増えたもの）の場合は、例外を投げてよい
        DaifugoChoiceAnswer ChoosePendingChoice(DaifugoPlayerView view);
    }
}
