using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Zizo.Daifugo.Tests
{
    public class CardPlayTests
    {
        private static IReadOnlyList<CardPlay> Analyze(string cards)
        {
            return PlayAnalyzer.Analyze(CardNotation.ParseCards(cards));
        }

        // ジョーカーを含まない手・ジョーカーだけの手では、ジョーカーが代わりになっている数字はない
        [TestCase("S5 H5")]
        [TestCase("D5 D6 D7")]
        [TestCase("JK")]
        [TestCase("JK JK")]
        public void JokerRanks_IsEmpty_WithoutSubstitutedJoker(string cards)
        {
            Assert.IsTrue(Analyze(cards).All(play => play.JokerRanks.Count == 0));
        }

        // 複数枚出しでは、ジョーカーはそろえた数字の代わりになる（ジョーカーの枚数だけ）
        [Test]
        public void JokerRanks_ReturnsGroupRank_ForEachJoker()
        {
            CardPlay play = Analyze("S5 JK JK").Single(play => play.Type == PlayType.Group);

            CollectionAssert.AreEqual(new[] { CardRank.Five, CardRank.Five }, play.JokerRanks);
        }

        // 階段では、ジョーカーは抜けている数字の代わりになる（端のジョーカーは補い方ごとに違う）
        [Test]
        public void JokerRanks_ReturnsMissingRanks_ForStairs()
        {
            CollectionAssert.AreEqual(
                new[] { CardRank.Six },
                Analyze("D5 JK D7").Single().JokerRanks
            );

            IReadOnlyList<CardPlay> endPlays = Analyze("D5 D6 JK");
            CollectionAssert.AreEqual(new[] { CardRank.Seven }, endPlays[0].JokerRanks);
            CollectionAssert.AreEqual(new[] { CardRank.Four }, endPlays[1].JokerRanks);
        }

        // エンペラーでも、ジョーカーは抜けている数字の代わりになる
        [Test]
        public void JokerRanks_ReturnsMissingRanks_ForEmperor()
        {
            CardPlay play = Analyze("C6 H7 JK S9").Single(play => play.Type == PlayType.Emperor);

            CollectionAssert.AreEqual(new[] { CardRank.Eight }, play.JokerRanks);
        }

        // ジョーカーを 1 枚でも含めば ContainsJoker（ジョーカーだけの手も含む）
        [TestCase("S5 H5", false)]
        [TestCase("S5 JK", true)]
        [TestCase("D5 JK D7", true)]
        [TestCase("JK", true)]
        public void ContainsJoker_IsTrue_WhenAnyCardIsJoker(string cards, bool expected)
        {
            Assert.AreEqual(expected, Analyze(cards).First().ContainsJoker);
        }

        // 出し方のキーは、同じカードでもジョーカーの補い方（強さ）が違えば別になる
        [Test]
        public void Key_DiffersByJokerReading()
        {
            IReadOnlyList<CardPlay> plays = Analyze("D5 D6 JK");

            Assert.AreEqual(2, plays.Count);
            Assert.AreNotEqual(plays[0].Key, plays[1].Key);
            Assert.AreEqual(plays[0].Key, Analyze("JK D6 D5")[0].Key);
        }

        // 出すカードは読み取り専用で、キャストしても書き換えられない
        [Test]
        public void Cards_IsReadOnly()
        {
            ReadOnlyAssert.IsReadOnly(Analyze("S5 H5")[0].Cards);
        }
    }
}
