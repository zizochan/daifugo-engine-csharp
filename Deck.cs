using System;
using System.Collections.Generic;

namespace Zizo.Daifugo
{
    // 山札の作成とシャッフル
    public static class Deck
    {
        public const int DefaultJokerCount = 1;

        private static readonly CardSuit[] NumberSuits =
        {
            CardSuit.Spade,
            CardSuit.Heart,
            CardSuit.Diamond,
            CardSuit.Club,
        };

        // 52 枚＋ジョーカー jokerCount 枚の山札を作る（シャッフルはしない）
        public static List<Card> Create(int jokerCount = DefaultJokerCount)
        {
            if (jokerCount < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(jokerCount),
                    jokerCount,
                    "Must be 0 or greater"
                );
            }

            var cards = new List<Card>();
            foreach (CardSuit suit in NumberSuits)
            {
                foreach (CardRank rank in Card.NumberRanks)
                {
                    cards.Add(new Card(suit, rank));
                }
            }

            for (int jokerIndex = 0; jokerIndex < jokerCount; jokerIndex++)
            {
                cards.Add(Card.Joker);
            }

            return cards;
        }

        // Fisher-Yates でシャッフルする
        public static void Shuffle(IList<Card> cards, IRandomSource random)
        {
            if (cards == null)
            {
                throw new ArgumentNullException(nameof(cards));
            }

            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }

            for (int index = cards.Count - 1; index > 0; index--)
            {
                int swapIndex = random.Next(index + 1);
                (cards[index], cards[swapIndex]) = (cards[swapIndex], cards[index]);
            }
        }
    }
}
