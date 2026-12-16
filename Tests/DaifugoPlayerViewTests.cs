using System.Collections.Generic;
using NUnit.Framework;

namespace Zizo.Daifugo.Tests
{
    public class DaifugoPlayerViewTests
    {
        // 前のゲームの結果（身分）は公開情報なので、CPU に見せる情報に含める（1 ゲーム目は null）
        [Test]
        public void Create_IncludesPreviousResult()
        {
            var random = new DefaultRandomSource(seed: 1);
            DaifugoGame firstGame = DaifugoGame.StartFirstGame(DaifugoRuleSettings.Basic, random);
            var previousResult = new DaifugoGameResult(new[] { 2, 0, 3, 1 });
            DaifugoGame nextGame = DaifugoGame.StartNextGame(
                previousResult,
                DaifugoRuleSettings.Basic,
                random
            );

            Assert.IsNull(DaifugoPlayerView.Create(firstGame, 0).PreviousResult);
            Assert.AreSame(previousResult, DaifugoPlayerView.Create(nextGame, 0).PreviousResult);
        }

        // パスしたプレイヤーは公開情報なので、CPU に見せる
        [Test]
        public void Create_CopiesPassedPlayers()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[]
                {
                    CardNotation.ParseCards("S3 S4"),
                    CardNotation.ParseCards("S5 S6"),
                    CardNotation.ParseCards("S7 S8"),
                },
                0,
                DaifugoRuleSettings.Basic.With(isPassLockoutEnabled: true)
            );
            game.Play(0, CardNotation.ParseCards("S3"));
            game.Pass(1);

            CollectionAssert.AreEqual(new[] { 1 }, DaifugoPlayerView.Create(game, 2).PassedPlayers);
        }

        // 数字縛り・手番の向きは公開情報なので見せる。選ぶのを待っていることは、選ぶプレイヤーにだけ見せる
        [Test]
        public void Create_IncludesNumberLockTurnOrderAndOwnPendingChoice()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[]
                {
                    CardNotation.ParseCards("S5 S7 S3"),
                    CardNotation.ParseCards("S6 S8"),
                    CardNotation.ParseCards("D4 D9"),
                },
                0,
                DaifugoRuleSettings.Basic.With(
                    isNumberLockEnabled: true,
                    isSevenPassEnabled: true,
                    isNineReverseEnabled: true
                )
            );
            game.Play(0, CardNotation.ParseCards("S5"));
            game.Play(1, CardNotation.ParseCards("S6"));
            game.Pass(2);
            game.Play(0, CardNotation.ParseCards("S7"));

            DaifugoPlayerView chooserView = DaifugoPlayerView.Create(game, 0);
            DaifugoPlayerView otherView = DaifugoPlayerView.Create(game, 1);

            Assert.AreEqual(CardRank.Seven, chooserView.LockedRank);
            Assert.AreEqual(CardRank.Seven, chooserView.PlayContext.LockedRank);
            Assert.IsFalse(chooserView.IsTurnOrderReversed);
            Assert.AreSame(game.PendingChoice, chooserView.PendingChoice);
            Assert.IsNull(otherView.PendingChoice);
        }

        // 反則上がりしたプレイヤーは公開情報なので、CPU に見せる
        [Test]
        public void Create_CopiesForbiddenFinishPlayers()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[]
                {
                    CardNotation.ParseCards("S2"),
                    CardNotation.ParseCards("S5 S6"),
                    CardNotation.ParseCards("D7 D9"),
                },
                0,
                DaifugoRuleSettings.Basic.With(isForbiddenFinishEnabled: true)
            );
            game.Play(0, CardNotation.ParseCards("S2"));

            CollectionAssert.AreEqual(
                new[] { 0 },
                DaifugoPlayerView.Create(game, 1).ForbiddenFinishPlayers
            );
        }

        // カード交換は、自分が渡した・受け取った分だけ見せる（他のプレイヤーどうしの交換は見せない）
        [Test]
        public void Create_IncludesOnlyOwnExchangeRecords()
        {
            // 大富豪: 2、富豪: 0、貧民: 3、大貧民: 1
            DaifugoGame game = DaifugoGame.StartNextGame(
                new DaifugoGameResult(new[] { 2, 0, 3, 1 }),
                DaifugoRuleSettings.Basic,
                new DefaultRandomSource(seed: 1)
            );

            DaifugoPlayerView daihinminView = DaifugoPlayerView.Create(game, 1);
            Assert.AreEqual(1, daihinminView.ExchangeRecords.Count);
            Assert.AreEqual(2, daihinminView.ExchangeRecords[0].Receiver);

            DaifugoPlayerView fugoView = DaifugoPlayerView.Create(game, 0);
            Assert.AreEqual(1, fugoView.ExchangeRecords.Count);
            Assert.AreEqual(3, fugoView.ExchangeRecords[0].Giver);
        }

        // 履歴は公開情報だが、7 渡しで渡したカードは、渡したプレイヤーと受け取ったプレイヤーにしか見せない
        [Test]
        public void Create_HidesGivenCardsFromOthersInHistory()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[]
                {
                    CardNotation.ParseCards("S7 S3 SK"),
                    CardNotation.ParseCards("D4 D5"),
                    CardNotation.ParseCards("C4 C5"),
                },
                0,
                DaifugoRuleSettings.Basic.With(isSevenPassEnabled: true)
            );
            game.Play(0, CardNotation.ParseCards("S7"));
            game.GiveCards(0, CardNotation.ParseCards("S3"));

            IReadOnlyList<Card> given = CardNotation.ParseCards("S3");
            CollectionAssert.AreEqual(
                given,
                DaifugoPlayerView.Create(game, 0).History[1].ChosenCards
            );
            CollectionAssert.AreEqual(
                given,
                DaifugoPlayerView.Create(game, 1).History[1].ChosenCards
            );

            DaifugoPlayerView otherView = DaifugoPlayerView.Create(game, 2);
            Assert.AreEqual(2, otherView.History.Count);
            Assert.AreEqual(DaifugoChoiceKind.GiveCards, otherView.History[1].ResolvedChoice.Kind);
            Assert.AreEqual(0, otherView.History[1].ChosenCards.Count);
            CollectionAssert.AreEqual(given, game.History[1].ChosenCards);
        }

        // 見せる情報のリストは読み取り専用で、キャストしても書き換えられない
        [Test]
        public void Lists_AreReadOnly()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[] { CardNotation.ParseCards("S3 S4"), CardNotation.ParseCards("H5 H6") },
                startPlayer: 0,
                DaifugoRuleSettings.Basic
            );
            game.Play(0, CardNotation.ParseCards("S3"));
            DaifugoPlayerView view = DaifugoPlayerView.Create(game, 1);

            ReadOnlyAssert.IsReadOnly(view.Hand);
            ReadOnlyAssert.IsReadOnly(view.HandCounts);
            ReadOnlyAssert.IsReadOnly(view.FinishOrder);
            ReadOnlyAssert.IsReadOnly(view.PlayedCards);
            ReadOnlyAssert.IsReadOnly(view.LegalPlays);
            ReadOnlyAssert.IsReadOnly(view.LockedSuits);
            ReadOnlyAssert.IsReadOnly(view.PassedPlayers);
            ReadOnlyAssert.IsReadOnly(view.ForbiddenFinishPlayers);
            ReadOnlyAssert.IsReadOnly(view.ExchangeRecords);
            ReadOnlyAssert.IsReadOnly(view.History);
        }
    }
}
