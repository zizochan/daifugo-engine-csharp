using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Zizo.Daifugo.Tests
{
    public class DeckExtensionsTests
    {
        private static List<Card> Cards(string text)
        {
            return CardNotation.ParseCards(text);
        }

        // Repeat は山札を指定した組数分つなげる（元のリストは変えない）
        [Test]
        public void Repeat_ConcatenatesCards()
        {
            List<Card> cards = Cards("S3 JK");

            CollectionAssert.AreEqual(Cards("S3 JK S3 JK S3 JK"), cards.Repeat(3));
            CollectionAssert.IsEmpty(cards.Repeat(0));
            CollectionAssert.AreEqual(Cards("S3 JK"), cards);
            Assert.AreEqual(106, Deck.Create().Repeat(2).Count);
            Assert.Throws<ArgumentOutOfRangeException>(() => cards.Repeat(-1));
        }

        // AddCards はカードを後ろに足す（同じカードを何枚でも足せる）
        [Test]
        public void AddCards_AppendsCards()
        {
            CollectionAssert.AreEqual(Cards("S3 H4 JK"), Cards("S3").AddCards(Cards("H4 JK")));
            CollectionAssert.AreEqual(Cards("S3 JK JK JK"), Cards("S3").AddCards(Card.Joker, 3));
            Assert.AreEqual(10, Deck.Create().AddCards(Card.Joker, 9).Count(card => card.IsJoker));
            Assert.Throws<ArgumentOutOfRangeException>(() => Cards("S3").AddCards(Card.Joker, -1));
        }

        // RemoveCards は指定した枚数だけ除く（同じカードが他にあれば残る。LINQ の Except と違う）
        [Test]
        public void RemoveCards_RemovesOnlySpecifiedCount()
        {
            List<Card> twoDecks = Deck.Create().Repeat(2);

            List<Card> removed = twoDecks.RemoveCards(Cards("S3"));

            Assert.AreEqual(105, removed.Count);
            Assert.AreEqual(1, removed.Count(card => card == Card.Parse("S3")));
            CollectionAssert.AreEqual(
                Cards("H4"),
                Cards("S3 H4 S3").RemoveCards(Card.Parse("S3"), 2)
            );
        }

        // RemoveCards で、ない（足りない）カードを除こうとすると例外
        [Test]
        public void RemoveCards_Throws_WhenCardIsMissing()
        {
            Assert.Throws<ArgumentException>(() => Cards("S3").RemoveCards(Cards("H4")));
            Assert.Throws<ArgumentException>(() => Cards("S3").RemoveCards(Card.Parse("S3"), 2));
        }

        // RemoveRandom は指定した枚数をランダムに除く（残りは元のカードの一部。同じシードなら同じ結果）
        [Test]
        public void RemoveRandom_RemovesCountCards()
        {
            List<Card> deck = Deck.Create();

            List<Card> first = deck.RemoveRandom(10, new DefaultRandomSource(seed: 1));
            List<Card> second = deck.RemoveRandom(10, new DefaultRandomSource(seed: 1));

            Assert.AreEqual(43, first.Count);
            CollectionAssert.IsSubsetOf(first, deck);
            CollectionAssert.AreEqual(first, second);
            Assert.AreEqual(53, deck.Count);
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                deck.RemoveRandom(54, new DefaultRandomSource(seed: 1))
            );
        }
    }
}
