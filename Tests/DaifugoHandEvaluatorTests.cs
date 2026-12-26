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

        // 勝ち切るまでの一番少ない手数。勝ち切れる分け方がなければ null
        // （8 は場を流せる手。4・5・9 は返される手なので、最後の 1 手にだけ使える）
        [TestCase("H8 C8 C9", 2)]
        [TestCase("H8 C8 C9 D9", 2)]
        [TestCase("C9", 1)]
        [TestCase("H8 C4 C5", null)]
        // 8 で上がると反則上がりになるので、8 だけでは勝ち切れない
        [TestCase("H8 C8", null)]
        // 革命になる手（8 の 4 枚出し）は途中で使わず、分けて出す
        [TestCase("S8 H8 D8 C8 C9", 3)]
        public void FindMinWinOutPlayCount_ReturnsFewestPlays(string handText, int? expected)
        {
            List<Card> hand = CardNotation.ParseCards(handText);
            var evaluator = new DaifugoHandEvaluator(
                hand,
                DaifugoHandEvaluator.GetUnknownCards(hand, new List<Card>(), Deck.Create()),
                isRevolution: false,
                DaifugoRuleSettings.Default
            );

            Assert.AreEqual(expected, evaluator.FindMinWinOutPlayCount(hand));
        }

        // 禁止上がりが有効なら、禁止のカードだけの手札は、どの分け方よりも重く見積もる（後で反則上がりになるため）
        [Test]
        public void Evaluate_AddsCost_WhenOnlyForbiddenCardsRemain()
        {
            List<Card> hand = CardNotation.ParseCards("S2 S5");
            List<Card> unknownCards = CardNotation.ParseCards("H3 H4 H6 HA");
            var enabled = new DaifugoHandEvaluator(
                hand,
                unknownCards,
                isRevolution: false,
                DaifugoRuleSettings.Basic.With(isForbiddenFinishEnabled: true)
            );
            var disabled = new DaifugoHandEvaluator(
                hand,
                unknownCards,
                isRevolution: false,
                DaifugoRuleSettings.Basic
            );
            List<Card> onlyTwo = CardNotation.ParseCards("S2");
            List<Card> onlyFive = CardNotation.ParseCards("S5");

            Assert.Greater(enabled.Evaluate(onlyTwo).Cost, enabled.Evaluate(onlyFive).Cost);
            Assert.Less(disabled.Evaluate(onlyTwo).Cost, disabled.Evaluate(onlyFive).Cost);
            // 空の手札（上がった後）は重くしない
            Assert.AreEqual(0, enabled.Evaluate(new List<Card>()).Cost);
        }

        // 手札に残っているジョーカーは、1 枚ごとに JokerHoldCost だけ軽く見積もる（早いうちに使わないように）
        [Test]
        public void Evaluate_SubtractsJokerHoldCost_ForEachJoker()
        {
            List<Card> hand = CardNotation.ParseCards("S2 JK");
            var evaluator = new DaifugoHandEvaluator(
                hand,
                new List<Card>(),
                isRevolution: false,
                DaifugoRuleSettings.Basic
            );

            // 誰も返せない手（ControlPlayCost）は、S2 と JK のどちらでも同じだが、JK には JokerHoldCost が加わる
            Assert.AreEqual(
                evaluator.Evaluate(CardNotation.ParseCards("S2")).Cost
                    + DaifugoHandEvaluator.JokerHoldCost,
                evaluator.Evaluate(CardNotation.ParseCards("JK")).Cost,
                1e-9
            );
        }

        // 返される手の重さには、他のプレイヤーの手に返す時の使いやすさも入る
        // 自分から出した時に返せる強さの種類が同じなら、弱い手（返す時に使いにくい手）ほど重い
        [Test]
        public void Evaluate_WeakerPlayIsHeavier_WhenReturnedEqually()
        {
            List<Card> hand = CardNotation.ParseCards("S5 S9");
            // S5 も S9 も、10・J の 2 種類で返される
            var evaluator = new DaifugoHandEvaluator(
                hand,
                CardNotation.ParseCards("H10 HJ"),
                isRevolution: false,
                DaifugoRuleSettings.Basic
            );

            Assert.Greater(
                evaluator.Evaluate(CardNotation.ParseCards("S5")).Cost,
                evaluator.Evaluate(CardNotation.ParseCards("S9")).Cost
            );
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

        // 偶奇場: 返す手は同じ偶奇に限るので、奇数で最強の A は、2 が残っていても返されない
        [TestCase(false, false)]
        [TestCase(true, true)]
        public void IsUnbeatable_ConsidersOnlySameParity(bool isParityFieldEnabled, bool expected)
        {
            IReadOnlyList<Card> hand = CardNotation.ParseCards("SA");
            var evaluator = new DaifugoHandEvaluator(
                hand,
                CardNotation.ParseCards("S2 HK"),
                isRevolution: false,
                DaifugoRuleSettings.Basic.With(isParityFieldEnabled: isParityFieldEnabled)
            );

            Assert.AreEqual(
                expected,
                evaluator.IsUnbeatable(
                    PlayAnalyzer.Analyze(hand)[0],
                    isReversed: false,
                    lockedSuits: null
                )
            );
        }
    }
}
