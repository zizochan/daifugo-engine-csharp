using System;
using System.Collections.Generic;
using System.Linq;

namespace Zizo.Daifugo
{
    // カードを文字で表す・文字から読む
    // スート: S(スペード) H(ハート) D(ダイヤ) C(クラブ)、数字: 3〜9, 10(T), J, Q, K, A, 2、ジョーカー: JK
    public static class CardNotation
    {
        private const string JokerText = "JK";
        private const char CardSeparator = ' ';

        public static string Format(Card card)
        {
            if (card.IsJoker)
            {
                return JokerText;
            }

            return $"{FormatSuit(card.Suit)}{FormatRank(card.Rank)}";
        }

        // 複数のカードを空白区切りで表す
        public static string Format(IEnumerable<Card> cards)
        {
            return string.Join(CardSeparator.ToString(), cards.Select(Format));
        }

        internal static Card ParseCard(string text)
        {
            if (text == null)
            {
                throw new ArgumentNullException(nameof(text));
            }

            string trimmed = text.Trim().ToUpperInvariant();
            if (trimmed == JokerText)
            {
                return Card.Joker;
            }

            if (trimmed.Length < 2)
            {
                throw new FormatException($"Cannot parse as a card: \"{text}\"");
            }

            CardSuit suit = ParseSuit(trimmed[0], text);
            CardRank rank = ParseRank(trimmed.Substring(1), text);
            return new Card(suit, rank);
        }

        // 空白区切りの複数のカードを読む（例: "S3 H3 JK"）。空文字列なら空のリスト
        public static List<Card> ParseCards(string text)
        {
            if (text == null)
            {
                throw new ArgumentNullException(nameof(text));
            }

            return text.Split(
                    new[] { CardSeparator, '\t', '\r', '\n' },
                    StringSplitOptions.RemoveEmptyEntries
                )
                .Select(ParseCard)
                .ToList();
        }

        private static string FormatSuit(CardSuit suit)
        {
            return suit switch
            {
                CardSuit.Spade => "S",
                CardSuit.Heart => "H",
                CardSuit.Diamond => "D",
                CardSuit.Club => "C",
                _ => throw new ArgumentOutOfRangeException(nameof(suit), suit, null),
            };
        }

        internal static string FormatRank(CardRank rank)
        {
            return rank switch
            {
                CardRank.Jack => "J",
                CardRank.Queen => "Q",
                CardRank.King => "K",
                CardRank.Ace => "A",
                CardRank.Two => "2",
                _ => ((int)rank).ToString(),
            };
        }

        private static CardSuit ParseSuit(char suitText, string originalText)
        {
            return suitText switch
            {
                'S' => CardSuit.Spade,
                'H' => CardSuit.Heart,
                'D' => CardSuit.Diamond,
                'C' => CardSuit.Club,
                _ => throw new FormatException($"Cannot parse the suit: \"{originalText}\""),
            };
        }

        private static CardRank ParseRank(string rankText, string originalText)
        {
            switch (rankText)
            {
                case "T":
                case "10":
                    return CardRank.Ten;
                case "J":
                    return CardRank.Jack;
                case "Q":
                    return CardRank.Queen;
                case "K":
                    return CardRank.King;
                case "A":
                    return CardRank.Ace;
                case "2":
                    return CardRank.Two;
            }

            if (
                rankText.Length == 1
                && int.TryParse(rankText, out int rankValue)
                && rankValue >= (int)CardRank.Three
                && rankValue <= (int)CardRank.Nine
            )
            {
                return (CardRank)rankValue;
            }

            throw new FormatException($"Cannot parse the rank: \"{originalText}\"");
        }
    }
}
