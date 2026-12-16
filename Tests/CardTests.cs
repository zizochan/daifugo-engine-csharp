using System;
using System.Linq;
using NUnit.Framework;

namespace Zizo.Daifugo.Tests
{
    public class CardTests
    {
        // 文字で表したカードは、Parse() で読み戻せる
        [TestCase("S3")]
        [TestCase("H10")]
        [TestCase("DJ")]
        [TestCase("CQ")]
        [TestCase("SK")]
        [TestCase("HA")]
        [TestCase("D2")]
        [TestCase("JK")]
        public void ToString_CanBeParsedBack(string text)
        {
            Card card = Card.Parse(text);

            Assert.AreEqual(text, card.ToString());
        }

        // 10 は "T" でも読める
        [Test]
        public void Parse_AcceptsTForTen()
        {
            Assert.AreEqual(new Card(CardSuit.Spade, CardRank.Ten), Card.Parse("ST"));
        }

        // 読めない文字は FormatException
        [TestCase("")]
        [TestCase("X3")]
        [TestCase("S1")]
        [TestCase("S11")]
        public void Parse_ThrowsFormatException_ForInvalidText(string text)
        {
            Assert.Throws<FormatException>(() => Card.Parse(text));
        }

        // 3 が最弱、2 が最強、ジョーカーはさらに強い
        [Test]
        public void Strength_OrdersFromThreeToTwoThenJoker()
        {
            Assert.Less(Card.Parse("S3").Strength, Card.Parse("SK").Strength);
            Assert.Less(Card.Parse("SK").Strength, Card.Parse("SA").Strength);
            Assert.Less(Card.Parse("SA").Strength, Card.Parse("S2").Strength);
            Assert.Less(Card.Parse("S2").Strength, Card.Joker.Strength);
        }

        // 数字の一覧は 3〜2 の 13 種類で、弱い順。外から書き換えられない
        [Test]
        public void NumberRanks_ListsThreeToTwoInStrengthOrder()
        {
            Assert.AreEqual(13, Card.NumberRanks.Count);
            Assert.AreEqual(CardRank.Three, Card.NumberRanks[0]);
            Assert.AreEqual(CardRank.Two, Card.NumberRanks[Card.NumberRanks.Count - 1]);
            CollectionAssert.IsOrdered(Card.NumberRanks);
            Assert.IsTrue(Card.NumberRanks.All(Card.IsNumberRank));
            Assert.IsNotInstanceOf<CardRank[]>(Card.NumberRanks);
        }

        // 空白区切りで複数のカードを読める
        [Test]
        public void ParseCards_ReadsSpaceSeparatedCards()
        {
            CollectionAssert.AreEqual(
                new[] { Card.Parse("S3"), Card.Parse("H3"), Card.Joker },
                CardNotation.ParseCards(" S3  H3 JK ")
            );
        }

        // 山札は 52 枚＋ジョーカー
        [Test]
        public void DeckCreate_Returns52CardsPlusJokers()
        {
            Assert.AreEqual(53, Deck.Create().Count);
            Assert.AreEqual(54, Deck.Create(jokerCount: 2).Count);
            Assert.AreEqual(52, Deck.Create(jokerCount: 0).Count);
        }
    }
}
