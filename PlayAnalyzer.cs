using System.Collections.Generic;
using System.Linq;

namespace Zizo.Daifugo
{
    // 選んだカードが、どの出し方として出せるかを判定する
    public static class PlayAnalyzer
    {
        // 階段の最小枚数
        public const int MinStairsCount = 3;

        // エンペラーの枚数
        public const int EmperorCardCount = 4;

        private const int LowestRankValue = (int)CardRank.Three;
        private const int HighestRankValue = (int)CardRank.Two;

        // 出し方として解釈できるものを全て返す（出せない組み合わせなら空）。Group、Stairs、Emperor の順で、Stairs・Emperor はそれぞれ強い順に並べる
        // ジョーカーが複数枚の場合は、Group と Stairs の両方になることがある
        // 階段・エンペラーの端のジョーカーは、上側・下側のどちらにも補えるので、補い方ごとに別の解釈として返す
        // （例: S6 S7 JK は 6-7-8 と 5-6-7。3 より下・2 より上には伸ばせない）
        // エンペラーは、ルールで有効かどうかに関係なく返す（出せるかは DaifugoRules で判定する）
        public static IReadOnlyList<CardPlay> Analyze(IReadOnlyList<Card> cards)
        {
            var plays = new List<CardPlay>();
            if (cards == null || cards.Count == 0)
            {
                return plays;
            }

            CardPlay group = TryAnalyzeGroup(cards);
            if (group != null)
            {
                plays.Add(group);
            }

            plays.AddRange(AnalyzeStairs(cards));
            plays.AddRange(AnalyzeEmperor(cards));
            return plays;
        }

        private static CardPlay TryAnalyzeGroup(IReadOnlyList<Card> cards)
        {
            List<Card> numberCards = cards.Where(card => !card.IsJoker).ToList();
            if (numberCards.Count == 0)
            {
                return new CardPlay(PlayType.Group, cards, Card.JokerStrength, CardSuit.Joker);
            }

            CardRank rank = numberCards[0].Rank;
            if (numberCards.Any(card => card.Rank != rank))
            {
                return null;
            }

            return new CardPlay(PlayType.Group, cards, (int)rank, CardSuit.Joker);
        }

        // 階段としての解釈を、強い順（一番弱い数字が大きい順）に返す
        private static List<CardPlay> AnalyzeStairs(IReadOnlyList<Card> cards)
        {
            var plays = new List<CardPlay>();
            if (cards.Count < MinStairsCount)
            {
                return plays;
            }

            List<Card> numberCards = cards.Where(card => !card.IsJoker).ToList();
            if (numberCards.Count == 0)
            {
                return plays;
            }

            CardSuit suit = numberCards[0].Suit;
            if (numberCards.Any(card => card.Suit != suit))
            {
                return plays;
            }

            List<int> rankValues = numberCards
                .Select(card => (int)card.Rank)
                .OrderBy(value => value)
                .ToList();
            if (rankValues.Distinct().Count() != rankValues.Count)
            {
                return plays;
            }

            return CreateSequencePlays(PlayType.Stairs, cards, rankValues, suit);
        }

        // エンペラーとしての解釈を、強い順（一番弱い数字が大きい順）に返す
        private static List<CardPlay> AnalyzeEmperor(IReadOnlyList<Card> cards)
        {
            if (cards.Count != EmperorCardCount)
            {
                return new List<CardPlay>();
            }

            List<Card> numberCards = cards.Where(card => !card.IsJoker).ToList();
            if (
                numberCards.Count == 0
                || numberCards.Select(card => card.Suit).Distinct().Count() != numberCards.Count
            )
            {
                return new List<CardPlay>();
            }

            List<int> rankValues = numberCards
                .Select(card => (int)card.Rank)
                .OrderBy(value => value)
                .ToList();
            if (rankValues.Distinct().Count() != rankValues.Count)
            {
                return new List<CardPlay>();
            }

            return CreateSequencePlays(PlayType.Emperor, cards, rankValues, CardSuit.Joker);
        }

        // 数字が連続する出し方（階段・エンペラー）の解釈を、強い順に返す（並べられなければ空）
        // rankValues: ジョーカー以外のカードの数字（重なりなし、小さい順）。抜けている数字と、余ったジョーカーで端を補う
        private static List<CardPlay> CreateSequencePlays(
            PlayType type,
            IReadOnlyList<Card> cards,
            List<int> rankValues,
            CardSuit stairsSuit
        )
        {
            var plays = new List<CardPlay>();
            int jokerCount = cards.Count - rankValues.Count;
            int lowest = rankValues[0];
            int highest = rankValues[rankValues.Count - 1];
            int gapCount = highest - lowest + 1 - rankValues.Count;
            int extraJokerCount = jokerCount - gapCount;
            if (extraJokerCount < 0)
            {
                return plays;
            }

            // 余ったジョーカーを下側へ伸ばす枚数ごとに 1 つの解釈（残りは上側へ伸ばす）。下側へ伸ばすほど弱い
            for (int downwardCount = 0; downwardCount <= extraJokerCount; downwardCount++)
            {
                int sequenceLowest = lowest - downwardCount;
                int sequenceHighest = highest + extraJokerCount - downwardCount;
                if (sequenceLowest >= LowestRankValue && sequenceHighest <= HighestRankValue)
                {
                    plays.Add(new CardPlay(type, cards, sequenceLowest, stairsSuit));
                }
            }

            return plays;
        }
    }
}
