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
        // ・GiveCards（7 渡し）/ DiscardCards（10 捨て）: view.Hand から view.PendingChoice.Count 枚のカード（DaifugoChoiceAnswer.FromCards）
        // ・BombRanks（Q ボンバー）: 重ならない数字を view.PendingChoice.Count 個（DaifugoChoiceAnswer.FromRanks）
        // 知らない種類（後のバージョンで増えたもの）の場合は、例外を投げてよい
        DaifugoChoiceAnswer ChoosePendingChoice(DaifugoPlayerView view);
    }
}
