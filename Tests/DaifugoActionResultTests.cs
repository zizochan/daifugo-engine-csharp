using System.Collections.Generic;
using NUnit.Framework;

namespace Zizo.Daifugo.Tests
{
    public class DaifugoActionResultTests
    {
        private static readonly CardPlay SinglePlay = PlayAnalyzer.Analyze(
            CardNotation.ParseCards("S5")
        )[0];

        // 出したカードも選んだ結果もなければパス
        [Test]
        public void IsPass_IsTrue_WhenNoPlayAndNoResolvedChoice()
        {
            var result = new DaifugoActionResult(
                player: 0,
                play: null,
                events: new DaifugoActionEvent[0],
                nextPlayer: 1
            );

            Assert.IsTrue(result.IsPass);
            Assert.IsNull(result.Play);
        }

        // カードを出した結果はパスではない
        [Test]
        public void IsPass_IsFalse_WhenPlayed()
        {
            var result = new DaifugoActionResult(
                player: 0,
                SinglePlay,
                new DaifugoActionEvent[0],
                nextPlayer: 1
            );

            Assert.IsFalse(result.IsPass);
        }

        // 7 渡しなどで選んだ結果は、出したカードがなくてもパスではない
        [Test]
        public void IsPass_IsFalse_WhenChoiceIsResolved()
        {
            var choice = new DaifugoPendingChoice(
                DaifugoChoiceKind.DiscardCards,
                0,
                1,
                DaifugoGame.NoPlayer
            );
            var result = new DaifugoActionResult(
                player: 0,
                play: null,
                new DaifugoActionEvent[0],
                nextPlayer: 1,
                resolvedChoice: choice,
                chosenCards: CardNotation.ParseCards("S3")
            );

            Assert.IsFalse(result.IsPass);
            Assert.AreSame(choice, result.ResolvedChoice);
            CollectionAssert.AreEqual(CardNotation.ParseCards("S3"), result.ChosenCards);
        }

        // Events は起きた順のまま持ち、Has() と bool のプロパティはそれを見る
        [Test]
        public void Events_KeepOrder_AndAreReadByHasAndProperties()
        {
            var events = new List<DaifugoActionEvent>
            {
                DaifugoActionEvent.EightCut,
                DaifugoActionEvent.PlayerFinished,
                DaifugoActionEvent.FieldCleared,
            };
            var result = new DaifugoActionResult(player: 0, SinglePlay, events, nextPlayer: 1);

            // 渡したリストを後から変えても、結果は変わらない
            events.Add(DaifugoActionEvent.GameOver);

            CollectionAssert.AreEqual(
                new[]
                {
                    DaifugoActionEvent.EightCut,
                    DaifugoActionEvent.PlayerFinished,
                    DaifugoActionEvent.FieldCleared,
                },
                result.Events
            );
            Assert.IsTrue(result.Has(DaifugoActionEvent.EightCut));
            Assert.IsFalse(result.Has(DaifugoActionEvent.RevolutionToggled));
            Assert.IsTrue(result.IsPlayerFinished);
            Assert.IsTrue(result.IsFieldCleared);
            Assert.IsFalse(result.IsGameOver);
        }

        // 省略した値は、プレイヤーなし・空のリスト・null になる
        [Test]
        public void Constructor_UsesEmptyDefaults()
        {
            var result = new DaifugoActionResult(
                player: 0,
                SinglePlay,
                new DaifugoActionEvent[0],
                nextPlayer: 1
            );

            Assert.AreEqual(DaifugoGame.NoPlayer, result.LastPlacePlayer);
            Assert.AreEqual(DaifugoGame.NoPlayer, result.FallenPlayer);
            Assert.IsEmpty(result.FinishedPlayers);
            Assert.IsEmpty(result.SkippedPlayers);
            Assert.IsEmpty(result.ChosenCards);
            Assert.IsEmpty(result.ChosenRanks);
            Assert.IsEmpty(result.BombedCards);
            Assert.IsNull(result.PendingChoice);
            Assert.IsNull(result.ResolvedChoice);
        }

        // ゲームで 8 切りを出すと、8 切りが起きてから場が流れる順で Events に入る
        [Test]
        public void Events_FromGame_AreInOrderOfOccurrence()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new IReadOnlyList<Card>[]
                {
                    CardNotation.ParseCards("S8 S3"),
                    CardNotation.ParseCards("H4"),
                    CardNotation.ParseCards("H5"),
                    CardNotation.ParseCards("H6"),
                },
                startPlayer: 0,
                DaifugoRuleSettings.Basic.With(isEightCutEnabled: true)
            );

            DaifugoActionResult result = game.Play(0, CardNotation.ParseCards("S8"));

            CollectionAssert.AreEqual(
                new[] { DaifugoActionEvent.EightCut, DaifugoActionEvent.FieldCleared },
                result.Events
            );
            Assert.AreEqual(0, result.Player);
            Assert.AreEqual(0, result.NextPlayer);
        }

        // 起きたこと・選んだものなどは読み取り専用で、キャストしても書き換えられない（履歴として共有するため）
        [Test]
        public void Lists_AreReadOnly()
        {
            var result = new DaifugoActionResult(
                player: 0,
                play: SinglePlay,
                events: new[] { DaifugoActionEvent.PlayerFinished },
                nextPlayer: 1,
                finishedPlayers: new[] { 0 },
                skippedPlayers: new[] { 1 },
                chosenCards: CardNotation.ParseCards("S3"),
                chosenRanks: new[] { CardRank.Three },
                bombedCards: new List<IReadOnlyList<Card>> { CardNotation.ParseCards("H3") }
            );

            ReadOnlyAssert.IsReadOnly(result.Events);
            ReadOnlyAssert.IsReadOnly(result.FinishedPlayers);
            ReadOnlyAssert.IsReadOnly(result.SkippedPlayers);
            ReadOnlyAssert.IsReadOnly(result.ChosenCards);
            ReadOnlyAssert.IsReadOnly(result.ChosenRanks);
            ReadOnlyAssert.IsReadOnly(result.BombedCards);
            ReadOnlyAssert.IsReadOnly(result.BombedCards[0]);
        }
    }
}
