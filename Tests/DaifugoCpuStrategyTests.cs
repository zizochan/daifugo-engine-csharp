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
            string playedCards = null,
            bool isSixBarrier = false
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
                    new DaifugoPlayContext(
                        settings,
                        fieldPlay,
                        isRevolution != isElevenBack,
                        isSixBarrier: isSixBarrier
                    )
                ),
                canPass: fieldPlay != null,
                settings,
                isRevolution,
                isElevenBack: isElevenBack,
                previousResult: previousResult,
                isSixBarrier: isSixBarrier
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
                daifugoExchangeCardCount: ExchangeCardCount,
                isExchangeReceiveFirstEnabled: true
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
        [TestCase(6, 13, 2)]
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

        // スペ 3 返しが有効なら、場がジョーカー 2 枚の時に♠3 を 2 枚出す
        [Test]
        public void ChoosePlay_PlaysSpadeThreePairOnJokerPair_WhenEnabled()
        {
            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(
                CreateView(
                    "S3 S3 H4 SK",
                    "JK JK",
                    DaifugoRuleSettings.Basic.With(
                        isSpadeThreeReturnEnabled: true,
                        deck: Deck.Create(2).AddCards(CardNotation.ParseCards("S3"))
                    )
                )
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards("S3 S3"), play.Cards);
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

        // 手札が多いうちは、1 枚のカードにジョーカーを足してペアにする手は出さない（ジョーカーは後で役に立つので温存する）
        // （以前は、スペ 3 返しが有効だとジョーカー 1 枚の手が返される手になり、ジョーカーの価値を低く見積もっていたため、
        // H9 JK を手札が軽くなる手として出していた）
        [Test]
        public void ChoosePlay_KeepsJoker_InsteadOfPairingItWithSingle()
        {
            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(
                CreateView(
                    "S4 H5 D6 C7 H9 JK",
                    "S8 D8",
                    DaifugoRuleSettings.Basic.With(isSpadeThreeReturnEnabled: true)
                )
            );

            Assert.IsNull(play);
        }

        // 11 バックが有効でも、場にカードがある時は、弱い 7 のペアから出して、強い J のペアを残す
        // （以前は、自分から出した時の返されやすさだけで見積もっていたため、11 バックで弱い数字に返される J のペアを
        // 7 のペアより重い手と考えて先に出していた。J のペアは、他のプレイヤーの手に返す時には強い手として使える）
        [Test]
        public void ChoosePlay_KeepsElevenBackPair_WhenWeakerPairCanBePlayed()
        {
            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(
                CreateView(
                    "H5 C5 S7 D7 C8 S10 SJ DJ D2 C2",
                    "H6 D6",
                    DaifugoRuleSettings.Default,
                    otherHandCounts: new[] { 4, 5, 7 },
                    playedCards: "S4 C4 S2 JK"
                )
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards("S7 D7"), play.Cards);
        }

        // 縛りになる手は、少し強い手でも優先して出す（C7 より H9 で縛る）
        [Test]
        public void ChoosePlay_PrefersSuitLock_OverSlightlyWeakerPlay()
        {
            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(
                CreateView(
                    "C7 H9 DK SA",
                    "H5",
                    DaifugoRuleSettings.Basic.With(isSuitLockEnabled: true)
                )
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards("H9"), play.Cards);
        }

        // 上がりそうなプレイヤーを止める時も、同じ強さの手が複数あれば、縛りになる手を出す
        [Test]
        public void ChoosePlay_PrefersSuitLock_WhenBlocking()
        {
            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(
                CreateView(
                    "H2 D2 C2 S5",
                    "DK",
                    DaifugoRuleSettings.Basic.With(isSuitLockEnabled: true),
                    otherHandCounts: new[] { 1, 10, 10 }
                )
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards("D2"), play.Cards);
        }

        // 禁止上がりが有効なら、10 捨てで、残りの手札が禁止のカードだけになるカードは捨てない（どの強さでも）
        [Test]
        public void ChoosePendingCards_AvoidsLeavingOnlyForbiddenCards()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[]
                {
                    CardNotation.ParseCards("S10 S5 S2"),
                    CardNotation.ParseCards("D4 D6"),
                    CardNotation.ParseCards("C4 C6"),
                },
                0,
                DaifugoRuleSettings.Basic.With(
                    isTenDiscardEnabled: true,
                    isForbiddenFinishEnabled: true
                )
            );
            game.Play(0, CardNotation.ParseCards("S10"));
            DaifugoPlayerView view = DaifugoPlayerView.Create(game, 0);

            CollectionAssert.AreEqual(
                CardNotation.ParseCards("S2"),
                new DaifugoCpuStrategy().ChoosePendingCards(view)
            );
            for (int seed = 0; seed < LevelTrialCount; seed++)
            {
                IReadOnlyList<Card> cards = new DaifugoCpuStrategy(
                    DaifugoCpuLevel.Weak,
                    new DefaultRandomSource(seed)
                ).ChoosePendingCards(view);
                CollectionAssert.AreEqual(CardNotation.ParseCards("S2"), cards);
            }
        }

        // 禁止上がりが有効なら、Q ボンバーで数字を複数選ぶ時、組み合わせると残りの手札が禁止のカードだけになる選び方はしない
        // （以前は数字を 1 つずつ別々に比べていたため、S4・S5 を選んで、8 切りの H8 だけが残っていた）
        [Test]
        public void ChooseBombRanks_AvoidsLeavingOnlyForbiddenCards()
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Basic.With(
                isQueenBomberEnabled: true,
                isForbiddenFinishEnabled: true,
                isEightCutEnabled: true
            );
            DaifugoGame game = DaifugoGame.FromHands(
                new[]
                {
                    CardNotation.ParseCards("SQ DQ S4 C5 H8"),
                    CardNotation.ParseCards("D4 D6"),
                    CardNotation.ParseCards("C4 C6"),
                },
                0,
                settings
            );
            game.Play(0, CardNotation.ParseCards("SQ DQ"));

            IReadOnlyList<CardRank> ranks = new DaifugoCpuStrategy().ChooseBombRanks(
                DaifugoPlayerView.Create(game, 0)
            );

            Assert.AreEqual(2, ranks.Count);
            List<Card> remaining = game.GetHand(0)
                .Where(card => !ranks.Contains(card.Rank))
                .ToList();
            Assert.IsFalse(
                remaining.Count > 0
                    && remaining.All(card =>
                        DaifugoRules.IsForbiddenFinishCard(card, isReversed: false, settings)
                    )
            );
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
        [TestCase("S2 H2 D2 C2 JK JK", "SA")]
        [TestCase(null, "S5")] // 2 とジョーカーが残っていれば、弱い手から出す
        public void ChoosePlay_CountsPlayedCards(string playedCards, string expected)
        {
            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(
                CreateView("SA S5", null, DaifugoRuleSettings.Basic, playedCards: playedCards)
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards(expected), play.Cards);
        }

        // Weak は場に出たカードを覚えない: 2 とジョーカーが出尽くしていても、A は返されるかもしれないと考え、弱い手を一番にする
        [TestCase(DaifugoCpuLevel.Weak, "S5", DaifugoMoveReason.Lead)]
        [TestCase(DaifugoCpuLevel.Normal, "SA", DaifugoMoveReason.WinOut)]
        [TestCase(DaifugoCpuLevel.Strong, "SA", DaifugoMoveReason.WinOut)]
        public void EvaluateMoves_WeakDoesNotCountPlayedCards(
            DaifugoCpuLevel level,
            string expected,
            DaifugoMoveReason expectedReason
        )
        {
            IReadOnlyList<DaifugoMoveEvaluation> moves = new DaifugoCpuStrategy(
                level,
                new DefaultRandomSource(0)
            ).EvaluateMoves(
                CreateView(
                    "SA S5",
                    null,
                    DaifugoRuleSettings.Basic,
                    playedCards: "S2 H2 D2 C2 JK JK"
                )
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards(expected), moves[0].Play.Cards);
            Assert.AreEqual(expectedReason, moves[0].Reason);
        }

        // 場を流せる手を出した後、残りを最後の 1 手で出し切れるなら、場を流せる手から出す
        [Test]
        public void ChoosePlay_WinsOutWithControlPlays()
        {
            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(
                CreateView("JK D2 S4", null, DaifugoRuleSettings.Basic, playedCards: "JK")
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards("D2"), play.Cards);
        }

        // 場にカードがある時、場を流せる手を出せば勝ち切れるなら出す
        [Test]
        public void ChoosePlay_UsesControlPlay_WhenItLeadsToWinning()
        {
            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(
                CreateView("S5 H5 D2", "S4", DaifugoRuleSettings.Basic, playedCards: "JK JK")
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards("D2"), play.Cards);
        }

        // ペアを崩す手と、温存したい場を流せる手しかなければ、あえてパスする
        [Test]
        public void ChoosePlay_PassesToKeepPairsAndControlPlay()
        {
            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(
                CreateView("S5 H5 S7 H7 D2", "S4", DaifugoRuleSettings.Basic, playedCards: "JK JK")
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

        // 都落ち・リタイアしたプレイヤーは手札が残っていても、上がりそうなプレイヤーとして扱わない
        [TestCase(false)]
        [TestCase(true)]
        public void ChoosePlay_IgnoresFallenOrRetiredPlayer(bool isRetired)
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
                fallenPlayer: isRetired ? DaifugoGame.NoPlayer : 1,
                retiredPlayers: isRetired ? new[] { 1 } : null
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

        // ヒント向けの順は、EvaluateMoves と同じ手・同じスコアを並べ替えたもの
        // CPU は 4 のペアを崩して ♣4 を出すが、ヒントは崩さない自然な手（♠6）を先頭にする
        [Test]
        public void EvaluateNaturalMoves_PrefersPlayNotSplittingGroup()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[]
                {
                    CardNotation.ParseCards("D3 D5 C6 D8 C8 C10 DJ HQ CQ HK CK C2 JK"),
                    CardNotation.ParseCards("H3 S4 C4 S5 H5 C5 S6 S7 H7 D7 D10 HJ S2"),
                    CardNotation.ParseCards("C3 H4 S8 S9 H9 C9 S10 H10 DQ DK HA DA JK"),
                    CardNotation.ParseCards("S3 D4 H6 D6 D9 SJ CJ SQ SK SA CA H2 D2"),
                },
                0,
                DaifugoRuleSettings.Default
            );
            game.Play(0, CardNotation.ParseCards("D3"));
            DaifugoPlayerView view = DaifugoPlayerView.Create(game, 1);
            var strategy = new DaifugoCpuStrategy();

            IReadOnlyList<DaifugoMoveEvaluation> moves = strategy.EvaluateMoves(view);
            IReadOnlyList<DaifugoMoveEvaluation> naturalMoves = strategy.EvaluateNaturalMoves(
                new[] { view }
            );

            Assert.AreEqual(CardNotation.ParseCards("C4"), moves[0].Play.Cards);
            Assert.AreEqual(CardNotation.ParseCards("S6"), naturalMoves[0].Play.Cards);
            CollectionAssert.AreEquivalent(
                moves.Select(move => move.ToString()),
                naturalMoves.Select(move => move.ToString())
            );
        }

        // 自然な手の中では、一番スコアが高い手との差が NaturalScoreMargin 以内の、一番弱い手を先頭にする
        // ここでは CPU は 4 のペアを崩して ♠4 を出すが、ヒントは崩さない手のうち J・10 のスコアが近いので弱い 10 にする
        [Test]
        public void EvaluateNaturalMoves_PrefersWeakerNaturalPlay_WithinMargin()
        {
            DaifugoPlayerView view = CreateView(
                "H3 S4 H4 H5 C5 H6 D8 S10 CJ SQ HQ D2 JK",
                "D3",
                DaifugoRuleSettings.Default,
                otherHandCounts: new[] { 13, 13, 12 }
            );
            var strategy = new DaifugoCpuStrategy();

            IReadOnlyList<DaifugoMoveEvaluation> moves = strategy.EvaluateMoves(view);
            IReadOnlyList<DaifugoMoveEvaluation> naturalMoves = strategy.EvaluateNaturalMoves(
                new[] { view }
            );

            Assert.AreEqual(CardNotation.ParseCards("S4"), moves[0].Play.Cards);
            Assert.AreEqual(CardNotation.ParseCards("S10"), naturalMoves[0].Play.Cards);
            double topNaturalScore = naturalMoves
                .Where(move => !move.IsPass && DaifugoCpuStrategy.IsNaturalPlay(move.Play, view))
                .Max(move => move.Score);
            Assert.GreaterOrEqual(
                naturalMoves[0].Score,
                topNaturalScore - DaifugoCpuStrategy.NaturalScoreMargin
            );
        }

        // 上がれる時は、EvaluateMoves と同じ順
        [Test]
        public void EvaluateNaturalMoves_KeepsOrder_WhenFinishing()
        {
            DaifugoPlayerView view = CreateView("S9 H9", "S5 H5", DaifugoRuleSettings.Default);
            var strategy = new DaifugoCpuStrategy();

            CollectionAssert.AreEqual(
                strategy.EvaluateMoves(view).Select(move => move.ToString()),
                strategy.EvaluateNaturalMoves(new[] { view }).Select(move => move.ToString())
            );
        }

        // CPU が一番に選ぶ手より下の段階（パスより悪い手）の自然な手は、先頭にしない
        // ♣縛りの ♣7 に出せるのは ♣8・♣J（どちらもペアを崩す）とジョーカーだけ。CPU は ♣J を出し、ジョーカーを出すのはパスより悪いので、♣J のまま
        [Test]
        public void EvaluateNaturalMoves_DoesNotPreferNaturalPlay_WorseThanPass()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[]
                {
                    CardNotation.ParseCards("S3 C3 C4 S6 H7 S8 C8 H10 D10 DJ CJ DQ JK"),
                    CardNotation.ParseCards("S4 H4 H5 C6 S7 D8 H9 C10 CK DA H2 C2 JK"),
                    CardNotation.ParseCards("S5 C5 D6 C7 H8 D9 SJ HJ HQ CQ SA HA CA"),
                    CardNotation.ParseCards("H3 D3 D4 D5 D7 S9 C9 S10 SQ SK DK S2 D2"),
                },
                3,
                DaifugoRuleSettings.Default
            );
            game.Play(3, CardNotation.ParseCards("H3"));
            game.Play(0, CardNotation.ParseCards("C4"));
            game.Play(1, CardNotation.ParseCards("C6"));
            game.Play(2, CardNotation.ParseCards("C7"));
            game.Pass(3);
            DaifugoPlayerView view = DaifugoPlayerView.Create(game, 0);
            var strategy = new DaifugoCpuStrategy();

            IReadOnlyList<DaifugoMoveEvaluation> naturalMoves = strategy.EvaluateNaturalMoves(
                new[] { view }
            );

            Assert.AreEqual(CardNotation.ParseCards("CJ"), naturalMoves[0].Play.Cards);
        }

        // 不自然な手: ペアを崩す・ジョーカーで補う・同じ強さで縛れる手があるのに縛れない方を出す
        [TestCase("S7 H7 D9", "S4", "S7", false)]
        [TestCase("S7 H7 D9", "S4", "D9", true)]
        [TestCase("S7 H7 D9", "S4 H4", "S7 H7", true)]
        [TestCase("H9 JK SK", "S4 H4", "H9 JK", false)]
        [TestCase("H9 JK JK", "S4 H4", "JK JK", true)]
        [TestCase("S6 S7 S8 H6 H7 H8", "S3 S4 S5", "H6 H7 H8", false)]
        [TestCase("S6 S7 S8 H6 H7 H8", "S3 S4 S5", "S6 S7 S8", true)]
        public void IsNaturalPlay_DetectsUnnaturalPlays(
            string hand,
            string field,
            string play,
            bool expected
        )
        {
            DaifugoPlayerView view = CreateView(hand, field, DaifugoRuleSettings.Default);

            Assert.AreEqual(
                expected,
                DaifugoCpuStrategy.IsNaturalPlay(
                    view.LegalPlays.First(legalPlay =>
                        legalPlay.HasSameCards(
                            PlayAnalyzer.Analyze(CardNotation.ParseCards(play)).First()
                        )
                    ),
                    view
                )
            );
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
                CreateView("S5 H5 S7 H7 D2", "S4", DaifugoRuleSettings.Basic, playedCards: "JK JK")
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

        // Normal は、親の時に一番強いカード（2・ジョーカー、革命中は 3）を含む手を、一番良い手でない限り選ばない
        // （初手から 2 を出す不自然な手を選ばない。Weak は選ぶことがある）
        [TestCase("H3 D3 C3 H4 S5 S6 C6 S7 DJ CJ DK CK H2", false, "H2")]
        [TestCase("S4 S5 D6 H7 S9 D10 SJ HQ DK S2 JK", false, "S2 JK")]
        [TestCase("S3 D5 H6 S8 D9 H10 SJ CQ SK DA H2", true, "S3")]
        public void ChoosePlay_NormalDoesNotLeadWithStrongestCard(
            string hand,
            bool isRevolution,
            string strongestCards
        )
        {
            DaifugoPlayerView view = CreateView(
                hand,
                null,
                DaifugoRuleSettings.Basic,
                isRevolution: isRevolution
            );
            List<Card> strongest = CardNotation.ParseCards(strongestCards);
            Func<DaifugoCpuLevel, int, bool> leadsStrongest = (level, seed) =>
                new DaifugoCpuStrategy(level, new DefaultRandomSource(seed))
                    .ChoosePlay(view)
                    .Cards.Any(card => strongest.Contains(card));

            Assert.IsFalse(
                Enumerable
                    .Range(0, LevelTrialCount)
                    .Any(seed => leadsStrongest(DaifugoCpuLevel.Normal, seed))
            );
            Assert.IsTrue(
                Enumerable
                    .Range(0, LevelTrialCount)
                    .Any(seed => leadsStrongest(DaifugoCpuLevel.Weak, seed))
            );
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
                isStepNumberLockEnabled: true,
                stepNumberLockSteps: new[] { 1, 2, 3 },
                isGekokujoEnabled: true,
                isUprisingEnabled: true,
                isPartialSuitLockEnabled: true,
                isFourStopEnabled: true,
                isSevenCounterEnabled: true
            );

        // 5 スキップ・7 渡し・9 リバース・10 捨て・Q ボンバー・数字縛り・下剋上・一揆が全て有効でも、CPU 同士で複数ゲームを最後まで遊べる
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

        // パス禁止が有効でも（パスしたら出せないルールの有無にかかわらず）、CPU 同士で複数ゲームを最後まで遊べる
        [TestCase(1, true)]
        [TestCase(2, false)]
        public void CpuOnlyGames_RunToTheEnd_WithForcedPlay(int seed, bool isPassLockoutEnabled)
        {
            RunCpuOnlyGames(
                seed,
                AllLocalRules.With(
                    isForcedPlayEnabled: true,
                    isPassLockoutEnabled: isPassLockoutEnabled
                )
            );
        }

        // パス禁止では、温存したい強いカードしか出せなくても、どの強さの CPU も必ず出す
        [TestCase(DaifugoCpuLevel.Weak)]
        [TestCase(DaifugoCpuLevel.Normal)]
        [TestCase(DaifugoCpuLevel.Strong)]
        public void ChoosePlay_NeverPasses_WhenForcedPlayAndHasLegalPlay(DaifugoCpuLevel level)
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[]
                {
                    CardNotation.ParseCards("SK S4 S5 S6"),
                    CardNotation.ParseCards("D3 D4 H5 C6 C7 H2"),
                    CardNotation.ParseCards("C4 C5 H8"),
                },
                0,
                DaifugoRuleSettings.Basic.With(isForcedPlayEnabled: true)
            );
            game.Play(0, CardNotation.ParseCards("SK"));
            DaifugoCpuStrategy strategy = new DaifugoCpuStrategy(level, new DefaultRandomSource(1));

            CardPlay play = strategy.ChoosePlay(DaifugoPlayerView.Create(game, 1));

            CollectionAssert.AreEqual(CardNotation.ParseCards("H2"), play.Cards);
        }

        // パス禁止で、ペアを崩す手しかない時は、弱い方のペアを崩す（A より K を先に使う）
        [Test]
        public void ChoosePlay_PrefersWeakerCard_WhenForcedToBreakPair()
        {
            IReadOnlyList<Card> hand = CardNotation.ParseCards("D7 C7 SQ HK DK HA CA C2");
            CardPlay fieldPlay = PlayAnalyzer.Analyze(CardNotation.ParseCards("HQ"))[0];
            DaifugoRuleSettings settings = DaifugoRuleSettings.Default.With(
                isForcedPlayEnabled: true
            );
            var view = new DaifugoPlayerView(
                0,
                hand,
                fieldPlay,
                3,
                new[] { 8, 8, 8, 6 },
                new int[0],
                CardNotation.ParseCards("SA JK JK C4 H6 C6 S8 C3 S2 HQ"),
                DaifugoRules.GetLegalPlays(hand, new DaifugoPlayContext(settings, fieldPlay)),
                canPass: false,
                settings
            );

            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(view);

            Assert.AreEqual(CardRank.King, play.Cards.Single().Rank);
        }

        // パス禁止では、階段（♠678）を崩すことになっても、強い QQ より弱い 77 を先に使う
        [Test]
        public void ChoosePlay_PrefersWeakPair_OverStrongPair_WhenForcedToBreakHand()
        {
            IReadOnlyList<Card> hand = CardNotation.ParseCards(
                "S6 S7 C7 S8 C9 SJ SQ HQ DQ CQ SA D2 JK"
            );
            CardPlay fieldPlay = PlayAnalyzer.Analyze(CardNotation.ParseCards("H3 D3"))[0];
            DaifugoRuleSettings settings = DaifugoRuleSettings.Default.With(
                isForcedPlayEnabled: true
            );
            var view = new DaifugoPlayerView(
                0,
                hand,
                fieldPlay,
                3,
                new[] { 13, 13, 13, 11 },
                new int[0],
                CardNotation.ParseCards("H3 D3"),
                DaifugoRules.GetLegalPlays(hand, new DaifugoPlayContext(settings, fieldPlay)),
                canPass: false,
                settings
            );

            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(view);

            CollectionAssert.AreEqual(CardNotation.ParseCards("S7 C7"), play.Cards);
        }

        // パス禁止で、ペアを崩す手しかない時も、同じ強さなら縛りになる手を出す（H3 D3 に、D9 C9 などではなく H9 D9）
        [Test]
        public void ChoosePlay_PrefersSuitLock_WhenForcedToBreakHand()
        {
            IReadOnlyList<Card> hand = CardNotation.ParseCards("S9 H9 D9 C9 SJ SA D2");
            CardPlay fieldPlay = PlayAnalyzer.Analyze(CardNotation.ParseCards("H3 D3"))[0];
            DaifugoRuleSettings settings = DaifugoRuleSettings.Default.With(
                isForcedPlayEnabled: true
            );
            var view = new DaifugoPlayerView(
                0,
                hand,
                fieldPlay,
                3,
                new[] { 7, 13, 13, 11 },
                new int[0],
                CardNotation.ParseCards("H3 D3"),
                DaifugoRules.GetLegalPlays(hand, new DaifugoPlayContext(settings, fieldPlay)),
                canPass: false,
                settings
            );

            DaifugoMoveEvaluation best = new DaifugoCpuStrategy().EvaluateMoves(view)[0];

            Assert.AreEqual(DaifugoMoveReason.KeepHand, best.Reason);
            CollectionAssert.AreEquivalent(CardNotation.ParseCards("H9 D9"), best.Play.Cards);
        }

        // 縛りになるからといって、弱い手で足りる時に 2 を使わない（♣3 に♣2 ではなく♠Q を出す）
        [Test]
        public void ChoosePlay_DoesNotWasteStrongCard_ForSuitLock()
        {
            IReadOnlyList<Card> hand = CardNotation.ParseCards("H6 C6 D7 C7 S8 SQ HK DK HA CA C2");
            CardPlay fieldPlay = PlayAnalyzer.Analyze(CardNotation.ParseCards("C3"))[0];
            DaifugoRuleSettings settings = DaifugoRuleSettings.Default;
            var view = new DaifugoPlayerView(
                0,
                hand,
                fieldPlay,
                3,
                new[] { 11, 10, 10, 9 },
                new int[0],
                CardNotation.ParseCards("SA C3"),
                DaifugoRules.GetLegalPlays(hand, new DaifugoPlayContext(settings, fieldPlay)),
                canPass: true,
                settings
            );

            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(view);

            CollectionAssert.AreEqual(CardNotation.ParseCards("SQ"), play.Cards);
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

        // 9 戻しも、7 渡しと同じく、渡した後の手札が一番軽くなるカードを渡す（ChoosePendingChoice でも選べる）
        [Test]
        public void ChoosePendingChoice_NineReturn_GivesWeakSingleCard()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[]
                {
                    CardNotation.ParseCards("S9 S3 SK HK"),
                    CardNotation.ParseCards("D4 D5"),
                    CardNotation.ParseCards("C4 C5"),
                },
                0,
                DaifugoRuleSettings.Basic.With(isNineReturnEnabled: true)
            );
            game.Play(0, CardNotation.ParseCards("S9"));

            DaifugoChoiceAnswer answer = new DaifugoCpuStrategy().ChoosePendingChoice(
                DaifugoPlayerView.Create(game, 0)
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards("S3"), answer.Cards);
        }

        // K 牧師では、手番でないプレイヤーも、渡した後の手札が一番軽くなるカードを選ぶ
        [Test]
        public void ChoosePendingChoice_PassAround_ChoosesForChoosingPlayer()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[]
                {
                    CardNotation.ParseCards("SK S4 S5"),
                    CardNotation.ParseCards("D3 DA HA"),
                    CardNotation.ParseCards("C4 C5"),
                },
                0,
                DaifugoRuleSettings.Basic.With(isPassAroundEnabled: true)
            );
            game.Play(0, CardNotation.ParseCards("SK"));
            game.PassAroundCards(0, CardNotation.ParseCards("S4"));

            DaifugoChoiceAnswer answer = new DaifugoCpuStrategy().ChoosePendingChoice(
                DaifugoPlayerView.Create(game, 1)
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards("D3"), answer.Cards);
        }

        // 9 もらいでは、他のプレイヤーが持っていそうなジョーカーを、手札の一番多いプレイヤーに要求する
        [Test]
        public void ChooseDemand_DemandsJokerFromLargestHand()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[]
                {
                    CardNotation.ParseCards("S9 S3 SK"),
                    CardNotation.ParseCards("D4 D5"),
                    CardNotation.ParseCards("C4 C5 C6"),
                },
                0,
                DaifugoRuleSettings.Basic.With(isNineDemandEnabled: true)
            );
            game.Play(0, CardNotation.ParseCards("S9"));

            DaifugoChoiceAnswer answer = new DaifugoCpuStrategy().ChoosePendingChoice(
                DaifugoPlayerView.Create(game, 0)
            );

            Assert.AreEqual(2, answer.Target);
            CollectionAssert.AreEqual(new[] { CardRank.None }, answer.Ranks);
        }

        // 9 もらい: ジョーカーがあり得ない時は、一番強い数字（革命中は一番弱い数字）を要求する
        [Test]
        public void ChooseDemand_DemandsStrongestRankWithoutJokers()
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Basic.With(
                isNineDemandEnabled: true,
                deck: Deck.Create(0)
            );
            DaifugoGame game = DaifugoGame.FromHands(
                new[]
                {
                    CardNotation.ParseCards("S9 S3 SK"),
                    CardNotation.ParseCards("D4 D5"),
                    CardNotation.ParseCards("C4 C5"),
                },
                0,
                settings
            );
            game.Play(0, CardNotation.ParseCards("S9"));

            DaifugoChoiceAnswer answer = new DaifugoCpuStrategy().ChooseDemand(
                DaifugoPlayerView.Create(game, 0)
            );

            Assert.AreEqual(1, answer.Target);
            CollectionAssert.AreEqual(new[] { CardRank.Two }, answer.Ranks);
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

        private static readonly DaifugoRuleSettings EightCutCounters =
            DaifugoRuleSettings.Basic.With(
                isEightCutEnabled: true,
                isFourStopEnabled: true,
                isSevenCounterEnabled: true,
                isStairsEnabled: false,
                deck: Deck.Create(jokerCount: 1)
            );

        // 8 切りの後、player 1 が 4 止め・7 カウンターを選ぶのを待っているゲーム
        private static DaifugoGame CreateEightCutCounterGame(string counterHand)
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[]
                {
                    CardNotation.ParseCards("S8 S3 SK"),
                    CardNotation.ParseCards(counterHand),
                    CardNotation.ParseCards("C5 C6"),
                },
                0,
                EightCutCounters
            );
            game.Play(0, CardNotation.ParseCards("S8"));
            Assert.AreEqual(1, game.PendingChoice.Player);
            return game;
        }

        // 4 止め: 弱い 4 を 2 枚出して場を流せるなら出す
        [Test]
        public void ChooseEightCutCounter_PlaysFourStop_WhenItLightensHand()
        {
            DaifugoGame game = CreateEightCutCounterGame("S4 H4 SQ HK");

            CardPlay counter = new DaifugoCpuStrategy().ChooseEightCutCounter(
                DaifugoPlayerView.Create(game, 1)
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards("S4 H4"), counter.Cards);
        }

        // 10 返し: 4 止めと同じく場を流して自分から出せるので、ペアを崩しても出す
        [Test]
        public void ChooseEightCutCounter_PlaysTenReturn_CountingLead()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[]
                {
                    CardNotation.ParseCards("S8 S3 SK"),
                    CardNotation.ParseCards("S10 H10 SQ"),
                    CardNotation.ParseCards("C5 C6"),
                },
                0,
                EightCutCounters.With(isTenReturnEnabled: true)
            );
            game.Play(0, CardNotation.ParseCards("S8"));

            CardPlay counter = new DaifugoCpuStrategy().ChooseEightCutCounter(
                DaifugoPlayerView.Create(game, 1)
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards("S10"), counter.Cards);
        }

        // 7 カウンター: ♦7 を出しても手札が重くならないなら出す
        [Test]
        public void ChooseEightCutCounter_PlaysSevenCounter_WhenItDoesNotHurtHand()
        {
            DaifugoGame game = CreateEightCutCounterGame("D7 SQ HK");

            CardPlay counter = new DaifugoCpuStrategy().ChooseEightCutCounter(
                DaifugoPlayerView.Create(game, 1)
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards("D7"), counter.Cards);
        }

        // 7 カウンター: ペアを崩して手札が重くなるなら出さない
        [Test]
        public void ChooseEightCutCounter_Passes_WhenItBreaksPair()
        {
            DaifugoGame game = CreateEightCutCounterGame("D7 H7 SQ");
            var strategy = new DaifugoCpuStrategy();

            Assert.IsNull(strategy.ChooseEightCutCounter(DaifugoPlayerView.Create(game, 1)));
            DaifugoChoiceAnswer answer = strategy.ChoosePendingChoice(
                DaifugoPlayerView.Create(game, 1)
            );
            CollectionAssert.IsEmpty(answer.Cards);
        }

        // 出し切って上がれるなら、手札の重さに関係なく出す
        [Test]
        public void ChooseEightCutCounter_Finishes_WhenCounterIsLastCards()
        {
            DaifugoGame game = CreateEightCutCounterGame("D7");

            CardPlay counter = new DaifugoCpuStrategy().ChooseEightCutCounter(
                DaifugoPlayerView.Create(game, 1)
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards("D7"), counter.Cards);
        }

        // 出すと反則上がりになる（禁止のカードのジョーカーで出し切る）なら出さない
        [Test]
        public void ChooseEightCutCounter_Passes_WhenForbiddenFinish()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[]
                {
                    CardNotation.ParseCards("S8 S3 SK"),
                    CardNotation.ParseCards("S4 JK"),
                    CardNotation.ParseCards("C5 C6"),
                },
                0,
                EightCutCounters.With(isForbiddenFinishEnabled: true)
            );
            game.Play(0, CardNotation.ParseCards("S8"));

            Assert.IsNull(
                new DaifugoCpuStrategy().ChooseEightCutCounter(DaifugoPlayerView.Create(game, 1))
            );
        }

        // 4 止め・7 カウンターを選ぶ時以外は選べない（7 渡しなどのカードを選ぶ時に ChoosePendingCards() に渡すこともできない）
        [Test]
        public void ChooseEightCutCounter_Throws_WhenNoMatchingChoice()
        {
            DaifugoGame game = CreateEightCutCounterGame("S4 H4 SQ");
            var strategy = new DaifugoCpuStrategy();

            Assert.Throws<ArgumentException>(() =>
                strategy.ChoosePendingCards(DaifugoPlayerView.Create(game, 1))
            );
            Assert.Throws<ArgumentException>(() =>
                strategy.ChooseEightCutCounter(DaifugoPlayerView.Create(game, 0))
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

        // 4 爆破で捨てるカードも、ChoosePendingChoice で選べる（10 捨てと同じく、捨てた後の手札が軽くなるカードを選ぶ）
        [Test]
        public void ChoosePendingChoice_ChoosesBlastCards()
        {
            var strategy = new DaifugoCpuStrategy();
            DaifugoGame game = DaifugoGame.FromHands(
                new[]
                {
                    CardNotation.ParseCards("S4 S3 SK HK"),
                    CardNotation.ParseCards("D3 D5"),
                    CardNotation.ParseCards("C3 C5"),
                },
                0,
                DaifugoRuleSettings.Basic.With(isFourBlastEnabled: true)
            );
            game.Play(0, CardNotation.ParseCards("S4"));
            game.Pass(1);
            game.Pass(2);

            DaifugoChoiceAnswer answer = strategy.ChoosePendingChoice(
                DaifugoPlayerView.Create(game, 0)
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards("S3"), answer.Cards);
            Assert.AreEqual(1, game.ResolveChoice(0, answer).ChosenCards.Count);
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
                        ? settings.DeckCards.Count - settings.EvenDealRemovedCardCount
                        : settings.HandCardCount * settings.PlayerCount;
                Assert.AreEqual(dealtCardCount, game.PlayedCards.Count + remainingCardCount);

                game = DaifugoGame.StartNextGame(result, settings, random);
            }
        }

        // 勝ち切れる時は、上がるまでの手数が少ない手を選ぶ（8 を 1 枚ずつでなく、ペアで出す）
        [TestCase("H8 C8 C9", "H8 C8")]
        [TestCase("H8 C8 D8 C9", "H8 C8 D8")]
        [TestCase("H8 C8 C9 D9", "H8 C8")]
        public void ChoosePlay_WinsOutWithFewestPlays(string hand, string expected)
        {
            DaifugoMoveEvaluation best = new DaifugoCpuStrategy().EvaluateMoves(
                CreateView(hand, null, DaifugoRuleSettings.Default)
            )[0];

            CollectionAssert.AreEquivalent(CardNotation.ParseCards(expected), best.Play.Cards);
            Assert.AreEqual(DaifugoMoveReason.WinOut, best.Reason);
        }

        // 3〜9 が 2 枚ずつとジョーカー 2 枚の山札で、8 切り・革命・スペ 3 返し・禁止上がり・砂嵐がある設定
        private static DaifugoRuleSettings CreateLowRankWinOutSettings()
        {
            List<Card> deck = Deck.Create(jokerCount: 0)
                .Where(card => card.Rank >= CardRank.Three && card.Rank <= CardRank.Nine)
                .Repeat(2)
                .AddCards(Card.Joker, 2);
            return DaifugoRuleSettings.Basic.With(
                isEightCutEnabled: true,
                isRevolutionEnabled: true,
                isSpadeThreeReturnEnabled: true,
                isForbiddenFinishEnabled: true,
                isSandstormEnabled: true,
                deck: deck
            );
        }

        // 勝ち切れるかは、手札の見積もりの分け方だけでなく、勝ち切れる分け方を探して判定する
        // 8 8 を出した残り（3 3 8 JK）は「3 3 JK の砂嵐 + 8」と見積もられ、どちらで上がっても反則上がりになるが、
        // 「8 JK の 8 切り + 3 3」に分ければ勝ち切れる。勝ち切る手の中では、ジョーカーを使う手を後に回し、枚数の多い 8 8 から出す
        [Test]
        public void EvaluateMoves_WinsOut_WithAnotherSplitOfRemainingHand()
        {
            DaifugoPlayerView view = CreateView(
                "H3 D3 D8 C8 C8 JK",
                null,
                CreateLowRankWinOutSettings(),
                otherHandCounts: new[] { 9, 11 }
            );

            IReadOnlyList<DaifugoMoveEvaluation> moves = new DaifugoCpuStrategy().EvaluateMoves(
                view
            );

            Assert.AreEqual(DaifugoMoveReason.WinOut, moves[0].Reason);
            Assert.AreEqual(2, moves[0].Play.Count);
            Assert.IsFalse(moves[0].Play.ContainsJoker);
        }

        // 勝ち切る手の中で、上がるまでの手数が同じなら弱い手から出す
        // ジョーカーが出終わっていれば、9 も 8 8 8（8 切り）も返されないので、弱い 8 8 8 から出す
        [Test]
        public void EvaluateMoves_WinsOut_FromWeakerPlay_WhenPlayCountIsSame()
        {
            DaifugoPlayerView view = CreateView(
                "H3 D3 H5 D8 C8 C8 D9 JK",
                null,
                CreateLowRankWinOutSettings(),
                otherHandCounts: new[] { 9, 11 },
                playedCards: "JK"
            );

            IReadOnlyList<DaifugoMoveEvaluation> moves = new DaifugoCpuStrategy().EvaluateMoves(
                view
            );

            Assert.AreEqual(DaifugoMoveReason.WinOut, moves[0].Reason);
            CollectionAssert.AreEquivalent(
                CardNotation.ParseCards("D8 C8 C8"),
                moves[0].Play.Cards
            );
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

        // ラッキーセブンが有効な場合、手札が残っていても、7 の 3 枚出しで上がれるなら出す
        [Test]
        public void ChoosePlay_FinishesWithLuckySeven()
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Basic.With(
                isLuckySevenEnabled: true
            );

            IReadOnlyList<DaifugoMoveEvaluation> moves = new DaifugoCpuStrategy().EvaluateMoves(
                CreateView("S3 S4 S7 H7 D7 HK", null, settings)
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards("S7 H7 D7"), moves[0].Play.Cards);
            Assert.AreEqual(DaifugoMoveReason.Finish, moves[0].Reason);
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
            const string playedCards = "S3 H3 D3 C3 S4 H4 D4 C4 S5 H5 D5 C5 JK JK";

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

        // 10 封じが有効な場合、10 を出すと 2 とジョーカーで返されなくなることを、返されるかの判定で考える
        // （残りが 10・2・ジョーカーだけなら、10 を出すと誰にも返されずに場が流れ、残りの A で上がれる）
        [Test]
        public void EvaluateMoves_ConsidersTenSealForControl()
        {
            List<Card> deck = CardNotation.ParseCards("S10 H10 SA S2 H2 JK");
            DaifugoRuleSettings withTenSeal = DaifugoRuleSettings.Basic.With(
                deck: deck,
                isTenSealEnabled: true
            );
            DaifugoRuleSettings withoutTenSeal = DaifugoRuleSettings.Basic.With(deck: deck);

            DaifugoMoveEvaluation with = new DaifugoCpuStrategy()
                .EvaluateMoves(CreateView("S10 SA", null, withTenSeal))
                .First(move => !move.IsPass && move.Play.Cards[0].Rank == CardRank.Ten);
            DaifugoMoveEvaluation without = new DaifugoCpuStrategy()
                .EvaluateMoves(CreateView("S10 SA", null, withoutTenSeal))
                .First(move => !move.IsPass && move.Play.Cards[0].Rank == CardRank.Ten);

            Assert.AreEqual(DaifugoMoveReason.WinOut, with.Reason);
            Assert.AreNotEqual(DaifugoMoveReason.WinOut, without.Reason);
        }

        // 6 バリア中は 8 切りが起きないので、8 を出しても場を流せるとは考えない
        // （8 切りで場を流して残りの 9 で上がれる、という見込みを立てない）
        [Test]
        public void EvaluateMoves_ConsidersSixBarrierForControl()
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Basic.With(
                isEightCutEnabled: true,
                isSixBarrierEnabled: true
            );

            DaifugoMoveEvaluation without = new DaifugoCpuStrategy()
                .EvaluateMoves(CreateView("S8 S9", "S7", settings))
                .First(move => !move.IsPass && move.Play.Cards[0].Rank == CardRank.Eight);
            DaifugoMoveEvaluation with = new DaifugoCpuStrategy()
                .EvaluateMoves(CreateView("S8 S9", "S7", settings, isSixBarrier: true))
                .First(move => !move.IsPass && move.Play.Cards[0].Rank == CardRank.Eight);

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
                isEmperorEnabled: true,
                isTenSealEnabled: true,
                isSixBarrierEnabled: true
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
        [TestCase(1, "UnevenDeal")]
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
                case "UnevenDeal":
                    settings = settings.With(isEvenDealEnabled: false);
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

        private static DaifugoGame CreateTwoFieldGame(params string[] hands)
        {
            return DaifugoGame.FromHands(
                hands.Select(hand => (IReadOnlyList<Card>)CardNotation.ParseCards(hand)).ToList(),
                startPlayer: 0,
                DaifugoRuleSettings.Basic.With(fieldCount: 2)
            );
        }

        // 場が 2 つ: 出せる方の場を選んで出す
        [Test]
        public void ChooseMove_TwoFields_ChoosesPlayableField()
        {
            DaifugoGame game = CreateTwoFieldGame("S2 S4 S5", "C4 C5 C6", "S7 H7 D9 C10");
            game.Play(0, CardNotation.ParseCards("S2"));
            game.Play(1, CardNotation.ParseCards("C4"), field: 1);

            DaifugoMoveEvaluation move = new DaifugoCpuStrategy().ChooseMove(
                DaifugoPlayerView.CreateForAllFields(game, 2)
            );

            Assert.IsFalse(move.IsPass);
            Assert.AreEqual(1, move.Field);
        }

        // 場が 2 つ: どちらかの場で上がれるなら、必ず上がる
        [Test]
        public void ChooseMove_TwoFields_FinishesOnEitherField()
        {
            DaifugoGame game = CreateTwoFieldGame("S6 S4 S5", "C3 H3 C5 C6", "S7 H7");
            game.Play(0, CardNotation.ParseCards("S6"));
            game.Play(1, CardNotation.ParseCards("C3 H3"), field: 1);

            DaifugoMoveEvaluation move = new DaifugoCpuStrategy().ChooseMove(
                DaifugoPlayerView.CreateForAllFields(game, 2)
            );

            Assert.AreEqual(1, move.Field);
            Assert.AreEqual(DaifugoMoveReason.Finish, move.Reason);
        }

        // 場が 2 つ: 一方の場が空なら、浮いた弱いカードをそこに出す（空の場の手が、もう一方の場の手より低く見積もられない）
        [Test]
        public void ChooseMove_TwoFields_LeadsWeakCardOnEmptyField()
        {
            DaifugoGame game = CreateTwoFieldGame(
                "S6 S4 H5 D7 C10 HJ",
                "S3 H9 D9 C9 CK",
                "D4 D5 H6 C7 S10"
            );
            game.Play(0, CardNotation.ParseCards("S6"));

            DaifugoMoveEvaluation move = new DaifugoCpuStrategy().ChooseMove(
                DaifugoPlayerView.CreateForAllFields(game, 1)
            );

            Assert.AreEqual(1, move.Field);
            CollectionAssert.AreEqual(CardNotation.ParseCards("S3"), move.Play.Cards);
        }

        // 場が 2 つ: スコアには両方の場の手が入り、パスは 1 つだけ入る
        [Test]
        public void EvaluateMoves_TwoFields_ContainsAllFieldsAndOnePass()
        {
            DaifugoGame game = CreateTwoFieldGame("S3 S4", "C5 C6 C7", "S7 S8");
            game.Play(0, CardNotation.ParseCards("S4"));

            IReadOnlyList<DaifugoMoveEvaluation> moves = new DaifugoCpuStrategy().EvaluateMoves(
                DaifugoPlayerView.CreateForAllFields(game, 1)
            );

            Assert.AreEqual(game.GetLegalPlays(1, 0).Count, moves.Count(move => move.Field == 0));
            Assert.AreEqual(game.GetLegalPlays(1, 1).Count, moves.Count(move => move.Field == 1));
            Assert.AreEqual(1, moves.Count(move => move.IsPass));
        }

        // 色縛りが有効な場合、同じ強さの手が複数あれば、色縛りになる手を出す
        [Test]
        public void ChoosePlay_PrefersColorLock_WhenSameStrength()
        {
            CardPlay play = new DaifugoCpuStrategy().ChoosePlay(
                CreateView(
                    "S6 S7 S8 H6 H7 H8 CK",
                    "D3 D4 D5",
                    DaifugoRuleSettings.Basic.With(isColorLockEnabled: true)
                )
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards("H6 H7 H8"), play.Cards);
        }
    }
}
