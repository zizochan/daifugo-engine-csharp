using System;
using System.Collections.Generic;
using System.Linq;

namespace Zizo.Daifugo
{
    // 山札（カードのリスト）を加工する関数。DaifugoRuleSettings.With(deck: ...) に渡す山札を作る時に使う
    // どれも元のカードは変えず、新しいリストを返す。カードの種類（数字・スート・ジョーカー）は区別しない
    // 数字やスートで絞り込む場合は、LINQ の Where を使う（例: Deck.Create().Where(card => card.IsJoker || card.Rank <= CardRank.Seven)）
    public static class DeckExtensions
    {
        // cards を count 組分つなげる（例: Deck.Create().Repeat(2) で 2 デック分）
        public static List<Card> Repeat(this IEnumerable<Card> cards, int count)
        {
            List<Card> source = ToList(cards);
            if (count < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count), count, "Must be 0 or greater");
            }

            return Enumerable.Range(0, count).SelectMany(index => source).ToList();
        }

        // cards の後ろに addedCards を足す
        public static List<Card> AddCards(
            this IEnumerable<Card> cards,
            IEnumerable<Card> addedCards
        )
        {
            List<Card> result = ToList(cards);
            result.AddRange(addedCards ?? throw new ArgumentNullException(nameof(addedCards)));
            return result;
        }

        // cards の後ろに card を count 枚足す（例: AddCards(Card.Joker, 9)）
        public static List<Card> AddCards(this IEnumerable<Card> cards, Card card, int count)
        {
            if (count < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count), count, "Must be 0 or greater");
            }

            return cards.AddCards(Enumerable.Repeat(card, count));
        }

        // cards から removedCards を除く。同じカードは、removedCards にある枚数だけ除く（LINQ の Except と違い、残りの同じカードは残る）
        // cards にない（足りない）カードがあれば ArgumentException
        public static List<Card> RemoveCards(
            this IEnumerable<Card> cards,
            IEnumerable<Card> removedCards
        )
        {
            List<Card> result = ToList(cards);
            foreach (
                Card card in removedCards ?? throw new ArgumentNullException(nameof(removedCards))
            )
            {
                if (!result.Remove(card))
                {
                    throw new ArgumentException(
                        $"The card is not in the cards: {card}",
                        nameof(removedCards)
                    );
                }
            }

            return result;
        }

        // cards から card を count 枚除く（足りなければ ArgumentException）
        public static List<Card> RemoveCards(this IEnumerable<Card> cards, Card card, int count)
        {
            if (count < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count), count, "Must be 0 or greater");
            }

            return cards.RemoveCards(Enumerable.Repeat(card, count));
        }

        // cards からランダムに count 枚を除く。残りの並び順もシャッフルされる
        public static List<Card> RemoveRandom(
            this IEnumerable<Card> cards,
            int count,
            IRandomSource random
        )
        {
            List<Card> result = ToList(cards);
            if (count < 0 || count > result.Count)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(count),
                    count,
                    "Must be between 0 and the number of cards"
                );
            }

            Deck.Shuffle(result, random);
            result.RemoveRange(0, count);
            return result;
        }

        private static List<Card> ToList(IEnumerable<Card> cards)
        {
            return cards?.ToList() ?? throw new ArgumentNullException(nameof(cards));
        }
    }
}
