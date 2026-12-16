using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Zizo.Daifugo.Tests
{
    public class DeckTests
    {
        // 1 スートの数字のカードの枚数（3〜2）
        private const int CardCountPerSuit = 13;

        // 52 枚の数字のカードは、4 スート × 3〜2 の 13 枚が 1 枚ずつ
        [Test]
        public void Create_ContainsEveryNumberCardOnce()
        {
            List<Card> numberCards = Deck.Create(jokerCount: 0);

            Assert.AreEqual(52, numberCards.Count);
            Assert.AreEqual(52, numberCards.Distinct().Count());
            foreach (
                CardSuit suit in new[]
                {
                    CardSuit.Spade,
                    CardSuit.Heart,
                    CardSuit.Diamond,
                    CardSuit.Club,
                }
            )
            {
                Assert.AreEqual(CardCountPerSuit, numberCards.Count(card => card.Suit == suit));
            }
        }

        // ジョーカーは指定した枚数だけ入る（省略時は 1 枚）
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void Create_AddsJokers(int jokerCount)
        {
            List<Card> deck = Deck.Create(jokerCount);

            Assert.AreEqual(52 + jokerCount, deck.Count);
            Assert.AreEqual(jokerCount, deck.Count(card => card.IsJoker));
        }

        [Test]
        public void Create_AddsDefaultJokerCount_WhenOmitted()
        {
            Assert.AreEqual(Deck.DefaultJokerCount, Deck.Create().Count(card => card.IsJoker));
        }

        // ジョーカーの枚数が負なら例外
        [Test]
        public void Create_Throws_WhenJokerCountIsNegative()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Deck.Create(-1));
        }

        // シャッフルしても、カードの組み合わせは変わらない
        [Test]
        public void Shuffle_KeepsSameCards()
        {
            List<Card> deck = Deck.Create();

            Deck.Shuffle(deck, new DefaultRandomSource(seed: 1));

            CollectionAssert.AreEquivalent(Deck.Create(), deck);
            CollectionAssert.AreNotEqual(Deck.Create(), deck);
        }

        // 同じシードなら同じ順になる（結果を固定できる）
        [Test]
        public void Shuffle_IsDeterministic_WithSameSeed()
        {
            List<Card> first = Deck.Create();
            List<Card> second = Deck.Create();

            Deck.Shuffle(first, new DefaultRandomSource(seed: 42));
            Deck.Shuffle(second, new DefaultRandomSource(seed: 42));

            CollectionAssert.AreEqual(first, second);
        }

        // 0 枚・1 枚でも例外にならない
        [Test]
        public void Shuffle_AcceptsEmptyAndSingleCard()
        {
            var random = new DefaultRandomSource(seed: 1);
            var single = new List<Card> { Card.Joker };

            Assert.DoesNotThrow(() => Deck.Shuffle(new List<Card>(), random));
            Deck.Shuffle(single, random);
            CollectionAssert.AreEqual(new[] { Card.Joker }, single);
        }

        // null は ArgumentNullException
        [Test]
        public void Shuffle_Throws_WhenArgumentIsNull()
        {
            Assert.Throws<ArgumentNullException>(() =>
                Deck.Shuffle(null, new DefaultRandomSource(seed: 1))
            );
            Assert.Throws<ArgumentNullException>(() => Deck.Shuffle(Deck.Create(), null));
        }
    }
}
