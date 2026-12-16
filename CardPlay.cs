using System;
using System.Collections.Generic;
using System.Linq;

namespace Zizo.Daifugo
{
    // 場に出す 1 回分のカードと、その出し方（形・枚数・強さ）
    public sealed class CardPlay
    {
        public PlayType Type { get; }

        // 出すカード（弱い順に並べたもの）
        public IReadOnlyList<Card> Cards { get; }

        public int Count => Cards.Count;

        // 強さ。同じ形・同じ枚数の出し方どうしで比べる
        // Group: そろえた数字の強さ（ジョーカーだけの場合は Card.JokerStrength）
        // Stairs / Emperor: 一番弱い数字の強さ（ジョーカーで補った数字を含む）
        public int Strength { get; }

        // 階段のスート（Group / Emperor の場合は CardSuit.Joker）
        public CardSuit StairsSuit { get; }

        public bool ContainsJoker => Cards.Any(card => card.IsJoker);

        // ジョーカーだけの出し方か（1 枚出しのジョーカーなど）
        public bool IsJokerOnly => Cards.All(card => card.IsJoker);

        // Group の場合、そろえた数字（ジョーカーだけの場合は CardRank.None）
        // Stairs / Emperor の場合、一番弱い数字
        public CardRank LowestRank => IsJokerOnly ? CardRank.None : (CardRank)Strength;

        // Stairs / Emperor の場合、一番強い数字。Group の場合は LowestRank と同じ
        public CardRank HighestRank =>
            Type == PlayType.Group ? LowestRank : (CardRank)(Strength + Count - 1);

        // ジョーカーが代わりになっている数字（弱い順。ジョーカーを含まない場合・ジョーカーだけの場合は空）
        // Group はそろえた数字をジョーカーの枚数だけ、Stairs / Emperor は抜けている数字
        // （Stairs のスートは StairsSuit。Emperor のスートは、他のカードにないスートのどれか）
        public IReadOnlyList<CardRank> JokerRanks
        {
            get
            {
                if (!ContainsJoker || IsJokerOnly)
                {
                    return Array.Empty<CardRank>();
                }

                if (Type == PlayType.Group)
                {
                    return Enumerable
                        .Repeat(LowestRank, Cards.Count(card => card.IsJoker))
                        .ToList();
                }

                HashSet<CardRank> usedRanks = new HashSet<CardRank>(
                    Cards.Where(card => !card.IsJoker).Select(card => card.Rank)
                );
                return Enumerable
                    .Range(Strength, Count)
                    .Select(value => (CardRank)value)
                    .Where(rank => !usedRanks.Contains(rank))
                    .ToList();
            }
        }

        internal CardPlay(PlayType type, IEnumerable<Card> cards, int strength, CardSuit stairsSuit)
        {
            List<Card> sortedCards = cards.ToList();
            sortedCards.Sort(Card.CompareByStrength);
            if (sortedCards.Count == 0)
            {
                throw new ArgumentException("Cards must not be empty", nameof(cards));
            }

            Type = type;
            Cards = sortedCards.AsReadOnly();
            Strength = strength;
            StairsSuit = stairsSuit;
        }

        // 出し方を区別するキー（形・強さ・カードが同じなら同じ。ジョーカーの補い方が違えば別）
        internal string Key => $"{Type}:{Strength}:{CardNotation.Format(Cards)}";

        // 同じカードの組み合わせか（並び順は問わない）
        public bool HasSameCards(CardPlay other)
        {
            return other != null && Cards.SequenceEqual(other.Cards);
        }

        public override string ToString()
        {
            return $"{Type}({CardNotation.Format(Cards)})";
        }
    }
}
