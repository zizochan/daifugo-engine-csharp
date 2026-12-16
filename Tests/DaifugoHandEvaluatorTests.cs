using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Zizo.Daifugo.Tests
{
    public class DaifugoHandEvaluatorTests
    {
        // 他のプレイヤーの手札にあり得るカードは、あり得るカードから自分の手札と場に出たカードを除いたもの（同じカードは枚数も数える）
        [Test]
        public void GetUnknownCards_RemovesHandAndPlayedCardsFromPossibleCards()
        {
            List<Card> unknownCards = DaifugoHandEvaluator.GetUnknownCards(
                CardNotation.ParseCards("S3 JK"),
                CardNotation.ParseCards("S4"),
                CardNotation.ParseCards("S3 S3 S4 S5 JK JK")
            );

            CollectionAssert.AreEquivalent(CardNotation.ParseCards("S3 S5 JK"), unknownCards);
        }

        // 同じカードが 32 枚ある手札でも見積もれる（以前は、一番弱いカード以外の 31 枚の組み合わせの数 1 << 31 があふれて、手が見つからなかった）
        [Test]
        public void Evaluate_HandlesManySameCards()
        {
            List<Card> hand = CardNotation.ParseCards("S3").Repeat(32);
            var evaluator = new DaifugoHandEvaluator(
                hand,
                CardNotation.ParseCards("S4 H4"),
                isRevolution: false,
                DaifugoRuleSettings.Basic
            );

            DaifugoHandEvaluation evaluation = evaluator.Evaluate(hand);

            Assert.AreEqual(
                32,
                evaluation.ControlPlays.Concat(evaluation.WeakPlays).Sum(play => play.Count)
            );
        }

        // 手札が 64 枚より多い場合は、同じ数字ごとにまとめ、ジョーカーは 1 枚ずつ出すとして見積もる（例外にしない）
        [Test]
        public void Evaluate_GroupsByRank_WhenHandExceedsSearchLimit()
        {
            List<Card> hand = Deck.Create(jokerCount: 2)
                .Concat(CardNotation.ParseCards("S3 H3 D3 C3 S4 H4 D4 C4 S5 H5 D5"))
                .ToList();
            Assert.Greater(hand.Count, DaifugoHandEvaluator.MaxSearchHandCardCount);
            var evaluator = new DaifugoHandEvaluator(
                hand,
                new List<Card>(),
                isRevolution: false,
                DaifugoRuleSettings.Default
            );

            DaifugoHandEvaluation evaluation = evaluator.Evaluate(hand);

            List<CardPlay> plays = evaluation.ControlPlays.Concat(evaluation.WeakPlays).ToList();
            Assert.AreEqual(hand.Count, plays.Sum(play => play.Count));
            Assert.IsTrue(plays.All(play => play.Type == PlayType.Group));
            // 数字 13 種類と、ジョーカー 2 枚を 1 枚ずつ
            Assert.AreEqual(13 + 2, plays.Count);
        }

        // 手札が 64 枚より多い場合も、手札にないカードを渡すと例外
        [Test]
        public void Evaluate_Throws_WhenCardIsNotInLargeHand()
        {
            List<Card> hand = Deck.Create(jokerCount: 0).Repeat(2);
            var evaluator = new DaifugoHandEvaluator(
                hand,
                new List<Card>(),
                isRevolution: false,
                DaifugoRuleSettings.Default
            );

            Assert.Throws<System.ArgumentException>(() =>
                evaluator.Evaluate(CardNotation.ParseCards("JK"))
            );
        }
    }
}
