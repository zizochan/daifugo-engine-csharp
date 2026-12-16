using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Zizo.Daifugo.Tests
{
    public class DaifugoCpuStrategyTests
    {
        private const int PlayerCount = 4;
        private const int MaxActionCount = 1000;

        private static DaifugoPlayerView CreateView(string hand, string field)
        {
            return CreateView(hand, field, DaifugoRuleSettings.Basic);
        }

        private static DaifugoPlayerView CreateView(
            string hand,
            string field,
            DaifugoRuleSettings settings,
            bool isRevolution = false,
            bool isElevenBack = false,
            IReadOnlyList<int> otherHandCounts = null,
            DaifugoGameResult previousResult = null,
            string playedCards = null
        )
        {
            List<Card> handCards = CardNotation.ParseCards(hand);
            CardPlay fieldPlay =
                field == null
                    ? null
                    : PlayAnalyzer.Analyze(CardNotation.ParseCards(field)).Single();
            return new DaifugoPlayerView(
                player: 0,
                handCards,
                fieldPlay,
                fieldPlayer: fieldPlay == null ? DaifugoGame.NoPlayer : 1,
                handCounts: new[] { handCards.Count }
                    .Concat(otherHandCounts ?? new[] { 10, 10, 10 })
                    .ToList(),
                finishOrder: new int[0],
                playedCards: playedCards == null
                    ? new Card[0]
                    : CardNotation.ParseCards(playedCards),
                DaifugoRules.GetLegalPlays(
                    handCards,
                    new DaifugoPlayContext(settings, fieldPlay, isRevolution != isElevenBack)
                ),
                canPass: fieldPlay != null,
                settings,
                isRevolution,
                isElevenBack: isElevenBack,
                previousResult: previousResult
            );
        }

        // 出し切れるなら出す
        [Test]
        public void ChoosePlay_FinishesWhenPossible()
        {
            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(CreateView("S9 H9", null));

            Assert.AreEqual(2, play.Count);
        }

        // 場が空の時は、弱い手を出す（同じ強さなら枚数の多い手）
        [Test]
        public void ChoosePlay_LeadsWeakestPlayWithMostCards()
        {
            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(CreateView("S4 H4 S8 SK D2", null));

            CollectionAssert.AreEqual(CardNotation.ParseCards("S4 H4"), play.Cards);
        }

        // 手札が多いうちは、ジョーカーを使う手しかなければパスする
        [Test]
        public void ChoosePlay_PassesInsteadOfUsingJoker_WhenHandIsLarge()
        {
            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(CreateView("S3 S4 S5 H7 JK", "S2"));

            Assert.IsNull(play);
        }

        // 出せる手がなければパス
        [Test]
        public void ChoosePlay_Passes_WhenNoLegalPlays()
        {
            Assert.IsNull(new DaifugoCpuStrategy().ChoosePlay(CreateView("S3 S4", "S2")));
        }

        // 交換では弱いカードを渡す
        [Test]
        public void ChooseExchangeCards_ReturnsWeakestCards()
        {
            IReadOnlyList<Card> cards = new DaifugoCpuStrategy().ChooseExchangeCards(
                CreateView("JK S2 H3 D9 C4", null, DaifugoRuleSettings.Default),
                2
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards("H3 C4"), cards);
        }

        // カード交換中のゲームから作った view で、渡すカードを手札から指定の枚数だけ選べる
        [Test]
        public void ChooseExchangeCards_ChoosesFromViewDuringExchange()
        {
            var cpu = new DaifugoCpuStrategy();
            DaifugoGame game = DaifugoGame.StartNextGame(
                new DaifugoGameResult(new[] { 2, 0, 3, 1 }),
                DaifugoRuleSettings.Default,
                new DefaultRandomSource(seed: 1)
            );
            Assert.AreEqual(DaifugoPhase.Exchanging, game.Phase);

            foreach (DaifugoExchangeRequest request in game.PendingExchanges.ToList())
            {
                IReadOnlyList<Card> hand = game.GetHand(request.Giver);
                IReadOnlyList<Card> cards = cpu.ChooseExchangeCards(
                    DaifugoPlayerView.Create(game, request.Giver),
                    request.CardCount
                );

                Assert.AreEqual(request.CardCount, cards.Count);
                Assert.IsTrue(DaifugoRules.ContainsAll(hand, cards));
                game.GiveExchangeCards(request.Giver, cards);
            }

            Assert.AreEqual(DaifugoPhase.Playing, game.Phase);
        }

        // カード交換で受け取って手札が 64 枚を超えても、渡すカードを選べ、そのまま最後まで遊べる
        // （以前は、手札の見積もりがビットで表せる 64 枚を超えると例外になった）
        [Test]
        public void ChooseExchangeCards_Chooses_WhenHandExceedsSearchLimit()
        {
            var cpu = new DaifugoCpuStrategy();
            const int ExchangeCardCount = 10;
            DaifugoRuleSettings settings = DaifugoRuleSettings.Default.With(
                playerCount: 2,
                deck: Deck.Create(jokerCount: 4).Repeat(2),
                daifugoExchangeCardCount: ExchangeCardCount
            );
            DaifugoGame game = DaifugoGame.StartNextGame(
                new DaifugoGameResult(new[] { 0, 1 }),
                settings,
                new DefaultRandomSource(seed: 1)
            );
            DaifugoExchangeRequest request = game.FindPendingExchange(0);
            Assert.Greater(game.GetHand(0).Count, DaifugoHandEvaluator.MaxSearchHandCardCount);

            IReadOnlyList<Card> cards = cpu.ChooseExchangeCards(
                DaifugoPlayerView.Create(game, 0),
                request.CardCount
            );

            Assert.AreEqual(ExchangeCardCount, cards.Count);
            Assert.IsTrue(DaifugoRules.ContainsAll(game.GetHand(0), cards));
            game.GiveExchangeCards(0, cards);
            Assert.AreEqual(DaifugoPhase.Playing, game.Phase);
        }

        // view が null なら例外
        [Test]
        public void ChooseExchangeCards_Throws_WhenViewIsNull()
        {
            Assert.Throws<ArgumentNullException>(() =>
                new DaifugoCpuStrategy().ChooseExchangeCards(null, 1)
            );
        }

        // CPU 同士で、カード交換を含めて複数ゲームを最後まで遊べる
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void CpuOnlyGames_RunToTheEnd(int seed)
        {
            RunCpuOnlyGames(seed, DaifugoRuleSettings.Default.With(playerCount: PlayerCount));
        }

        // 人数・ジョーカーの枚数を変えても、CPU 同士で複数ゲームを最後まで遊べる
        [TestCase(1, 2, 0)]
        [TestCase(2, 3, 0)]
        [TestCase(3, 5, 2)]
        [TestCase(4, 6, 2)]
        [TestCase(5, 6, 0)]
        public void CpuOnlyGames_RunToTheEnd_WithSettings(int seed, int playerCount, int jokerCount)
        {
            RunCpuOnlyGames(
                seed,
                DaifugoRuleSettings.Default.With(
                    playerCount: playerCount,
                    deck: Deck.Create(jokerCount)
                )
            );
        }

        private static readonly DaifugoRuleSettings EightCutSettings =
            DaifugoRuleSettings.Basic.With(playerCount: PlayerCount, isEightCutEnabled: true);

        // 8 切りが有効な場合、8 は場を流せる手として温存し、場にカードがある時は他の弱い手を出す
        [Test]
        public void ChoosePlay_KeepsEightCut_WhenFollowing()
        {
            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(
                CreateView("S5 S8 SJ SK D2", "S4", EightCutSettings)
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards("S5"), play.Cards);
        }

        // 8 切りが無効な場合は、場にカードがあっても弱い手から出す
        [Test]
        public void ChoosePlay_PlaysWeakest_WhenEightCutDisabled()
        {
            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(CreateView("S5 S8 SJ SK D2", "S4"));

            CollectionAssert.AreEqual(CardNotation.ParseCards("S5"), play.Cards);
        }

        // 場が空の時は、8 切りを優先せず弱い手から出す
        [Test]
        public void ChoosePlay_DoesNotPreferEightCut_WhenLeading()
        {
            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(
                CreateView("S5 S8 SJ SK D2", null, EightCutSettings)
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards("S5"), play.Cards);
        }

        // 8 切りの後、残りの手札を 1 回で出し切れるなら 8 切りする
        [Test]
        public void ChoosePlay_EightCutsThenFinishes()
        {
            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(
                CreateView("S4 H4 S8", null, EightCutSettings)
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards("S8"), play.Cards);
        }

        // 8 切りが有効でも、CPU 同士で複数ゲームを最後まで遊べる
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void CpuOnlyGames_RunToTheEnd_WithEightCut(int seed)
        {
            RunCpuOnlyGames(seed, EightCutSettings);
        }

        private static readonly DaifugoRuleSettings RevolutionSettings =
            DaifugoRuleSettings.Basic.With(playerCount: PlayerCount, isRevolutionEnabled: true);

        // 革命中は、革命中の強さで弱い手（数字の大きい手）から出す
        [Test]
        public void ChoosePlay_PlaysWeakestInRevolution()
        {
            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(
                CreateView("S4 H9 DK", "C2", RevolutionSettings, isRevolution: true)
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards("DK"), play.Cards);
        }

        // 残りの手札が弱い場合は、革命になる手を優先して出す
        [Test]
        public void ChoosePlay_PrefersRevolution_WhenRemainingHandIsWeak()
        {
            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(
                CreateView("S5 H5 D5 C5 S3 H4 D6", null, RevolutionSettings)
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards("S5 H5 D5 C5"), play.Cards);
        }

        // 残りの手札が強い場合は、革命になる手を避ける
        [Test]
        public void ChoosePlay_AvoidsRevolution_WhenRemainingHandIsStrong()
        {
            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(
                CreateView("S5 H5 D5 C5 HA D2 CK", null, RevolutionSettings)
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards("CK"), play.Cards);
        }

        // 不利になる革命の手しか出せない場合は、パスする
        [Test]
        public void ChoosePlay_Passes_WhenOnlyUnfavorableRevolution()
        {
            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(
                CreateView("S5 H5 D5 C5 HA D2 CK", "S4 H4 D4 C4", RevolutionSettings)
            );

            Assert.IsNull(play);
        }

        // 革命中に残りの手札が強い（数字が大きい）場合は、革命返しを優先して出す
        [Test]
        public void ChoosePlay_PrefersCounterRevolution_WhenRemainingHandIsHighRank()
        {
            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(
                CreateView(
                    "S5 H5 D5 C5 HA D2 CK",
                    "S6 H6 D6 C6",
                    RevolutionSettings,
                    isRevolution: true
                )
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards("S5 H5 D5 C5"), play.Cards);
        }

        // 縛りが有効な場合、同じ強さの手が複数あれば、縛りになる手を出す
        [Test]
        public void ChoosePlay_PrefersSuitLock_WhenSameStrength()
        {
            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(
                CreateView(
                    "S6 S7 S8 H6 H7 H8 CK",
                    "H3 H4 H5",
                    DaifugoRuleSettings.Basic.With(isSuitLockEnabled: true)
                )
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards("H6 H7 H8"), play.Cards);
        }

        // 11 バック中は、出せる手のうち元の強さで弱い手から出す（11 バック中の強さでは強い手）
        [Test]
        public void ChoosePlay_PlaysWeakestInNormalOrder_WhenElevenBack()
        {
            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(
                CreateView(
                    "H9 S3 D2",
                    "SJ",
                    DaifugoRuleSettings.Basic.With(isElevenBackEnabled: true),
                    isElevenBack: true
                )
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards("S3"), play.Cards);
        }

        // 階段なしの場合、8 切りの後に残る手札が階段でも、出し切れるとは考えない
        [Test]
        public void ChoosePlay_DoesNotCountStairsAsFinishing_WhenStairsDisabled()
        {
            DaifugoRuleSettings eightCutWithStairs = DaifugoRuleSettings.Basic.With(
                isEightCutEnabled: true
            );

            CardPlay withStairs = new DaifugoCpuStrategy().ChoosePlay(
                CreateView("S8 H3 H4 H5", null, eightCutWithStairs)
            );
            CardPlay withoutStairs = new DaifugoCpuStrategy().ChoosePlay(
                CreateView("S8 H3 H4 H5", null, eightCutWithStairs.With(isStairsEnabled: false))
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards("S8"), withStairs.Cards);
            CollectionAssert.AreEqual(CardNotation.ParseCards("H3"), withoutStairs.Cards);
        }

        // 階段なしでも、CPU 同士で複数ゲームを最後まで遊べる
        [TestCase(1)]
        [TestCase(2)]
        public void CpuOnlyGames_RunToTheEnd_WithoutStairs(int seed)
        {
            RunCpuOnlyGames(
                seed,
                RevolutionSettings.With(isEightCutEnabled: true, isStairsEnabled: false)
            );
        }

        // スペ 3 返しが有効なら、場がジョーカー 1 枚の時に♠3 を出す（無効ならパス）
        [Test]
        public void ChoosePlay_PlaysSpadeThreeOnJoker_WhenEnabled()
        {
            CardPlay enabledPlay = new DaifugoCpuStrategy().ChoosePlay(
                CreateView(
                    "S3 H4 SK",
                    "JK",
                    DaifugoRuleSettings.Basic.With(isSpadeThreeReturnEnabled: true)
                )
            );
            CardPlay disabledPlay = new DaifugoCpuStrategy().ChoosePlay(
                CreateView("S3 H4 SK", "JK", DaifugoRuleSettings.Basic)
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards("S3"), enabledPlay.Cards);
            Assert.IsNull(disabledPlay);
        }

        // 禁止上がりが有効なら、残りの手札が禁止のカードだけになる手は避ける
        [TestCase("JK S9", "JK", "S9 JK")] // 無効なら、ジョーカーを含むペアで上がる
        [TestCase("S2 S5", "S2", "S5")]
        public void ChoosePlay_AvoidsLeavingOnlyForbiddenCards(
            string hand,
            string expectedWhenEnabled,
            string expectedWhenDisabled
        )
        {
            CardPlay enabledPlay = new DaifugoCpuStrategy().ChoosePlay(
                CreateView(
                    hand,
                    null,
                    DaifugoRuleSettings.Basic.With(isForbiddenFinishEnabled: true)
                )
            );
            CardPlay disabledPlay = new DaifugoCpuStrategy().ChoosePlay(
                CreateView(hand, null, DaifugoRuleSettings.Basic)
            );

            CollectionAssert.AreEqual(
                CardNotation.ParseCards(expectedWhenEnabled),
                enabledPlay.Cards
            );
            CollectionAssert.AreEqual(
                CardNotation.ParseCards(expectedWhenDisabled),
                disabledPlay.Cards
            );
        }

        // 禁止上がりが有効なら、反則上がりになる手しか出せない時はパスする
        [Test]
        public void ChoosePlay_PassesInsteadOfForbiddenFinish()
        {
            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(
                CreateView(
                    "S2",
                    "S5",
                    DaifugoRuleSettings.Basic.With(isForbiddenFinishEnabled: true)
                )
            );

            Assert.IsNull(play);
        }

        // 場が空でパスできなければ、反則上がりになる手でも出すしかない
        [Test]
        public void ChoosePlay_PlaysForbiddenFinish_WhenLeadingWithNoOtherChoice()
        {
            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(
                CreateView(
                    "S2",
                    null,
                    DaifugoRuleSettings.Basic.With(isForbiddenFinishEnabled: true)
                )
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards("S2"), play.Cards);
        }

        // 前のゲームで自分（プレイヤー 0）が大富豪
        private static readonly DaifugoGameResult DaifugoPreviousResult = new DaifugoGameResult(
            new[] { 0, 1, 2, 3 }
        );

        // 前のゲームの大富豪は、都落ちしそうな時（他のプレイヤーの手札が少ない時）はジョーカーを温存せずに出す
        // （普段は手札が DangerHandCount 枚以下で止めに行くが、都落ちが心配な時は DaifugoFallDangerHandCount 枚以下で急ぐ）
        [Test]
        public void ChoosePlay_UsesJoker_WhenInDangerOfDaifugoFall()
        {
            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(
                CreateView(
                    "S5 S9 SK JK",
                    "S2",
                    DaifugoRuleSettings.Basic.With(isDaifugoFallEnabled: true),
                    otherHandCounts: new[] { 10, 3, 10 },
                    previousResult: DaifugoPreviousResult
                )
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards("JK"), play.Cards);
        }

        // 都落ちしそうでなければ（他のプレイヤーの手札が多い・都落ちなし・自分が大富豪でない）、ジョーカーを温存してパスする
        [TestCase(true, 4, 0)] // 他のプレイヤーの手札が多い
        [TestCase(false, 3, 0)] // 都落ちなし
        [TestCase(true, 3, 1)] // 前のゲームの大富豪は別のプレイヤー
        public void ChoosePlay_KeepsJoker_WhenNotInDangerOfDaifugoFall(
            bool isDaifugoFallEnabled,
            int smallestOtherHandCount,
            int previousDaifugo
        )
        {
            var finishOrder = new List<int> { previousDaifugo };
            finishOrder.AddRange(Enumerable.Range(0, 4).Where(player => player != previousDaifugo));

            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(
                CreateView(
                    "S5 S9 SK JK",
                    "S2",
                    DaifugoRuleSettings.Basic.With(isDaifugoFallEnabled: isDaifugoFallEnabled),
                    otherHandCounts: new[] { 10, smallestOtherHandCount, 10 },
                    previousResult: new DaifugoGameResult(finishOrder)
                )
            );

            Assert.IsNull(play);
        }

        // 場に出たカードを数える: 2 とジョーカーが出尽くしていれば、A は誰にも返されないので、A から出して勝ち切る
        [TestCase("S2 H2 D2 C2 JK", "SA")]
        [TestCase(null, "S5")] // 2 とジョーカーが残っていれば、弱い手から出す
        public void ChoosePlay_CountsPlayedCards(string playedCards, string expected)
        {
            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(
                CreateView("SA S5", null, DaifugoRuleSettings.Basic, playedCards: playedCards)
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards(expected), play.Cards);
        }

        // 場を流せる手を出した後、残りを最後の 1 手で出し切れるなら、場を流せる手から出す
        [Test]
        public void ChoosePlay_WinsOutWithControlPlays()
        {
            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(CreateView("JK D2 S4", null));

            CollectionAssert.AreEqual(CardNotation.ParseCards("D2"), play.Cards);
        }

        // 場にカードがある時、場を流せる手を出せば勝ち切れるなら出す
        [Test]
        public void ChoosePlay_UsesControlPlay_WhenItLeadsToWinning()
        {
            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(
                CreateView("S5 H5 D2", "S4", DaifugoRuleSettings.Basic, playedCards: "JK")
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards("D2"), play.Cards);
        }

        // ペアを崩す手と、温存したい場を流せる手しかなければ、あえてパスする
        [Test]
        public void ChoosePlay_PassesToKeepPairsAndControlPlay()
        {
            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(
                CreateView("S5 H5 S7 H7 D2", "S4", DaifugoRuleSettings.Basic, playedCards: "JK")
            );

            Assert.IsNull(play);
        }

        // 他のプレイヤーが上がりそうな時、場が空なら、そのプレイヤーの手札と同じ枚数の手を避ける
        [TestCase(1, "S9 H9")]
        [TestCase(10, "S4")] // 上がりそうなプレイヤーがいなければ、弱い手から出す
        public void ChoosePlay_AvoidsLeadingSameCountAsNearlyFinishedPlayer(
            int smallestOtherHandCount,
            string expected
        )
        {
            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(
                CreateView(
                    "S4 S9 H9",
                    null,
                    DaifugoRuleSettings.Basic,
                    otherHandCounts: new[] { 10, smallestOtherHandCount, 10 }
                )
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards(expected), play.Cards);
        }

        // 他のプレイヤーが上がりそうな時、場にカードがあれば、一番強い手で止める
        [TestCase(1, "HA")]
        [TestCase(10, "S5")] // 上がりそうなプレイヤーがいなければ、弱い手から出す
        public void ChoosePlay_BlocksNearlyFinishedPlayer(
            int smallestOtherHandCount,
            string expected
        )
        {
            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(
                CreateView(
                    "S5 SK HA",
                    "S4",
                    DaifugoRuleSettings.Basic,
                    otherHandCounts: new[] { 10, smallestOtherHandCount, 10 }
                )
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards(expected), play.Cards);
        }

        // パスしたら出せないルールでは、もうパスしたプレイヤーは場が流れるまで出せないので、上がりそうでも止めない
        // （ルールがなければ、パスしたプレイヤーにもまた手番が回るので止める）
        [TestCase(true, "S5")]
        [TestCase(false, "HA")]
        public void ChoosePlay_IgnoresPassedPlayer_WhenPassLockoutEnabled(
            bool isPassLockoutEnabled,
            string expected
        )
        {
            List<Card> hand = CardNotation.ParseCards("S5 SK HA");
            CardPlay fieldPlay = PlayAnalyzer.Analyze(CardNotation.ParseCards("S4")).Single();
            DaifugoRuleSettings settings = DaifugoRuleSettings.Basic.With(
                isPassLockoutEnabled: isPassLockoutEnabled
            );
            var view = new DaifugoPlayerView(
                player: 0,
                hand,
                fieldPlay,
                fieldPlayer: 2,
                handCounts: new[] { 3, 1, 10, 10 },
                finishOrder: new int[0],
                playedCards: new Card[0],
                DaifugoRules.GetLegalPlays(hand, new DaifugoPlayContext(settings, fieldPlay)),
                canPass: true,
                settings,
                passedPlayers: new[] { 1 }
            );

            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(view);

            CollectionAssert.AreEqual(CardNotation.ParseCards(expected), play.Cards);
        }

        // 都落ちしたプレイヤーは手札が残っていても、上がりそうなプレイヤーとして扱わない
        [Test]
        public void ChoosePlay_IgnoresFallenPlayer()
        {
            List<Card> hand = CardNotation.ParseCards("S5 SK HA");
            CardPlay fieldPlay = PlayAnalyzer.Analyze(CardNotation.ParseCards("S4")).Single();
            var view = new DaifugoPlayerView(
                player: 0,
                hand,
                fieldPlay,
                fieldPlayer: 2,
                handCounts: new[] { 3, 1, 10, 0 },
                finishOrder: new[] { 3 },
                playedCards: new Card[0],
                DaifugoRules.GetLegalPlays(
                    hand,
                    new DaifugoPlayContext(DaifugoRuleSettings.Basic, fieldPlay)
                ),
                canPass: true,
                DaifugoRuleSettings.Basic,
                fallenPlayer: 1
            );

            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(view);

            CollectionAssert.AreEqual(CardNotation.ParseCards("S5"), play.Cards);
        }

        // 交換では、ペアなどを崩さないように、渡した後の手札が一番軽くなるカードを渡す
        [Test]
        public void ChooseExchangeCards_KeepsGroups()
        {
            IReadOnlyList<Card> cards = new DaifugoCpuStrategy().ChooseExchangeCards(
                CreateView("S3 H3 D3 S6 SK", null, DaifugoRuleSettings.Basic),
                1
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards("S6"), cards);
        }

        // 8 切りが有効なら、交換で 8 を渡さない（無効なら一番弱いカードとして渡す）
        [TestCase(true, "S9")]
        [TestCase(false, "S8")]
        public void ChooseExchangeCards_KeepsEight_WhenEightCutEnabled(
            bool isEightCutEnabled,
            string expected
        )
        {
            IReadOnlyList<Card> cards = new DaifugoCpuStrategy().ChooseExchangeCards(
                CreateView(
                    "S8 S9 SK",
                    null,
                    DaifugoRuleSettings.Basic.With(isEightCutEnabled: isEightCutEnabled)
                ),
                1
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards(expected), cards);
        }

        // 出せる手を全てとパスにスコアをつけ、スコアの大きい順に返す。先頭が ChoosePlay で選ぶ手
        [Test]
        public void EvaluateMoves_ScoresAllLegalPlaysAndPass()
        {
            DaifugoPlayerView view = CreateView("S5 H5 S9 SK", "S4");
            var strategy = new DaifugoCpuStrategy();

            IReadOnlyList<DaifugoMoveEvaluation> moves = strategy.EvaluateMoves(view);

            Assert.AreEqual(view.LegalPlays.Count + 1, moves.Count);
            Assert.AreEqual(1, moves.Count(move => move.IsPass));
            CollectionAssert.AreEqual(
                moves.Select(move => move.Score).OrderByDescending(score => score),
                moves.Select(move => move.Score)
            );
            Assert.AreSame(moves[0].Play, strategy.ChoosePlay(view));
        }

        // パスできない時（場が空の時）は、パスを含めない
        [Test]
        public void EvaluateMoves_ExcludesPass_WhenLeading()
        {
            DaifugoPlayerView view = CreateView("S5 H5 S9", null);

            IReadOnlyList<DaifugoMoveEvaluation> moves = new DaifugoCpuStrategy().EvaluateMoves(
                view
            );

            Assert.AreEqual(view.LegalPlays.Count, moves.Count);
            Assert.IsFalse(moves.Any(move => move.IsPass));
        }

        // 出せる手がなければ、パスだけ
        [Test]
        public void EvaluateMoves_ReturnsOnlyPass_WhenNoLegalPlays()
        {
            IReadOnlyList<DaifugoMoveEvaluation> moves = new DaifugoCpuStrategy().EvaluateMoves(
                CreateView("S3 S4", "S2")
            );

            Assert.AreEqual(1, moves.Count);
            Assert.IsTrue(moves[0].IsPass);
            Assert.AreEqual(DaifugoMoveReason.Pass, moves[0].Reason);
        }

        // 上がれる手が一番高く、理由は Finish
        [Test]
        public void EvaluateMoves_RanksFinishFirst()
        {
            IReadOnlyList<DaifugoMoveEvaluation> moves = new DaifugoCpuStrategy().EvaluateMoves(
                CreateView("S9 H9", "S5 H5")
            );

            Assert.AreEqual(DaifugoMoveReason.Finish, moves[0].Reason);
            CollectionAssert.AreEqual(CardNotation.ParseCards("S9 H9"), moves[0].Play.Cards);
        }

        // ペアを崩す手や温存したい場を流せる手は、パスより低い（理由は KeepHand）
        [Test]
        public void EvaluateMoves_RanksKeepHandBelowPass()
        {
            IReadOnlyList<DaifugoMoveEvaluation> moves = new DaifugoCpuStrategy().EvaluateMoves(
                CreateView("S5 H5 S7 H7 D2", "S4", DaifugoRuleSettings.Basic, playedCards: "JK")
            );

            Assert.IsTrue(moves[0].IsPass);
            Assert.IsTrue(moves.Skip(1).All(move => move.Reason == DaifugoMoveReason.KeepHand));
        }

        // 反則上がりになる手は、パスより低い（理由は ForbiddenFinish）
        [Test]
        public void EvaluateMoves_RanksForbiddenFinishBelowPass()
        {
            IReadOnlyList<DaifugoMoveEvaluation> moves = new DaifugoCpuStrategy().EvaluateMoves(
                CreateView(
                    "S2",
                    "S5",
                    DaifugoRuleSettings.Basic.With(isForbiddenFinishEnabled: true)
                )
            );

            Assert.IsTrue(moves[0].IsPass);
            Assert.AreEqual(DaifugoMoveReason.ForbiddenFinish, moves[1].Reason);
        }

        private const int LevelTrialCount = 200;

        // view で、各シードの CPU が一番スコアの高い手を選んだ回数
        private static int CountBestChoices(DaifugoCpuLevel level, DaifugoPlayerView view)
        {
            CardPlay best = new DaifugoCpuStrategy().ChoosePlay(view);
            return Enumerable
                .Range(0, LevelTrialCount)
                .Count(seed =>
                {
                    CardPlay play = new DaifugoCpuStrategy(
                        level,
                        new DefaultRandomSource(seed)
                    ).ChoosePlay(view);
                    return play == null ? best == null : play.HasSameCards(best);
                });
        }

        // 強さが上がるほど、一番スコアの高い手を選びやすい（Strong はいつも選ぶ）
        [Test]
        public void ChoosePlay_StrongerLevelChoosesBestMoreOften()
        {
            DaifugoPlayerView view = CreateView("S4 S6 S9 SJ SK HA", null);

            int weakCount = CountBestChoices(DaifugoCpuLevel.Weak, view);
            int normalCount = CountBestChoices(DaifugoCpuLevel.Normal, view);
            int strongCount = CountBestChoices(DaifugoCpuLevel.Strong, view);

            Assert.Less(weakCount, normalCount);
            Assert.Less(normalCount, strongCount);
            Assert.AreEqual(LevelTrialCount, strongCount);
        }

        // 弱い CPU は、スコアの低い手を選びやすい（一番スコアの低い手を、一番高い手より多く選ぶ）
        [Test]
        public void ChoosePlay_WeakLevelPrefersLowScoreMoves()
        {
            DaifugoPlayerView view = CreateView("S4 S6 S9 SJ SK HA", null);
            IReadOnlyList<DaifugoMoveEvaluation> moves = new DaifugoCpuStrategy().EvaluateMoves(
                view
            );
            CardPlay worst = moves[moves.Count - 1].Play;

            int worstCount = Enumerable
                .Range(0, LevelTrialCount)
                .Count(seed =>
                    new DaifugoCpuStrategy(DaifugoCpuLevel.Weak, new DefaultRandomSource(seed))
                        .ChoosePlay(view)
                        .HasSameCards(worst)
                );

            Assert.Greater(worstCount, CountBestChoices(DaifugoCpuLevel.Weak, view));
        }

        // どの強さでも、上がれる時は上がる
        [TestCase(DaifugoCpuLevel.Weak)]
        [TestCase(DaifugoCpuLevel.Normal)]
        public void ChoosePlay_AlwaysFinishes_AtAnyLevel(DaifugoCpuLevel level)
        {
            DaifugoPlayerView view = CreateView("S9 H9", "S5 H5");

            for (int seed = 0; seed < LevelTrialCount; seed++)
            {
                CardPlay play = new DaifugoCpuStrategy(
                    level,
                    new DefaultRandomSource(seed)
                ).ChoosePlay(view);
                CollectionAssert.AreEqual(CardNotation.ParseCards("S9 H9"), play.Cards);
            }
        }

        // 弱い CPU でも、反則上がりになる手・後で反則上がりになる手は（他に手があれば）選ばない
        [TestCase("S2", "S5")] // 反則上がりになる手しかなければパス
        [TestCase("S2 S5", null)] // S5 を出すと、残りが禁止のカードだけになる
        public void ChoosePlay_WeakLevelAvoidsForbiddenFinish(string hand, string field)
        {
            DaifugoPlayerView view = CreateView(
                hand,
                field,
                DaifugoRuleSettings.Basic.With(isForbiddenFinishEnabled: true)
            );
            CardPlay best = new DaifugoCpuStrategy().ChoosePlay(view);

            for (int seed = 0; seed < LevelTrialCount; seed++)
            {
                CardPlay play = new DaifugoCpuStrategy(
                    DaifugoCpuLevel.Weak,
                    new DefaultRandomSource(seed)
                ).ChoosePlay(view);
                Assert.AreEqual(best == null, play == null);
                Assert.IsTrue(play == null || play.HasSameCards(best));
            }
        }

        // Strong 以外は乱数が必要
        [TestCase(DaifugoCpuLevel.Weak)]
        [TestCase(DaifugoCpuLevel.Normal)]
        public void Constructor_RequiresRandom_WhenNotStrong(DaifugoCpuLevel level)
        {
            Assert.Throws<System.ArgumentNullException>(() => new DaifugoCpuStrategy(level, null));
        }

        // 強い CPU 1 人と弱い CPU 3 人で対戦すると、強い CPU の平均順位が良い
        [Test]
        public void StrongCpu_RanksBetterThanWeakCpus()
        {
            const int gameCount = 20;
            var random = new DefaultRandomSource(seed: 1);
            var strategies = new IDaifugoCpuStrategy[]
            {
                new DaifugoCpuStrategy(),
                new DaifugoCpuStrategy(DaifugoCpuLevel.Weak, random),
                new DaifugoCpuStrategy(DaifugoCpuLevel.Weak, random),
                new DaifugoCpuStrategy(DaifugoCpuLevel.Weak, random),
            };
            var rankSums = new int[PlayerCount];

            for (int gameIndex = 0; gameIndex < gameCount; gameIndex++)
            {
                DaifugoGame game = DaifugoGame.StartFirstGame(DaifugoRuleSettings.Default, random);
                PlayToEnd(game, strategies);
                IReadOnlyList<int> finishOrder = game.GetResult().FinishOrder;
                for (int rank = 0; rank < finishOrder.Count; rank++)
                {
                    rankSums[finishOrder[rank]] += rank;
                }
            }

            double strongAverage = (double)rankSums[0] / gameCount;
            double weakAverage = (double)rankSums.Skip(1).Sum() / (gameCount * (PlayerCount - 1));
            Assert.Less(strongAverage, weakAverage);
        }

        // 弱い・普通の CPU 同士でも、カード交換を含めて複数ゲームを最後まで遊べる
        [TestCase(DaifugoCpuLevel.Weak, 1)]
        [TestCase(DaifugoCpuLevel.Normal, 2)]
        public void CpuOnlyGames_RunToTheEnd_WithLevel(DaifugoCpuLevel level, int seed)
        {
            var random = new DefaultRandomSource(seed);
            RunCpuOnlyGames(
                seed,
                DaifugoRuleSettings.Default,
                new DaifugoCpuStrategy(level, random)
            );
        }

        private static void PlayToEnd(
            DaifugoGame game,
            IReadOnlyList<IDaifugoCpuStrategy> strategies
        )
        {
            int actionCount = 0;
            while (game.Phase == DaifugoPhase.Playing)
            {
                int player = game.CurrentPlayer;
                CardPlay play = strategies[player]
                    .ChoosePlay(DaifugoPlayerView.Create(game, player));
                if (play == null)
                {
                    game.Pass(player);
                }
                else
                {
                    game.Play(player, play);
                }

                actionCount++;
                Assert.Less(actionCount, MaxActionCount, "ゲームが終わりません");
            }
        }

        // 特殊ルールを全て有効にしても、CPU 同士で複数ゲームを最後まで遊べる
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void CpuOnlyGames_RunToTheEnd_WithAllSpecialRules(int seed)
        {
            RunCpuOnlyGames(
                seed,
                RevolutionSettings.With(
                    isEightCutEnabled: true,
                    isSuitLockEnabled: true,
                    isElevenBackEnabled: true,
                    isSpadeThreeReturnEnabled: true,
                    isDaifugoFallEnabled: true,
                    isForbiddenFinishEnabled: true
                )
            );
        }

        // 革命・8 切りが有効でも、CPU 同士で複数ゲームを最後まで遊べる
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void CpuOnlyGames_RunToTheEnd_WithRevolution(int seed)
        {
            RunCpuOnlyGames(seed, RevolutionSettings.With(isEightCutEnabled: true));
        }

        private static readonly DaifugoRuleSettings AllLocalRules =
            DaifugoRuleSettings.Default.With(
                isFiveSkipEnabled: true,
                isSevenPassEnabled: true,
                isNineReverseEnabled: true,
                isTenDiscardEnabled: true,
                isQueenBomberEnabled: true,
                isNumberLockEnabled: true,
                isGekokujoEnabled: true,
                isPartialSuitLockEnabled: true
            );

        // 5 スキップ・7 渡し・9 リバース・10 捨て・Q ボンバー・数字縛り・下剋上が全て有効でも、CPU 同士で複数ゲームを最後まで遊べる
        [TestCase(1, 4, true)]
        [TestCase(2, 4, false)]
        [TestCase(3, 3, true)]
        [TestCase(4, 5, false)]
        [TestCase(5, 6, true)]
        public void CpuOnlyGames_RunToTheEnd_WithLocalRules(
            int seed,
            int playerCount,
            bool isPassLockoutEnabled
        )
        {
            RunCpuOnlyGames(
                seed,
                AllLocalRules.With(playerCount, isPassLockoutEnabled: isPassLockoutEnabled)
            );
        }

        // 7 渡しでは、渡した後の手札が一番軽くなるカード（ペアを崩さない弱いカード）を渡す
        [Test]
        public void ChoosePendingCards_GivesWeakSingleCard()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[]
                {
                    CardNotation.ParseCards("S7 S3 SK HK"),
                    CardNotation.ParseCards("D4 D5"),
                    CardNotation.ParseCards("C4 C5"),
                },
                0,
                DaifugoRuleSettings.Basic.With(isSevenPassEnabled: true)
            );
            game.Play(0, CardNotation.ParseCards("S7"));

            IReadOnlyList<Card> cards = new DaifugoCpuStrategy().ChoosePendingCards(
                DaifugoPlayerView.Create(game, 0)
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards("S3"), cards);
        }

        // Q ボンバーでは、捨てた後の自分の手札が一番軽くなる数字（多く持っている弱い数字）を選ぶ
        [Test]
        public void ChooseBombRanks_ChoosesRankThatLightensHand()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[]
                {
                    CardNotation.ParseCards("SQ S3 H4 D5 SK HK"),
                    CardNotation.ParseCards("D4 D6"),
                    CardNotation.ParseCards("C4 C6"),
                },
                0,
                DaifugoRuleSettings.Basic.With(isQueenBomberEnabled: true, isStairsEnabled: false)
            );
            game.Play(0, CardNotation.ParseCards("SQ"));

            IReadOnlyList<CardRank> ranks = new DaifugoCpuStrategy().ChooseBombRanks(
                DaifugoPlayerView.Create(game, 0)
            );

            Assert.AreEqual(1, ranks.Count);
            CollectionAssert.Contains(
                new[] { CardRank.Three, CardRank.Four, CardRank.Five },
                ranks[0]
            );
        }

        // 選ぶのを待っていない時や、選ぶ種類が違う時は選べない
        [Test]
        public void ChoosePendingCards_Throws_WhenNoMatchingChoice()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[] { CardNotation.ParseCards("SQ S3 S4"), CardNotation.ParseCards("D4 D5") },
                0,
                DaifugoRuleSettings.Basic.With(isQueenBomberEnabled: true)
            );
            var strategy = new DaifugoCpuStrategy();
            Assert.Throws<ArgumentException>(() =>
                strategy.ChooseBombRanks(DaifugoPlayerView.Create(game, 0))
            );

            game.Play(0, CardNotation.ParseCards("SQ"));

            Assert.Throws<ArgumentException>(() =>
                strategy.ChoosePendingCards(DaifugoPlayerView.Create(game, 0))
            );
        }

        // ChoosePendingChoice は、選ぶことの種類に応じて、カード（7 渡し・10 捨て）か数字（Q ボンバー）を選ぶ
        [Test]
        public void ChoosePendingChoice_ChoosesCardsOrRanksByKind()
        {
            var strategy = new DaifugoCpuStrategy();
            DaifugoGame giveGame = DaifugoGame.FromHands(
                new[]
                {
                    CardNotation.ParseCards("S7 S3 SK HK"),
                    CardNotation.ParseCards("D4 D5"),
                    CardNotation.ParseCards("C4 C5"),
                },
                0,
                DaifugoRuleSettings.Basic.With(isSevenPassEnabled: true)
            );
            giveGame.Play(0, CardNotation.ParseCards("S7"));
            DaifugoChoiceAnswer giveAnswer = strategy.ChoosePendingChoice(
                DaifugoPlayerView.Create(giveGame, 0)
            );
            CollectionAssert.AreEqual(CardNotation.ParseCards("S3"), giveAnswer.Cards);
            Assert.AreEqual(0, giveAnswer.Ranks.Count);

            DaifugoGame bombGame = DaifugoGame.FromHands(
                new[]
                {
                    CardNotation.ParseCards("SQ S3 H4 D5 SK HK"),
                    CardNotation.ParseCards("D4 D6"),
                    CardNotation.ParseCards("C4 C6"),
                },
                0,
                DaifugoRuleSettings.Basic.With(isQueenBomberEnabled: true, isStairsEnabled: false)
            );
            bombGame.Play(0, CardNotation.ParseCards("SQ"));
            DaifugoChoiceAnswer bombAnswer = strategy.ChoosePendingChoice(
                DaifugoPlayerView.Create(bombGame, 0)
            );
            Assert.AreEqual(1, bombAnswer.Ranks.Count);
            Assert.AreEqual(0, bombAnswer.Cards.Count);
        }

        // 選ぶのを待っていない時は、ChoosePendingChoice で選べない
        [Test]
        public void ChoosePendingChoice_Throws_WhenNoChoiceIsPending()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[] { CardNotation.ParseCards("SQ S3 S4"), CardNotation.ParseCards("D4 D5") },
                0,
                DaifugoRuleSettings.Basic.With(isQueenBomberEnabled: true)
            );

            Assert.Throws<ArgumentException>(() =>
                new DaifugoCpuStrategy().ChoosePendingChoice(DaifugoPlayerView.Create(game, 0))
            );
        }

        // 7 渡し・10 捨て・Q ボンバーで選ぶのを待っている時に、CPU に選ばせる
        private static void ResolveChoice(
            DaifugoGame game,
            IDaifugoCpuStrategy strategy,
            DaifugoPendingChoice choice
        )
        {
            DaifugoPlayerView view = DaifugoPlayerView.Create(game, choice.Player);
            game.ResolveChoice(choice.Player, strategy.ChoosePendingChoice(view));
        }

        private static void RunCpuOnlyGames(
            int seed,
            DaifugoRuleSettings settings,
            IDaifugoCpuStrategy strategy = null
        )
        {
            var random = new DefaultRandomSource(seed);
            strategy ??= new DaifugoCpuStrategy();
            DaifugoGame game = DaifugoGame.StartFirstGame(settings, random);

            for (int gameIndex = 0; gameIndex < 3; gameIndex++)
            {
                foreach (DaifugoExchangeRequest request in game.PendingExchanges.ToList())
                {
                    IReadOnlyList<Card> cards = strategy.ChooseExchangeCards(
                        DaifugoPlayerView.Create(game, request.Giver),
                        request.CardCount
                    );
                    game.GiveExchangeCards(request.Giver, cards);
                }

                int actionCount = 0;
                while (game.Phase == DaifugoPhase.Playing)
                {
                    int player = game.CurrentPlayer;
                    DaifugoPendingChoice choice = game.PendingChoice;
                    if (choice != null)
                    {
                        ResolveChoice(game, strategy, choice);
                        actionCount++;
                        continue;
                    }

                    CardPlay play = strategy.ChoosePlay(DaifugoPlayerView.Create(game, player));
                    if (play == null)
                    {
                        game.Pass(player);
                    }
                    else
                    {
                        game.Play(player, play);
                    }

                    actionCount++;
                    Assert.Less(actionCount, MaxActionCount, "ゲームが終わりません");
                }

                DaifugoGameResult result = game.GetResult();
                CollectionAssert.AreEquivalent(
                    Enumerable.Range(0, settings.PlayerCount),
                    result.FinishOrder
                );
                // 最後まで残ったプレイヤーと、都落ちしたプレイヤーの手札以外は、配ったカードが全て場に出ている
                int remainingCardCount = Enumerable
                    .Range(0, settings.PlayerCount)
                    .Sum(player => game.GetHand(player).Count);
                int dealtCardCount =
                    settings.HandCardCount == DaifugoRuleSettings.DealAllCards
                        ? settings.DeckCards.Count
                        : settings.HandCardCount * settings.PlayerCount;
                Assert.AreEqual(dealtCardCount, game.PlayedCards.Count + remainingCardCount);

                game = DaifugoGame.StartNextGame(result, settings, random);
            }
        }

        // 砂嵐が有効な場合、3 の 3 枚出しは場を流せる手として、勝ち切りに使う
        [Test]
        public void ChoosePlay_UsesSandstormToWinOut()
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Basic.With(isSandstormEnabled: true);

            IReadOnlyList<DaifugoMoveEvaluation> moves = new DaifugoCpuStrategy().EvaluateMoves(
                CreateView("S3 H3 D3 S4", "S2 H2 D2", settings)
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards("S3 H3 D3"), moves[0].Play.Cards);
            Assert.AreEqual(DaifugoMoveReason.WinOut, moves[0].Reason);
        }

        // 救急車が有効な場合、9 の 2 枚出しは場を流せる手として、勝ち切りに使う
        [Test]
        public void ChoosePlay_UsesAmbulanceToWinOut()
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Basic.With(isAmbulanceEnabled: true);

            IReadOnlyList<DaifugoMoveEvaluation> moves = new DaifugoCpuStrategy().EvaluateMoves(
                CreateView("S9 H9 S4", "S5 H5", settings)
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards("S9 H9"), moves[0].Play.Cards);
            Assert.AreEqual(DaifugoMoveReason.WinOut, moves[0].Reason);
        }

        // エンペラーが有効な場合、エンペラーで出し切れるなら出す
        [Test]
        public void ChoosePlay_FinishesWithEmperor()
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Basic.With(isEmperorEnabled: true);

            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(
                CreateView("C6 H7 D8 S9", null, settings)
            );

            Assert.AreEqual(PlayType.Emperor, play.Type);
        }

        // エンペラーが有効な場合、手札の見積もりでエンペラーにまとめる（場が空の時、バラバラに出さずエンペラーで出す）
        [Test]
        public void ChoosePlay_LeadsEmperor_WhenItLightensHand()
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Basic.With(isEmperorEnabled: true);

            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(
                CreateView("C3 H4 D5 S6 D2", null, settings)
            );

            Assert.AreEqual(PlayType.Emperor, play.Type);
        }

        // 6 戻しが有効な場合、11 バック中に 6 を出すと 11 バックが終わることを、返されるかの判定で考える
        // （11 バック中の場の 7 に 6 を出すと、11 バックが終わって普段の強さになるので、2 を持つ相手に返される）
        [Test]
        public void EvaluateMoves_ConsidersSixReturnForControl()
        {
            DaifugoRuleSettings withSixReturn = DaifugoRuleSettings.Basic.With(
                isElevenBackEnabled: true,
                isSixReturnEnabled: true
            );
            DaifugoRuleSettings withoutSixReturn = DaifugoRuleSettings.Basic.With(
                isElevenBackEnabled: true
            );
            const string playedCards = "S3 H3 D3 C3 S4 H4 D4 C4 S5 H5 D5 C5 JK";

            DaifugoMoveEvaluation with = new DaifugoCpuStrategy()
                .EvaluateMoves(
                    CreateView(
                        "S6 SK",
                        "S7",
                        withSixReturn,
                        isElevenBack: true,
                        playedCards: playedCards
                    )
                )
                .First(move => !move.IsPass && move.Play.Cards[0].Rank == CardRank.Six);
            DaifugoMoveEvaluation without = new DaifugoCpuStrategy()
                .EvaluateMoves(
                    CreateView(
                        "S6 SK",
                        "S7",
                        withoutSixReturn,
                        isElevenBack: true,
                        playedCards: playedCards
                    )
                )
                .First(move => !move.IsPass && move.Play.Cards[0].Rank == CardRank.Six);

            Assert.AreEqual(DaifugoMoveReason.WinOut, without.Reason);
            Assert.AreNotEqual(DaifugoMoveReason.WinOut, with.Reason);
        }

        // 新しいルールを全て有効にしても、CPU だけで最後まで遊べる
        [Test]
        public void CpuOnlyGame_Finishes_WithAdditionalRules()
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Default.With(
                deck: Deck.Create(2),
                isStairsRevolutionEnabled: true,
                isSixReturnEnabled: true,
                isSandstormEnabled: true,
                isAmbulanceEnabled: true,
                isCataclysmEnabled: true,
                isEmperorEnabled: true
            );
            var random = new DefaultRandomSource(seed: 7);
            var cpu = new DaifugoCpuStrategy();
            DaifugoGame game = DaifugoGame.StartFirstGame(settings, random);
            for (int gameIndex = 0; gameIndex < 3; gameIndex++)
            {
                while (game.Phase == DaifugoPhase.Exchanging)
                {
                    DaifugoExchangeRequest request = game.PendingExchanges[0];
                    game.GiveExchangeCards(
                        request.Giver,
                        cpu.ChooseExchangeCards(
                            DaifugoPlayerView.Create(game, request.Giver),
                            request.CardCount
                        )
                    );
                }

                int actionCount = 0;
                while (game.Phase == DaifugoPhase.Playing && actionCount < MaxActionCount)
                {
                    int player = game.CurrentPlayer;
                    CardPlay play = cpu.ChoosePlay(DaifugoPlayerView.Create(game, player));
                    if (play == null)
                    {
                        game.Pass(player);
                    }
                    else
                    {
                        game.Play(player, play);
                    }

                    actionCount++;
                }

                Assert.AreEqual(DaifugoPhase.Finished, game.Phase);
                game = DaifugoGame.StartNextGame(game.GetResult(), settings, random);
            }
        }

        // 山札・配る枚数を変えても、CPU 同士で複数ゲームを最後まで遊べる
        [TestCase(1, "TwoDecks")]
        [TestCase(2, "TwoDecks")]
        [TestCase(1, "TenJokers")]
        [TestCase(1, "AceToFive")]
        [TestCase(1, "ThreeCards")]
        [TestCase(1, "RemovedTen")]
        public void CpuOnlyGames_RunToTheEnd_WithCustomDeck(int seed, string deckName)
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Default.With(
                nextGameStart: DaifugoNextGameStart.SameAsFirstGame
            );
            List<Card> fullDeck = Deck.Create();
            switch (deckName)
            {
                case "TwoDecks":
                    settings = settings.With(deck: fullDeck.Concat(Deck.Create()).ToList());
                    break;
                case "TenJokers":
                    settings = settings.With(deck: Deck.Create(10));
                    break;
                case "AceToFive":
                    settings = settings.With(
                        deck: fullDeck
                            .Where(card =>
                                card.IsJoker
                                || card.Rank <= CardRank.Five
                                || card.Rank >= CardRank.Ace
                            )
                            .ToList()
                    );
                    break;
                case "ThreeCards":
                    settings = settings.With(handCardCount: 3);
                    break;
                case "RemovedTen":
                    List<Card> shuffled = fullDeck.ToList();
                    Deck.Shuffle(shuffled, new DefaultRandomSource(seed));
                    settings = settings.With(deck: shuffled.Skip(10), possibleCards: fullDeck);
                    break;
            }

            RunCpuOnlyGames(seed, settings);
        }

        // Q ボンバーで、あり得るカードにない数字は、他の数字を選び終えた後に選ぶ
        [Test]
        public void ChooseBombRanks_PrefersRanksInPossibleCards()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[]
                {
                    CardNotation.ParseCards("SQ HQ S3"),
                    CardNotation.ParseCards("DQ H3"),
                    CardNotation.ParseCards("CQ D3"),
                },
                0,
                DaifugoRuleSettings.Basic.With(
                    isQueenBomberEnabled: true,
                    deck: CardNotation.ParseCards("SQ HQ DQ CQ S3 H3 D3 C3")
                )
            );
            game.Play(0, CardNotation.ParseCards("SQ HQ"));

            IReadOnlyList<CardRank> ranks = new DaifugoCpuStrategy().ChooseBombRanks(
                DaifugoPlayerView.Create(game, 0)
            );

            CollectionAssert.AreEquivalent(new[] { CardRank.Three, CardRank.Queen }, ranks);
        }
    }
}
