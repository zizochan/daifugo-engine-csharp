using System;
using System.Collections.Generic;
using System.Linq;

namespace Zizo.Daifugo
{
    // 1 枚のカード。スートと数字が同じなら同じカードとみなす（ジョーカー同士も同じカード）
    public readonly struct Card : IEquatable<Card>
    {
        // ジョーカーの強さ。どの数字よりも強い
        public const int JokerStrength = (int)CardRank.Two + 1;

        public static readonly Card Joker = new Card(CardSuit.Joker, CardRank.None);

        // 数字のカードの数字（3〜2 の 13 種類、弱い順）。数字を全て調べる時や、数字の種類の数に使う
        public static readonly IReadOnlyList<CardRank> NumberRanks = Array.AsReadOnly(
            Enumerable
                .Range((int)CardRank.Three, (int)CardRank.Two - (int)CardRank.Three + 1)
                .Select(value => (CardRank)value)
                .ToArray()
        );

        public CardSuit Suit { get; }
        public CardRank Rank { get; }
        public bool IsJoker => Suit == CardSuit.Joker;

        // カード単体の強さ。数字のカードは CardRank の値、ジョーカーは JokerStrength
        public int Strength => IsJoker ? JokerStrength : (int)Rank;

        public Card(CardSuit suit, CardRank rank)
        {
            if (suit == CardSuit.Joker)
            {
                if (rank != CardRank.None)
                {
                    throw new ArgumentException("A joker cannot have a rank", nameof(rank));
                }
            }
            else if (!IsNumberRank(rank))
            {
                throw new ArgumentOutOfRangeException(nameof(rank), rank, "Rank is out of range");
            }

            Suit = suit;
            Rank = rank;
        }

        // 3〜2 の数字か
        public static bool IsNumberRank(CardRank rank)
        {
            return rank >= CardRank.Three && rank <= CardRank.Two;
        }

        // 強さの弱い順に並べるための比較。強さが同じならスートの順（Spade, Heart, Diamond, Club）
        public static int CompareByStrength(Card left, Card right)
        {
            int strengthComparison = left.Strength.CompareTo(right.Strength);
            return strengthComparison != 0 ? strengthComparison : left.Suit.CompareTo(right.Suit);
        }

        public bool Equals(Card other)
        {
            return Suit == other.Suit && Rank == other.Rank;
        }

        public override bool Equals(object obj)
        {
            return obj is Card other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Suit, Rank);
        }

        public static bool operator ==(Card left, Card right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(Card left, Card right)
        {
            return !left.Equals(right);
        }

        // 文字で表す（例: "S3", "H10", "DQ", "CA", "S2", ジョーカーは "JK"）。Parse() で読み戻せる
        public override string ToString()
        {
            return CardNotation.Format(this);
        }

        // 文字から作る（ToString() の形式。10 は "T" でもよい）。読めない場合は FormatException
        public static Card Parse(string text)
        {
            return CardNotation.ParseCard(text);
        }
    }
}
