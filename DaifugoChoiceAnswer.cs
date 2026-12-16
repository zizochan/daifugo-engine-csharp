using System;
using System.Collections.Generic;
using System.Linq;

namespace Zizo.Daifugo
{
    // カードを出した後に選ぶこと（DaifugoPendingChoice）で、選んだもの
    // DaifugoGame.ResolveChoice() に渡し、IDaifugoCpuStrategy.ChoosePendingChoice() が返す
    // 選ぶことの種類（DaifugoChoiceKind）によって、使う項目が違う（GiveCards / DiscardCards は Cards、BombRanks は Ranks）
    // 選ぶことの種類が増えた時は、ここに項目と作り方が増える
    public sealed class DaifugoChoiceAnswer
    {
        // 渡す・捨てるカード（カードを選ぶ場合。それ以外は空）
        public IReadOnlyList<Card> Cards { get; }

        // 選んだ数字（数字を選ぶ場合。それ以外は空）
        public IReadOnlyList<CardRank> Ranks { get; }

        private DaifugoChoiceAnswer(IReadOnlyList<Card> cards, IReadOnlyList<CardRank> ranks)
        {
            Cards = cards;
            Ranks = ranks;
        }

        // カードを選んだ（7 渡し・10 捨て）
        public static DaifugoChoiceAnswer FromCards(IEnumerable<Card> cards)
        {
            if (cards == null)
            {
                throw new ArgumentNullException(nameof(cards));
            }

            return new DaifugoChoiceAnswer(cards.ToList().AsReadOnly(), Array.Empty<CardRank>());
        }

        // 数字を選んだ（Q ボンバー）
        public static DaifugoChoiceAnswer FromRanks(IEnumerable<CardRank> ranks)
        {
            if (ranks == null)
            {
                throw new ArgumentNullException(nameof(ranks));
            }

            return new DaifugoChoiceAnswer(Array.Empty<Card>(), ranks.ToList().AsReadOnly());
        }

        public override string ToString()
        {
            return Ranks.Count > 0
                ? $"Ranks({string.Join(",", Ranks)})"
                : $"Cards({CardNotation.Format(Cards)})";
        }
    }
}
