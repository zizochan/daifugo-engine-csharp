using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Zizo.Daifugo.Tests
{
    public class CardNotationTests
    {
        // 1 枚のカードは「スート＋数字」、ジョーカーは "JK" で表す
        [TestCase(CardSuit.Spade, CardRank.Three, "S3")]
        [TestCase(CardSuit.Heart, CardRank.Ten, "H10")]
        [TestCase(CardSuit.Diamond, CardRank.Jack, "DJ")]
        [TestCase(CardSuit.Club, CardRank.Two, "C2")]
        public void Format_Card_WritesSuitAndRank(CardSuit suit, CardRank rank, string expected)
        {
            Assert.AreEqual(expected, CardNotation.Format(new Card(suit, rank)));
        }

        [Test]
        public void Format_Joker_WritesJK()
        {
            Assert.AreEqual("JK", CardNotation.Format(Card.Joker));
        }

        // 複数のカードは空白区切りで、渡した順に並べる
        [Test]
        public void Format_Cards_JoinsWithSpace()
        {
            Assert.AreEqual(
                "JK S3 H10",
                CardNotation.Format(new[] { Card.Joker, Card.Parse("S3"), Card.Parse("H10") })
            );
        }

        // カードがなければ空文字列
        [Test]
        public void Format_Cards_ReturnsEmpty_WhenNoCards()
        {
            Assert.AreEqual("", CardNotation.Format(new Card[0]));
        }

        // 山札の全てのカードは、Format() した文字を ParseCards() で読み戻せる
        [Test]
        public void ParseCards_ReadsBackFormattedDeck()
        {
            List<Card> deck = Deck.Create(jokerCount: 2);

            CollectionAssert.AreEqual(deck, CardNotation.ParseCards(CardNotation.Format(deck)));
        }

        // 小文字・タブ・改行も読める
        [Test]
        public void ParseCards_AcceptsLowerCaseAndWhitespace()
        {
            CollectionAssert.AreEqual(
                CardNotation.ParseCards("S3 HT JK D2"),
                CardNotation.ParseCards("s3\tht\r\njk\nd2")
            );
        }

        // 空文字列・空白だけなら空のリスト
        [TestCase("")]
        [TestCase("  \t ")]
        public void ParseCards_ReturnsEmpty_WhenNoCards(string text)
        {
            Assert.IsEmpty(CardNotation.ParseCards(text));
        }

        // 1 枚でも読めないカードがあれば FormatException
        [Test]
        public void ParseCards_Throws_WhenAnyCardIsInvalid()
        {
            Assert.Throws<FormatException>(() => CardNotation.ParseCards("S3 X9 H4"));
        }

        // null は ArgumentNullException
        [Test]
        public void ParseCards_Throws_WhenTextIsNull()
        {
            Assert.Throws<ArgumentNullException>(() => CardNotation.ParseCards(null));
        }
    }
}
