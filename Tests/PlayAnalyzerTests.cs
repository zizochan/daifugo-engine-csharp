using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Zizo.Daifugo.Tests
{
    public class PlayAnalyzerTests
    {
        private static IReadOnlyList<CardPlay> Analyze(string cards)
        {
            return PlayAnalyzer.Analyze(CardNotation.ParseCards(cards));
        }

        // 同じ数字のカードは Group
        [TestCase("S5", 1)]
        [TestCase("S5 H5", 2)]
        [TestCase("S5 H5 D5", 3)]
        [TestCase("S5 H5 D5 C5", 4)]
        public void Analyze_ReturnsGroup_ForSameRank(string cards, int expectedCount)
        {
            IReadOnlyList<CardPlay> plays = Analyze(cards);

            Assert.AreEqual(1, plays.Count);
            Assert.AreEqual(PlayType.Group, plays[0].Type);
            Assert.AreEqual(expectedCount, plays[0].Count);
            Assert.AreEqual((int)CardRank.Five, plays[0].Strength);
        }

        // ジョーカーは同じ数字の代わりになる
        [Test]
        public void Analyze_JokerSubstitutesInGroup()
        {
            IReadOnlyList<CardPlay> plays = Analyze("S9 JK");

            Assert.AreEqual(1, plays.Count);
            Assert.AreEqual(PlayType.Group, plays[0].Type);
            Assert.AreEqual((int)CardRank.Nine, plays[0].Strength);
        }

        // ジョーカーの 1 枚出しは最強
        [Test]
        public void Analyze_SingleJoker_HasJokerStrength()
        {
            IReadOnlyList<CardPlay> plays = Analyze("JK");

            Assert.AreEqual(1, plays.Count);
            Assert.AreEqual(Card.JokerStrength, plays[0].Strength);
            Assert.IsTrue(plays[0].IsJokerOnly);
        }

        // 同じスートで連続する 3 枚以上は Stairs
        [Test]
        public void Analyze_ReturnsStairs_ForConsecutiveSameSuit()
        {
            IReadOnlyList<CardPlay> plays = Analyze("H7 H5 H6");

            Assert.AreEqual(1, plays.Count);
            Assert.AreEqual(PlayType.Stairs, plays[0].Type);
            Assert.AreEqual(CardRank.Five, plays[0].LowestRank);
            Assert.AreEqual(CardRank.Seven, plays[0].HighestRank);
            Assert.AreEqual(CardSuit.Heart, plays[0].StairsSuit);
        }

        // K-A-2 も階段になる
        [Test]
        public void Analyze_ReturnsStairs_UpToTwo()
        {
            IReadOnlyList<CardPlay> plays = Analyze("SK SA S2");

            Assert.AreEqual(1, plays.Count);
            Assert.AreEqual(CardRank.Two, plays[0].HighestRank);
        }

        // ジョーカーは階段の抜けた数字の代わりになる
        [Test]
        public void Analyze_JokerFillsGapInStairs()
        {
            IReadOnlyList<CardPlay> plays = Analyze("C3 JK C5");

            Assert.AreEqual(1, plays.Count);
            Assert.AreEqual(PlayType.Stairs, plays[0].Type);
            Assert.AreEqual(CardRank.Three, plays[0].LowestRank);
        }

        // 端のジョーカーは上側・下側のどちらにも補えるので、補い方ごとに強い順で返す（3 より下・2 より上には伸ばせない）
        [TestCase("D5 D6 JK", new[] { CardRank.Five, CardRank.Four })]
        [TestCase("D6 JK JK", new[] { CardRank.Six, CardRank.Five, CardRank.Four })]
        [TestCase("DA D2 JK", new[] { CardRank.King })]
        [TestCase("D3 D4 JK", new[] { CardRank.Three })]
        [TestCase("D3 JK D5", new[] { CardRank.Three })] // 抜けを埋めるだけなら 1 通り
        public void Analyze_ReturnsEachJokerPlacementInStairs(
            string cards,
            CardRank[] expectedLowestRanks
        )
        {
            IReadOnlyList<CardPlay> plays = Analyze(cards);

            CollectionAssert.AreEqual(
                expectedLowestRanks,
                plays.Where(play => play.Type == PlayType.Stairs).Select(play => play.LowestRank)
            );
        }

        // 出せない組み合わせ
        [TestCase("")]
        [TestCase("S3 S4")] // 2 枚の連番は階段にならない
        [TestCase("S3 H4")] // 数字もスートも違う
        [TestCase("S3 S4 H5")] // スートが違う階段
        [TestCase("S3 S5 S7")] // 抜けが多すぎる
        [TestCase("S3 S3 S4")] // 同じ数字を含む階段
        [TestCase("S3 S5 S7 JK")] // ジョーカー 1 枚では抜けを埋めきれない
        public void Analyze_ReturnsEmpty_ForInvalidCombination(string cards)
        {
            CollectionAssert.IsEmpty(Analyze(cards));
        }

        // エンペラー: スートが全て違う、数字が連続する 4 枚
        [Test]
        public void Analyze_ReturnsEmperor_ForFourConsecutiveRanksOfDifferentSuits()
        {
            IReadOnlyList<CardPlay> plays = Analyze("C6 H7 D8 S9");

            Assert.AreEqual(1, plays.Count);
            Assert.AreEqual(PlayType.Emperor, plays[0].Type);
            Assert.AreEqual(CardRank.Six, plays[0].LowestRank);
            Assert.AreEqual(CardRank.Nine, plays[0].HighestRank);
            Assert.AreEqual(CardSuit.Joker, plays[0].StairsSuit);
        }

        // スートが重なる・数字が連続しない・4 枚でない場合はエンペラーにならない
        [TestCase("C6 H7 D8 C9")]
        [TestCase("C6 H7 D8 S10")]
        [TestCase("C6 H7 D8")]
        [TestCase("C6 H7 D8 S9 C10")]
        public void Analyze_ReturnsNoEmperor_WhenNotEmperor(string cards)
        {
            Assert.IsFalse(Analyze(cards).Any(play => play.Type == PlayType.Emperor));
        }

        // エンペラーのジョーカーは、抜けている数字の代わりになる。端のジョーカーは上側・下側のどちらにも補える（強い順）
        [Test]
        public void Analyze_ReturnsEmperor_WithJoker()
        {
            IReadOnlyList<CardPlay> middle = Analyze("C6 H7 JK S9");
            Assert.AreEqual(1, middle.Count);
            Assert.AreEqual(PlayType.Emperor, middle[0].Type);
            Assert.AreEqual(CardRank.Six, middle[0].LowestRank);

            IReadOnlyList<CardPlay> end = Analyze("C6 H7 D8 JK");
            CollectionAssert.AreEqual(
                new[] { CardRank.Six, CardRank.Five },
                end.Select(play => play.LowestRank)
            );
            Assert.IsTrue(end.All(play => play.Type == PlayType.Emperor));
        }
    }
}
