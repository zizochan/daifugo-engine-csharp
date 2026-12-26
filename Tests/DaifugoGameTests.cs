using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

namespace Zizo.Daifugo.Tests
{
    public class DaifugoGameTests
    {
        // 最初の手番を決めるカード（既定は♦3）
        private static readonly Card DiamondThree = Card.Parse("D3");
        private static readonly Card ClubThree = Card.Parse("C3");

        private const int PlayerCount = 4;

        private static DaifugoGame CreateGame(int startPlayer, params string[] hands)
        {
            return DaifugoGame.FromHands(
                hands.Select(hand => (IReadOnlyList<Card>)CardNotation.ParseCards(hand)).ToList(),
                startPlayer,
                DaifugoRuleSettings.Basic
            );
        }

        private static List<Card> Cards(string text)
        {
            return CardNotation.ParseCards(text);
        }

        // 出したカードは手札から場に移り、次のプレイヤーの手番になる
        [Test]
        public void Play_MovesCardsToFieldAndAdvancesTurn()
        {
            DaifugoGame game = CreateGame(0, "S3 S4", "S5 S6", "S7 S8", "S9 S10");

            DaifugoActionResult result = game.Play(0, Cards("S3"));

            Assert.AreEqual(1, result.NextPlayer);
            Assert.AreEqual(1, game.CurrentPlayer);
            Assert.AreEqual(0, game.FieldPlayer);
            CollectionAssert.AreEqual(Cards("S3"), game.FieldPlay.Cards);
            CollectionAssert.AreEqual(Cards("S4"), game.GetHand(0));
        }

        // 場に出したプレイヤー以外の全員がパスすると場が流れ、場に出したプレイヤーから再開する
        [Test]
        public void Pass_ClearsField_WhenAllOthersPassed()
        {
            DaifugoGame game = CreateGame(0, "S3 S4", "S5 S6", "S7 S8", "S9 S10");
            game.Play(0, Cards("S3"));
            game.Play(1, Cards("S5"));

            Assert.IsFalse(game.Pass(2).IsFieldCleared);
            Assert.IsFalse(game.Pass(3).IsFieldCleared);
            DaifugoActionResult result = game.Pass(0);

            Assert.IsTrue(result.IsFieldCleared);
            Assert.IsNull(game.FieldPlay);
            Assert.AreEqual(DaifugoGame.NoPlayer, game.FieldPlayer);
            Assert.AreEqual(1, game.CurrentPlayer);
        }

        // 最後に出したプレイヤーが上がっていた場合、場が流れた後はその次のプレイヤーから
        [Test]
        public void Pass_LeadGoesToNextPlayer_WhenFieldPlayerFinished()
        {
            DaifugoGame game = CreateGame(0, "S2", "S3 S4", "S5 S6", "S7 S8");

            DaifugoActionResult playResult = game.Play(0, Cards("S2"));
            Assert.IsTrue(playResult.IsPlayerFinished);
            game.Pass(1);
            game.Pass(2);
            DaifugoActionResult passResult = game.Pass(3);

            Assert.IsTrue(passResult.IsFieldCleared);
            Assert.AreEqual(1, game.CurrentPlayer);
            CollectionAssert.AreEqual(new[] { 0 }, game.FinishOrder);
        }

        // 手番は上がったプレイヤーを飛ばす
        [Test]
        public void Play_SkipsFinishedPlayers()
        {
            DaifugoGame game = CreateGame(3, "S3 S4", "S5", "S7 S8", "S9 S10");
            game.Play(3, Cards("S9"));
            game.Pass(0);
            game.Pass(1);
            game.Pass(2);
            game.Play(3, Cards("S10"));
            game.Pass(0);
            game.Pass(1);
            game.Pass(2);

            // プレイヤー 3 が上がった後は、プレイヤー 0 から
            Assert.AreEqual(0, game.CurrentPlayer);
            game.Play(0, Cards("S3"));
            game.Play(1, Cards("S5"));

            Assert.AreEqual(2, game.CurrentPlayer);
            game.Pass(2);
            // 上がったプレイヤー 3 を飛ばして 0 へ
            Assert.AreEqual(0, game.CurrentPlayer);
        }

        // 残りが 1 人になったらゲーム終了。残ったプレイヤーが最下位になる
        [Test]
        public void Play_EndsGame_WhenOnlyOnePlayerRemains()
        {
            DaifugoGame game = CreateGame(0, "S2", "S3", "S4", "S5");
            game.Play(0, Cards("S2"));
            game.Pass(1);
            game.Pass(2);
            game.Pass(3);
            game.Play(1, Cards("S3"));

            DaifugoActionResult result = game.Play(2, Cards("S4"));

            Assert.IsTrue(result.IsGameOver);
            Assert.AreEqual(3, result.LastPlacePlayer);
            Assert.AreEqual(DaifugoGame.NoPlayer, result.NextPlayer);
            Assert.AreEqual(DaifugoPhase.Finished, game.Phase);
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, game.FinishOrder);
            Assert.AreEqual(DaifugoTitle.Daihinmin, game.GetResult().Titles[3]);
        }

        // 不正な操作は例外
        [Test]
        public void InvalidActions_Throw()
        {
            DaifugoGame game = CreateGame(0, "S4 S5", "S3 S6", "S7 S8", "S9 S10");

            // 場が空の時はパスできない
            Assert.IsFalse(game.CanPass(0));
            Assert.Throws<InvalidOperationException>(() => game.Pass(0));
            // 手番以外は出せない
            Assert.Throws<InvalidOperationException>(() => game.Play(1, Cards("S6")));
            // 持っていないカードは出せない
            Assert.Throws<InvalidOperationException>(() => game.Play(0, Cards("S6")));

            game.Play(0, Cards("S4"));
            // 場の S4 より弱いカードは出せず、強いカードは出せる
            Assert.IsNull(game.FindPlay(1, Cards("S3")));
            Assert.Throws<InvalidOperationException>(() => game.Play(1, Cards("S3")));
            Assert.IsNotNull(game.FindPlay(1, Cards("S6")));
        }

        // 1 ゲーム目は全員に同じ枚数を配り、♦3 を持っているプレイヤー（♦3 が抜かれていたら一番弱いカードの持ち主）から始める
        [Test]
        public void StartFirstGame_DealsEvenlyAndStartsFromDiamondThreeHolder()
        {
            DaifugoGame game = DaifugoGame.StartFirstGame(
                PlayerCount,
                new DefaultRandomSource(seed: 1)
            );

            List<int> handCounts = Enumerable
                .Range(0, PlayerCount)
                .Select(player => game.GetHand(player).Count)
                .ToList();
            CollectionAssert.AreEqual(new[] { 13, 13, 13, 13 }, handCounts);
            Assert.AreEqual(DaifugoPhase.Playing, game.Phase);
            AssertStartsFromStartCardOrWeakestHolder(game);
        }

        // 2 ゲーム目以降は、大富豪・富豪が渡すカードを選ぶと、大貧民・貧民の強いカードと交換する。その後、大貧民から始める
        [Test]
        public void StartNextGame_ExchangesCardsAndStartsFromDaihinmin()
        {
            // 1 位: 2, 2 位: 0, 3 位: 3, 4 位: 1
            var previousResult = new DaifugoGameResult(new[] { 2, 0, 3, 1 });
            DaifugoGame game = DaifugoGame.StartNextGame(
                previousResult,
                DaifugoRuleSettings.Default,
                new DefaultRandomSource(seed: 1)
            );

            Assert.AreEqual(DaifugoPhase.Exchanging, game.Phase);
            Assert.AreEqual(2, game.PendingExchanges.Count);
            // 選ぶまでは、どのカードも移動しない
            Assert.AreEqual(0, game.ExchangeRecords.Count);
            List<Card> daifugoHand = game.GetHand(2).ToList();
            List<Card> daihinminHand = game.GetHand(1).ToList();
            List<Card> chosen = daifugoHand.Take(2).ToList();
            IReadOnlyList<Card> strongest = DaifugoRules.GetStrongestCards(daihinminHand, 2);

            DaifugoExchangeRequest daifugoRequest = game.FindPendingExchange(2);
            Assert.AreEqual(1, daifugoRequest.Receiver);
            Assert.AreEqual(
                DaifugoRuleSettings.DefaultDaifugoExchangeCardCount,
                daifugoRequest.CardCount
            );
            game.GiveExchangeCards(2, chosen);
            Assert.AreEqual(DaifugoPhase.Exchanging, game.Phase);
            // 大貧民の一番強い 2 枚と、大富豪が選んだ 2 枚が入れ替わる
            Assert.AreEqual(2, game.ExchangeRecords.Count);
            CollectionAssert.AreEquivalent(
                daifugoHand.RemoveCards(chosen).AddCards(strongest),
                game.GetHand(2)
            );
            CollectionAssert.AreEquivalent(
                daihinminHand.RemoveCards(strongest).AddCards(chosen),
                game.GetHand(1)
            );

            game.GiveExchangeCards(0, game.GetHand(0).Take(1).ToList());

            Assert.AreEqual(DaifugoPhase.Playing, game.Phase);
            Assert.AreEqual(1, game.CurrentPlayer);
            Assert.AreEqual(4, game.ExchangeRecords.Count);
        }

        // 手札の枚数を揃える: 人数で割って余る枚数を配る前に抜く。ジョーカーは抜かず、抜くカードは毎回変わる
        [TestCase(4, 2)]
        [TestCase(5, 2)]
        [TestCase(4, 3)]
        [TestCase(6, 1)]
        public void StartFirstGame_EvenDeal_RemovesOnlyNumberCards(int playerCount, int jokerCount)
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Default.With(
                playerCount: playerCount,
                deck: Deck.Create(jokerCount)
            );
            var removedCards = new HashSet<string>();

            for (int seed = 0; seed < 30; seed++)
            {
                DaifugoGame game = DaifugoGame.StartFirstGame(
                    settings,
                    new DefaultRandomSource(seed)
                );
                List<Card> dealtCards = Enumerable
                    .Range(0, playerCount)
                    .SelectMany(player => game.GetHand(player))
                    .ToList();

                for (int player = 0; player < playerCount; player++)
                {
                    Assert.AreEqual((52 + jokerCount) / playerCount, game.GetHand(player).Count);
                }

                Assert.AreEqual(jokerCount, dealtCards.Count(card => card.IsJoker));
                List<Card> removed = settings.DeckCards.RemoveCards(dealtCards);
                Assert.AreEqual(settings.EvenDealRemovedCardCount, removed.Count);
                removedCards.Add(CardNotation.Format(removed));
                AssertStartsFromStartCardOrWeakestHolder(game);

                // 抜いたカードは見えない（プレイヤーに見せる山札には、抜いたカードも入っている）
                CollectionAssert.AreEquivalent(
                    settings.DeckCards,
                    DaifugoPlayerView.Create(game, 0).Settings.PossibleCards
                );
            }

            Assert.Greater(removedCards.Count, 1);
        }

        // 手札の枚数を揃えるのは、2 ゲーム目以降も同じ
        [Test]
        public void StartNextGame_EvenDeal_DealsSameCount()
        {
            DaifugoGame game = DaifugoGame.StartNextGame(
                new DaifugoGameResult(new[] { 0, 1, 2, 3, 4 }),
                DaifugoRuleSettings.Default.With(
                    playerCount: 5,
                    daifugoExchangeCardCount: 0,
                    fugoExchangeCardCount: 0
                ),
                new DefaultRandomSource(seed: 1)
            );

            for (int player = 0; player < 5; player++)
            {
                Assert.AreEqual(10, game.GetHand(player).Count);
            }
        }

        // ルール設定の人数・ジョーカーの枚数で配る（手札の枚数を揃えない場合は、山札を全て配り、差は 1 枚まで）
        [TestCase(3, 0)]
        [TestCase(5, 2)]
        [TestCase(6, 1)]
        public void StartFirstGame_DealsBySettings(int playerCount, int jokerCount)
        {
            var settings = DaifugoRuleSettings.Basic.With(
                playerCount: playerCount,
                deck: Deck.Create(jokerCount),
                isEvenDealEnabled: false
            );
            DaifugoGame game = DaifugoGame.StartFirstGame(
                settings,
                new DefaultRandomSource(seed: 1)
            );

            List<Card> allCards = Enumerable
                .Range(0, playerCount)
                .SelectMany(player => game.GetHand(player))
                .ToList();
            List<int> handCounts = Enumerable
                .Range(0, playerCount)
                .Select(player => game.GetHand(player).Count)
                .ToList();
            Assert.AreEqual(playerCount, game.PlayerCount);
            Assert.AreSame(settings, game.Settings);
            Assert.AreEqual(52 + jokerCount, allCards.Count);
            Assert.AreEqual(jokerCount, allCards.Count(card => card.IsJoker));
            Assert.LessOrEqual(handCounts.Max() - handCounts.Min(), 1);
            CollectionAssert.Contains(game.GetHand(game.CurrentPlayer), DiamondThree);
        }

        // 人数だけを指定した場合は、ジョーカーは既定の枚数
        [Test]
        public void StartFirstGame_WithPlayerCount_UsesDefaultJokerCount()
        {
            DaifugoGame game = DaifugoGame.StartFirstGame(
                PlayerCount,
                new DefaultRandomSource(seed: 1)
            );

            Assert.AreEqual(
                Deck.DefaultJokerCount,
                game.Settings.DeckCards.Count(card => card.IsJoker)
            );
            Assert.IsTrue(game.Settings.IsEightCutEnabled);
            Assert.IsTrue(game.Settings.IsElevenBackEnabled);
        }

        // 設定を指定せずに手札から始めた場合、ルールは既定（特殊ルールあり）になる
        [Test]
        public void FromHands_WithoutSettings_UsesDefaultRules()
        {
            DaifugoGame game = DaifugoGame.FromHands(new[] { Cards("S3"), Cards("S4") }, 0);

            Assert.IsTrue(game.Settings.IsStairsEnabled);
            Assert.IsTrue(game.Settings.IsEightCutEnabled);
            Assert.IsTrue(game.Settings.IsRevolutionEnabled);
            Assert.IsTrue(game.Settings.IsSuitLockEnabled);
            Assert.IsTrue(game.Settings.IsElevenBackEnabled);
        }

        // 2 ゲーム目以降も、ルール設定のジョーカーの枚数で配る
        [Test]
        public void StartNextGame_DealsBySettings()
        {
            var previousResult = new DaifugoGameResult(new[] { 2, 0, 3, 1, 4 });
            var settings = DaifugoRuleSettings.Basic.With(playerCount: 5, deck: Deck.Create(2));
            DaifugoGame game = DaifugoGame.StartNextGame(
                previousResult,
                settings,
                new DefaultRandomSource(seed: 1)
            );

            int jokerCount = Enumerable
                .Range(0, 5)
                .Sum(player => game.GetHand(player).Count(card => card.IsJoker));
            Assert.AreSame(settings, game.Settings);
            Assert.AreEqual(2, jokerCount);
            Assert.AreEqual(DaifugoPhase.Exchanging, game.Phase);
        }

        // ルール設定の人数が前のゲームと違う場合は例外
        [Test]
        public void StartNextGame_Throws_WhenPlayerCountDiffers()
        {
            var previousResult = new DaifugoGameResult(new[] { 0, 1, 2, 3 });

            Assert.Throws<ArgumentException>(() =>
                DaifugoGame.StartNextGame(
                    previousResult,
                    DaifugoRuleSettings.Basic.With(playerCount: 5),
                    new DefaultRandomSource(seed: 1)
                )
            );
        }

        // 手札を指定して始めた場合、設定の人数は手札の数になり、山札は設定のまま
        [Test]
        public void FromHands_SettingsReflectsHands()
        {
            DaifugoGame game = CreateGame(0, "S3 JK", "S4 JK", "S5");

            Assert.AreEqual(3, game.Settings.PlayerCount);
            CollectionAssert.AreEqual(DaifugoRuleSettings.Basic.DeckCards, game.Settings.DeckCards);
        }

        // ジョーカーが 2 枚の場合、ジョーカー 2 枚のペアは数字のペアより強い
        [Test]
        public void Play_TwoJokerPairBeatsNumberPair()
        {
            DaifugoGame game = CreateGame(0, "S2 H2 S3", "JK JK S4");
            game.Play(0, Cards("S2 H2"));

            DaifugoActionResult result = game.Play(1, Cards("JK JK"));

            Assert.AreEqual(Card.JokerStrength, result.Play.Strength);
            Assert.AreEqual(1, game.FieldPlayer);
        }

        // 交換で渡す枚数が違う場合は例外
        [Test]
        public void GiveExchangeCards_Throws_WhenCountIsWrong()
        {
            var previousResult = new DaifugoGameResult(new[] { 0, 1, 2, 3 });
            DaifugoGame game = DaifugoGame.StartNextGame(
                previousResult,
                DaifugoRuleSettings.Default,
                new DefaultRandomSource(seed: 1)
            );

            Assert.Throws<InvalidOperationException>(() =>
                game.GiveExchangeCards(0, game.GetHand(0).Take(1).ToList())
            );
            Assert.Throws<InvalidOperationException>(() =>
                game.GiveExchangeCards(3, game.GetHand(3).Take(2).ToList())
            );
        }

        // 2 人・交換 2 枚で、2 ゲーム目のカード交換を始める（0 が大富豪、1 が大貧民）
        private static DaifugoGame StartTwoPlayerExchange(bool isReceiveFirst)
        {
            return DaifugoGame.StartNextGame(
                new DaifugoGameResult(new[] { 0, 1 }),
                DaifugoRuleSettings.Basic.With(
                    playerCount: 2,
                    deck: Cards("S3 H4 D5 C6 S7 H8 D9 CT"),
                    isExchangeReceiveFirstEnabled: isReceiveFirst
                ),
                new DefaultRandomSource(seed: 1)
            );
        }

        // これから受け取るカードは、まだ手札にないので渡せない（例外になり、状態は変わらない）
        [Test]
        public void GiveExchangeCards_Throws_WhenChoosingCardsToBeReceived()
        {
            DaifugoGame game = StartTwoPlayerExchange(isReceiveFirst: false);
            IReadOnlyList<Card> toBeReceived = DaifugoRules.GetStrongestCards(game.GetHand(1), 2);

            Assert.Throws<InvalidOperationException>(() => game.GiveExchangeCards(0, toBeReceived));

            Assert.AreEqual(DaifugoPhase.Exchanging, game.Phase);
            Assert.AreEqual(0, game.ExchangeRecords.Count);
            Assert.AreEqual(4, game.GetHand(0).Count);
            Assert.AreEqual(4, game.GetHand(1).Count);
        }

        // 手札を全て渡す時に、GetHand() の戻り値をそのまま渡しても、元の手札だけが渡る（受け取ったカードは渡さない）
        [Test]
        public void GiveExchangeCards_GivesOnlyOriginalCards_WhenPassingLiveHand()
        {
            DaifugoGame game = DaifugoGame.StartNextGame(
                new DaifugoGameResult(new[] { 0, 1 }),
                DaifugoRuleSettings.Basic.With(
                    playerCount: 2,
                    deck: Cards("S3 H4 D5 C6"),
                    daifugoExchangeCardCount: 2
                ),
                new DefaultRandomSource(seed: 1)
            );
            List<Card> daifugoHand = game.GetHand(0).ToList();
            List<Card> daihinminHand = game.GetHand(1).ToList();

            game.GiveExchangeCards(0, game.GetHand(0));

            CollectionAssert.AreEquivalent(daihinminHand, game.GetHand(0));
            CollectionAssert.AreEquivalent(daifugoHand, game.GetHand(1));
        }

        // 先に受け取るルールでは、始めた時に大貧民の強いカードを受け取っていて、そのまま渡し返すこともできる
        [Test]
        public void GiveExchangeCards_CanReturnReceivedCards_WhenReceiveFirst()
        {
            DaifugoGame game = StartTwoPlayerExchange(isReceiveFirst: true);
            IReadOnlyList<Card> received = game.ExchangeRecords.Single().Cards;
            Assert.AreEqual(6, game.GetHand(0).Count);
            CollectionAssert.IsSubsetOf(received, game.GetHand(0));

            game.GiveExchangeCards(0, received);

            Assert.AreEqual(DaifugoPhase.Playing, game.Phase);
            Assert.AreEqual(2, game.ExchangeRecords.Count);
            Assert.AreEqual(4, game.GetHand(0).Count);
            CollectionAssert.IsSubsetOf(received, game.GetHand(1));
        }

        // 逆のカード交換: 大貧民・貧民が渡すカードを選ぶと、大富豪・富豪の強いカードと交換する。最初の手番は大貧民のまま
        [Test]
        public void StartNextGame_ReversesExchangeRoles_WhenReverseExchange()
        {
            // 1 位: 2, 2 位: 0, 3 位: 3, 4 位: 1
            DaifugoGame game = DaifugoGame.StartNextGame(
                new DaifugoGameResult(new[] { 2, 0, 3, 1 }),
                DaifugoRuleSettings.Default.With(isReverseExchangeEnabled: true),
                new DefaultRandomSource(seed: 1)
            );

            // 大富豪・富豪は選ばない
            Assert.IsNull(game.FindPendingExchange(2));
            Assert.IsNull(game.FindPendingExchange(0));
            DaifugoExchangeRequest daihinminRequest = game.FindPendingExchange(1);
            Assert.AreEqual(2, daihinminRequest.Receiver);
            Assert.AreEqual(2, daihinminRequest.CardCount);
            DaifugoExchangeRequest hinminRequest = game.FindPendingExchange(3);
            Assert.AreEqual(0, hinminRequest.Receiver);
            Assert.AreEqual(1, hinminRequest.CardCount);

            List<Card> daifugoHand = game.GetHand(2).ToList();
            List<Card> daihinminHand = game.GetHand(1).ToList();
            List<Card> chosen = daihinminHand.Take(2).ToList();
            IReadOnlyList<Card> strongest = DaifugoRules.GetStrongestCards(daifugoHand, 2);
            game.GiveExchangeCards(1, chosen);
            CollectionAssert.AreEquivalent(
                daifugoHand.RemoveCards(strongest).AddCards(chosen),
                game.GetHand(2)
            );
            CollectionAssert.AreEquivalent(
                daihinminHand.RemoveCards(chosen).AddCards(strongest),
                game.GetHand(1)
            );

            game.GiveExchangeCards(3, game.GetHand(3).Take(1).ToList());

            Assert.AreEqual(DaifugoPhase.Playing, game.Phase);
            Assert.AreEqual(1, game.CurrentPlayer);
        }

        // 逆のカード交換で、先に受け取るルールなら、始めた時に大貧民が大富豪の強いカードを受け取っている
        [Test]
        public void StartNextGame_GivesDaifugoCardsFirst_WhenReverseExchangeAndReceiveFirst()
        {
            DaifugoGame game = DaifugoGame.StartNextGame(
                new DaifugoGameResult(new[] { 0, 1 }),
                DaifugoRuleSettings.Basic.With(
                    playerCount: 2,
                    deck: Cards("S3 H4 D5 C6 S7 H8 D9 CT"),
                    isExchangeReceiveFirstEnabled: true,
                    isReverseExchangeEnabled: true
                ),
                new DefaultRandomSource(seed: 1)
            );

            DaifugoExchangeRecord record = game.ExchangeRecords.Single();
            Assert.AreEqual(0, record.Giver);
            Assert.AreEqual(1, record.Receiver);
            Assert.AreEqual(6, game.GetHand(1).Count);

            game.GiveExchangeCards(1, record.Cards);

            Assert.AreEqual(DaifugoPhase.Playing, game.Phase);
            Assert.AreEqual(4, game.GetHand(0).Count);
            Assert.AreEqual(4, game.GetHand(1).Count);
        }

        // 手札の枚数が揃っていなくて、交換する枚数が大富豪の手札より多い場合も、手札の枚数だけ渡し合って終えられる
        // （身分を逆にした両方で確かめるので、どちらかは大富豪の手札の方が少ない）
        [Test]
        public void StartNextGame_LimitsExchangeCardCount_ToBothHands()
        {
            foreach (int[] finishOrder in new[] { new[] { 0, 1 }, new[] { 1, 0 } })
            {
                DaifugoGame game = DaifugoGame.StartNextGame(
                    new DaifugoGameResult(finishOrder),
                    DaifugoRuleSettings.Basic.With(
                        playerCount: 2,
                        deck: Cards("S3 S4 S5 S6 S7"),
                        isEvenDealEnabled: false,
                        daifugoExchangeCardCount: 5
                    ),
                    new DefaultRandomSource(seed: 1)
                );

                Assert.AreEqual(2, game.PendingExchanges.Single().CardCount);
                FinishExchanges(game);
                Assert.AreEqual(DaifugoPhase.Playing, game.Phase);
            }
        }

        // 交換する枚数はルール設定で変えられる（大富豪 ⇔ 大貧民 3 枚、富豪 ⇔ 貧民 2 枚）
        [Test]
        public void StartNextGame_UsesExchangeCardCountsFromSettings()
        {
            var previousResult = new DaifugoGameResult(new[] { 0, 1, 2, 3 });
            DaifugoGame game = DaifugoGame.StartNextGame(
                previousResult,
                DaifugoRuleSettings.Basic.With(
                    daifugoExchangeCardCount: 3,
                    fugoExchangeCardCount: 2
                ),
                new DefaultRandomSource(seed: 1)
            );

            Assert.AreEqual(3, game.FindPendingExchange(0).CardCount);
            Assert.AreEqual(2, game.FindPendingExchange(1).CardCount);

            game.GiveExchangeCards(0, game.GetHand(0).Take(3).ToList());
            game.GiveExchangeCards(1, game.GetHand(1).Take(2).ToList());

            Assert.AreEqual(
                3,
                game.ExchangeRecords.Single(record => record.Giver == 3).Cards.Count
            );
            Assert.AreEqual(
                2,
                game.ExchangeRecords.Single(record => record.Giver == 2).Cards.Count
            );

            Assert.AreEqual(DaifugoPhase.Playing, game.Phase);
        }

        // 交換する枚数が 0 の身分どうしは交換しない。全て 0 なら、交換せずにすぐ始める
        [Test]
        public void StartNextGame_SkipsExchange_WhenCardCountIsZero()
        {
            var previousResult = new DaifugoGameResult(new[] { 0, 1, 2, 3 });
            DaifugoGame fugoOnlyGame = DaifugoGame.StartNextGame(
                previousResult,
                DaifugoRuleSettings.Basic.With(daifugoExchangeCardCount: 0),
                new DefaultRandomSource(seed: 1)
            );
            Assert.IsNull(fugoOnlyGame.FindPendingExchange(0));
            Assert.AreEqual(1, fugoOnlyGame.FindPendingExchange(1).CardCount);

            DaifugoGame noExchangeGame = DaifugoGame.StartNextGame(
                previousResult,
                DaifugoRuleSettings.Basic.With(
                    daifugoExchangeCardCount: 0,
                    fugoExchangeCardCount: 0
                ),
                new DefaultRandomSource(seed: 1)
            );
            Assert.AreEqual(DaifugoPhase.Playing, noExchangeGame.Phase);
            Assert.AreEqual(0, noExchangeGame.ExchangeRecords.Count);
            Assert.AreEqual(3, noExchangeGame.CurrentPlayer);
        }

        // 交換する枚数が大貧民の手札より多い場合は、手札の枚数だけ渡し合う（52 人・ジョーカーなしなら 1 人 1 枚）
        [Test]
        public void StartNextGame_LimitsExchangeCardCountToHandCount()
        {
            const int ManyPlayerCount = 52;
            var previousResult = new DaifugoGameResult(
                Enumerable.Range(0, ManyPlayerCount).ToArray()
            );
            DaifugoGame game = DaifugoGame.StartNextGame(
                previousResult,
                DaifugoRuleSettings.Basic.With(playerCount: ManyPlayerCount, deck: Deck.Create(0)),
                new DefaultRandomSource(seed: 1)
            );

            Assert.AreEqual(1, game.FindPendingExchange(0).CardCount);
            Assert.AreEqual(1, game.FindPendingExchange(1).CardCount);
            Card daihinminCard = game.GetHand(ManyPlayerCount - 1).Single();

            FinishExchanges(game);

            Assert.AreEqual(daihinminCard, game.GetHand(0).Single());
            Assert.AreEqual(1, game.GetHand(ManyPlayerCount - 1).Count);
        }

        // 選ぶのを待っていることに、選んだもの（DaifugoChoiceAnswer）を渡すと、種類に応じて渡す・捨てる・数字を指定する
        [Test]
        public void ResolveChoice_ResolvesPendingChoiceByKind()
        {
            DaifugoGame giveGame = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(isSevenPassEnabled: true),
                0,
                "S7 S3 SK",
                "D4 D5",
                "C4 C5"
            );
            giveGame.Play(0, Cards("S7"));
            DaifugoActionResult giveResult = giveGame.ResolveChoice(
                0,
                DaifugoChoiceAnswer.FromCards(Cards("S3"))
            );
            Assert.AreEqual(DaifugoChoiceKind.GiveCards, giveResult.ResolvedChoice.Kind);
            CollectionAssert.Contains(giveGame.GetHand(1), Card.Parse("S3"));

            DaifugoGame bombGame = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(isQueenBomberEnabled: true),
                0,
                "SQ S3 SK",
                "D4 D5",
                "C4 C5"
            );
            bombGame.Play(0, Cards("SQ"));
            DaifugoActionResult bombResult = bombGame.ResolveChoice(
                0,
                DaifugoChoiceAnswer.FromRanks(new[] { CardRank.Four })
            );
            Assert.AreEqual(DaifugoChoiceKind.BombRanks, bombResult.ResolvedChoice.Kind);
            CollectionAssert.AreEqual(Cards("D5"), bombGame.GetHand(1));
        }

        // 選ぶのを待っていない時・選んだものが null・選んだものの種類が違う時は例外
        [Test]
        public void ResolveChoice_Throws_WhenInvalid()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(isSevenPassEnabled: true),
                0,
                "S7 S3 SK",
                "D4 D5"
            );
            Assert.Throws<InvalidOperationException>(() =>
                game.ResolveChoice(0, DaifugoChoiceAnswer.FromCards(Cards("S3")))
            );

            game.Play(0, Cards("S7"));

            Assert.Throws<ArgumentNullException>(() => game.ResolveChoice(0, null));
            Assert.Throws<InvalidOperationException>(() =>
                game.ResolveChoice(0, DaifugoChoiceAnswer.FromRanks(new[] { CardRank.Four }))
            );
        }

        // 履歴には、出した・パスした・選んだ結果が、行われた順に残る（戻り値と同じもの）
        [Test]
        public void History_RecordsActionResultsInOrder()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic,
                0,
                "S3 S4",
                "S5 S6",
                "S7 S8"
            );
            Assert.AreEqual(0, game.History.Count);

            DaifugoActionResult first = game.Play(0, Cards("S3"));
            DaifugoActionResult second = game.Play(1, Cards("S5"));
            DaifugoActionResult third = game.Pass(2);

            Assert.AreEqual(3, game.History.Count);
            Assert.AreSame(first, game.History[0]);
            Assert.AreSame(second, game.History[1]);
            Assert.AreSame(third, game.History[2]);
            Assert.IsTrue(game.History[2].IsPass);
        }

        // 7 渡しなどで選んだ結果も履歴に残る（ResolveChoice() で選んでも 1 回だけ）
        [Test]
        public void History_RecordsResolvedChoiceOnce()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(isSevenPassEnabled: true),
                0,
                "S7 S3 SK",
                "D4 D5",
                "C4 C5"
            );
            game.Play(0, Cards("S7"));
            game.ResolveChoice(0, DaifugoChoiceAnswer.FromCards(Cards("S3")));

            Assert.AreEqual(2, game.History.Count);
            Assert.AreEqual(DaifugoChoiceKind.GiveCards, game.History[1].ResolvedChoice.Kind);
            CollectionAssert.AreEqual(Cards("S3"), game.History[1].ChosenCards);
        }

        // 手札を差し替えると、手番・場はそのままで、差し替えた手札で続けられる（全て出せば上がる）
        [Test]
        public void SetHand_ReplacesHandAndKeepsField()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic,
                0,
                "S3 S4 H9",
                "S5 S6 S7 D8",
                "C7 C8"
            );
            game.Play(0, Cards("S4"));

            game.SetHand(1, Cards("H6 S5"));

            CollectionAssert.AreEqual(Cards("S5 H6"), game.GetHand(1));
            Assert.AreEqual(1, game.CurrentPlayer);
            Assert.AreEqual(Card.Parse("S4"), game.FieldPlay.Cards.Single());

            game.Play(1, Cards("S5"));
            DaifugoActionResult result = game.Play(2, Cards("C7"));
            Assert.IsFalse(result.IsPlayerFinished);
        }

        // 差し替えた手札を 1 回で全て出すと、そのまま上がる
        [Test]
        public void SetHand_PlayingWholeHandFinishes()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic,
                0,
                "S3 S4 H9",
                "S5 S6",
                "S7 S8"
            );

            game.SetHand(0, Cards("H9"));
            DaifugoActionResult result = game.Play(0, Cards("H9"));

            Assert.IsTrue(result.IsPlayerFinished);
            CollectionAssert.AreEqual(new[] { 0 }, game.FinishOrder);
        }

        // 手番を変えると、そのプレイヤーから出せて、その後は普通に次のプレイヤーへ回る
        [Test]
        public void SetCurrentPlayer_ChangesTurn()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic,
                0,
                "S3 S4",
                "S5 S6",
                "S7 S8"
            );

            game.SetCurrentPlayer(2);

            Assert.AreEqual(2, game.CurrentPlayer);
            Assert.Throws<InvalidOperationException>(() => game.Play(0, Cards("S3")));
            DaifugoActionResult result = game.Play(2, Cards("S7"));
            Assert.AreEqual(0, result.NextPlayer);
        }

        // 上がったプレイヤーや、選ぶのを待っている間は、手番を変えられない
        [Test]
        public void SetCurrentPlayer_RejectsFinishedPlayerAndPendingChoice()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(isSevenPassEnabled: true),
                0,
                "S3",
                "S7 S6",
                "C8 C9"
            );
            game.Play(0, Cards("S3"));
            Assert.Throws<InvalidOperationException>(() => game.SetCurrentPlayer(0));

            game.Play(1, Cards("S7"));
            Assert.IsNotNull(game.PendingChoice);
            Assert.Throws<InvalidOperationException>(() => game.SetCurrentPlayer(2));
        }

        // 空の手札や、上がったプレイヤーの手札には差し替えられない
        [Test]
        public void SetHand_RejectsEmptyHandAndFinishedPlayer()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic,
                0,
                "S3",
                "S5 S6",
                "S7 S8"
            );
            Assert.Throws<ArgumentException>(() => game.SetHand(1, Cards("")));

            game.Play(0, Cards("S3"));
            Assert.Throws<InvalidOperationException>(() => game.SetHand(0, Cards("H3")));
        }

        // 複製を進めても、元のゲームは変わらない
        [Test]
        public void Clone_IsIndependentOfOriginal()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Default,
                0,
                "S3 S4 H9",
                "S5 S6",
                "S7 S8"
            );
            game.Play(0, Cards("S3"));

            DaifugoGame clone = game.Clone();
            clone.Play(1, Cards("S5"));
            clone.Pass(2);

            Assert.AreEqual(1, game.CurrentPlayer);
            Assert.AreEqual(Card.Parse("S3"), game.FieldPlay.Cards.Single());
            Assert.AreEqual(2, game.GetHand(1).Count);
            Assert.AreEqual(1, game.History.Count);
            Assert.AreEqual(1, game.GetHand(1).Count - clone.GetHand(1).Count);
            Assert.AreEqual(3, clone.History.Count);

            // 元のゲームも、複製とは別に進められる
            game.Play(1, Cards("S6"));
            Assert.AreEqual(Card.Parse("S5"), clone.FieldPlay.Cards.Single());
        }

        // 選ぶのを待っている途中・カード交換の途中でも複製でき、それぞれ別に続けられる
        [Test]
        public void Clone_CopiesPendingChoiceAndExchange()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(isSevenPassEnabled: true, isTenDiscardEnabled: true),
                0,
                "S7 S8 S9 ST S3 SK HK",
                "D4 D5",
                "C4 C5"
            );
            game.Play(0, Cards("S7 S8 S9 ST"));
            DaifugoGame clone = game.Clone();

            clone.ResolveChoice(0, DaifugoChoiceAnswer.FromCards(Cards("S3")));
            Assert.AreEqual(DaifugoChoiceKind.DiscardCards, clone.PendingChoice.Kind);
            Assert.AreEqual(DaifugoChoiceKind.GiveCards, game.PendingChoice.Kind);
            clone.ResolveChoice(0, DaifugoChoiceAnswer.FromCards(Cards("SK")));
            Assert.IsNull(clone.PendingChoice);
            Assert.AreEqual(DaifugoChoiceKind.GiveCards, game.PendingChoice.Kind);

            DaifugoGame exchangeGame = DaifugoGame.StartNextGame(
                new DaifugoGameResult(new[] { 0, 1, 2, 3 }),
                DaifugoRuleSettings.Basic,
                new DefaultRandomSource(seed: 1)
            );
            DaifugoGame exchangeClone = exchangeGame.Clone();
            exchangeClone.GiveExchangeCards(0, exchangeClone.GetHand(0).Take(2).ToList());

            Assert.AreEqual(1, exchangeClone.PendingExchanges.Count);
            Assert.AreEqual(2, exchangeGame.PendingExchanges.Count);
            Assert.AreEqual(2, exchangeClone.ExchangeRecords.Count);
            Assert.AreEqual(0, exchangeGame.ExchangeRecords.Count);
            CollectionAssert.AreNotEqual(exchangeGame.GetHand(0), exchangeClone.GetHand(0));
        }

        // 複製は、公開されている状態（手札を含む）が全て元と同じで、同じ操作をすると同じ結果・同じ状態になる
        // CPU 同士で特殊ルール・ローカルルールを有効にして何ゲームか進め、操作のたびに複製して確かめる
        // （革命・11 バック・縛り・数字縛り・9 リバース・選ぶのを待っている間・パス・都落ち・カード交換の途中を含む）
        [Test]
        public void Clone_CopiesAllStateAndBehavesTheSame()
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Default.With(
                isFiveSkipEnabled: true,
                isSevenPassEnabled: true,
                isNineReverseEnabled: true,
                isTenDiscardEnabled: true,
                isQueenBomberEnabled: true,
                isNumberLockEnabled: true,
                isStepNumberLockEnabled: true,
                isFourStopEnabled: true,
                isSevenCounterEnabled: true
            );
            var random = new DefaultRandomSource(seed: 2);
            var cpu = new DaifugoCpuStrategy();
            var seenStates = new HashSet<string>();
            DaifugoGame game = DaifugoGame.StartFirstGame(settings, random);
            for (int gameIndex = 0; gameIndex < CloneTestGameCount; gameIndex++)
            {
                while (game.Phase != DaifugoPhase.Finished)
                {
                    RecordCloneTestStates(game, seenStates);
                    DaifugoGame clone = game.Clone();
                    Assert.AreEqual(FormatGameState(game), FormatGameState(clone));

                    string originalResult = ApplyCpuAction(game, cpu);
                    string cloneResult = ApplyCpuAction(clone, cpu);
                    Assert.AreEqual(originalResult, cloneResult);
                    Assert.AreEqual(FormatGameState(game), FormatGameState(clone));
                }

                game = DaifugoGame.StartNextGame(game.GetResult(), settings, random);
            }

            CollectionAssert.IsSupersetOf(
                seenStates,
                new[]
                {
                    nameof(DaifugoGame.IsRevolution),
                    nameof(DaifugoGame.IsElevenBack),
                    nameof(DaifugoGame.IsSuitLocked),
                    nameof(DaifugoGame.IsNumberLocked),
                    nameof(DaifugoGame.IsTurnOrderReversed),
                    nameof(DaifugoGame.PendingChoice),
                    nameof(DaifugoGame.PassedPlayers),
                    nameof(DaifugoGame.FallenPlayer),
                    nameof(DaifugoGame.PendingExchanges),
                }
            );
        }

        private const int CloneTestGameCount = 6;

        // 複製のテストで、どの状態を通ったか
        private static void RecordCloneTestStates(DaifugoGame game, HashSet<string> seenStates)
        {
            var states = new (string Name, bool IsSeen)[]
            {
                (nameof(DaifugoGame.IsRevolution), game.IsRevolution),
                (nameof(DaifugoGame.IsElevenBack), game.IsElevenBack),
                (nameof(DaifugoGame.IsSuitLocked), game.IsSuitLocked),
                (nameof(DaifugoGame.IsNumberLocked), game.IsNumberLocked),
                (nameof(DaifugoGame.IsTurnOrderReversed), game.IsTurnOrderReversed),
                (nameof(DaifugoGame.PendingChoice), game.PendingChoice != null),
                (nameof(DaifugoGame.PassedPlayers), game.PassedPlayers.Count > 0),
                (nameof(DaifugoGame.FallenPlayer), game.FallenPlayer != DaifugoGame.NoPlayer),
                (nameof(DaifugoGame.PendingExchanges), game.PendingExchanges.Count > 0),
            };
            foreach ((string name, bool isSeen) in states)
            {
                if (isSeen)
                {
                    seenStates.Add(name);
                }
            }
        }

        // CPU の 1 回の操作（交換・選ぶ・出す・パス）を行い、結果の文字列を返す
        private static string ApplyCpuAction(DaifugoGame game, IDaifugoCpuStrategy cpu)
        {
            if (game.Phase == DaifugoPhase.Exchanging)
            {
                DaifugoExchangeRequest request = game.PendingExchanges[0];
                IReadOnlyList<Card> cards = cpu.ChooseExchangeCards(
                    DaifugoPlayerView.Create(game, request.Giver),
                    request.CardCount
                );
                game.GiveExchangeCards(request.Giver, cards);
                return CardNotation.Format(cards);
            }

            DaifugoPendingChoice choice = game.PendingChoice;
            if (choice != null)
            {
                DaifugoChoiceAnswer answer = cpu.ChoosePendingChoice(
                    DaifugoPlayerView.Create(game, choice.Player)
                );
                return game.ResolveChoice(choice.Player, answer).ToString();
            }

            int player = game.CurrentPlayer;
            CardPlay play = cpu.ChoosePlay(DaifugoPlayerView.Create(game, player));
            return (play == null ? game.Pass(player) : game.Play(player, play)).ToString();
        }

        // ゲームの公開されている状態（全ての公開プロパティと、全員の手札）を文字列にする
        // プロパティが増えても、そのまま比べる対象に入る
        private static string FormatGameState(DaifugoGame game)
        {
            IEnumerable<string> properties = typeof(DaifugoGame)
                .GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .OrderBy(property => property.Name)
                .Select(property => $"{property.Name}={FormatValue(property.GetValue(game))}");
            IEnumerable<string> hands = Enumerable
                .Range(0, game.PlayerCount)
                .Select(player => $"Hand{player}={CardNotation.Format(game.GetHand(player))}");
            return string.Join("\n", properties.Concat(hands));
        }

        // ToString() を持つ型はその文字列、リストは要素ごと、それ以外は公開プロパティごとに文字列にする
        private static string FormatValue(object value)
        {
            if (value == null)
            {
                return "null";
            }

            if (value is string text)
            {
                return text;
            }

            if (value is IEnumerable items)
            {
                return $"[{string.Join(", ", items.Cast<object>().Select(FormatValue))}]";
            }

            Type type = value.GetType();
            if (type.IsPrimitive || type.IsEnum || HasOwnToString(type))
            {
                return value.ToString();
            }

            IEnumerable<string> properties = type.GetProperties(
                    BindingFlags.Public | BindingFlags.Instance
                )
                .OrderBy(property => property.Name)
                .Select(property => $"{property.Name}={FormatValue(property.GetValue(value))}");
            return $"{type.Name}({string.Join(", ", properties)})";
        }

        private static bool HasOwnToString(Type type)
        {
            return type.GetMethod(nameof(ToString), Type.EmptyTypes).DeclaringType
                != typeof(object);
        }

        private static DaifugoGame CreateEightCutGame(int startPlayer, params string[] hands)
        {
            return DaifugoGame.FromHands(
                hands.Select(hand => (IReadOnlyList<Card>)CardNotation.ParseCards(hand)).ToList(),
                startPlayer,
                DaifugoRuleSettings.Basic.With(playerCount: PlayerCount, isEightCutEnabled: true)
            );
        }

        // 手札と設定を指定して始めた場合、人数は手札から決まり、それ以外（山札を含む）は設定を使う
        [Test]
        public void FromHands_WithSettings_UsesSettingsExceptCounts()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[] { Cards("S3 JK"), Cards("S4") },
                0,
                DaifugoRuleSettings.Basic.With(
                    playerCount: 4,
                    deck: Deck.Create(2),
                    isEightCutEnabled: true
                )
            );

            Assert.AreEqual(2, game.Settings.PlayerCount);
            Assert.AreEqual(2, game.Settings.DeckCards.Count(card => card.IsJoker));
            Assert.IsTrue(game.Settings.IsEightCutEnabled);
        }

        // 8 切り: 8 を出すと場が流れ、出したプレイヤーから再開する
        [Test]
        public void Play_EightCut_ClearsFieldAndSamePlayerLeads()
        {
            DaifugoGame game = CreateEightCutGame(0, "S3 S4", "S8 S9", "S5 S6", "S7 S10");
            game.Play(0, Cards("S3"));

            DaifugoActionResult result = game.Play(1, Cards("S8"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.EightCut));
            Assert.IsTrue(result.IsFieldCleared);
            Assert.IsNull(game.FieldPlay);
            Assert.AreEqual(DaifugoGame.NoPlayer, game.FieldPlayer);
            Assert.AreEqual(1, result.NextPlayer);
            Assert.AreEqual(1, game.CurrentPlayer);
            Assert.IsFalse(game.CanPass(1));
            CollectionAssert.AreEqual(Cards("S3 S8"), game.PlayedCards);
        }

        // 8 切り: 場が空の時に 8 を出しても場が流れ、出したプレイヤーから再開する
        [Test]
        public void Play_EightCut_WhenLeading()
        {
            DaifugoGame game = CreateEightCutGame(0, "S8 S9", "S3 S4", "S5 S6", "S7 S10");

            DaifugoActionResult result = game.Play(0, Cards("S8"));

            Assert.IsTrue(result.IsFieldCleared);
            Assert.AreEqual(0, game.CurrentPlayer);
        }

        // 8 切り: 8 を含む階段は 8 切りにならない（公式ルールと同じ）
        [Test]
        public void Play_EightCut_NotWithStairs()
        {
            DaifugoGame game = CreateEightCutGame(0, "H3 H4 H5 S3", "S6 S7 S8 S9", "S4", "S5");
            game.Play(0, Cards("H3 H4 H5"));

            DaifugoActionResult result = game.Play(1, Cards("S6 S7 S8"));

            Assert.IsFalse(result.Has(DaifugoActionEvent.EightCut));
            Assert.IsFalse(result.IsFieldCleared);
            Assert.AreEqual(2, game.CurrentPlayer);
        }

        // 8 切りが無効な場合は、8 を出しても場は流れない
        [Test]
        public void Play_Eight_DoesNotClearField_WhenEightCutDisabled()
        {
            DaifugoGame game = CreateGame(0, "S3 S4", "S8 S9", "S5 S6", "S7 S10");
            game.Play(0, Cards("S3"));

            DaifugoActionResult result = game.Play(1, Cards("S8"));

            Assert.IsFalse(result.Has(DaifugoActionEvent.EightCut));
            Assert.IsFalse(result.IsFieldCleared);
            CollectionAssert.AreEqual(Cards("S8"), game.FieldPlay.Cards);
            Assert.AreEqual(2, game.CurrentPlayer);
        }

        // 8 切りで上がった場合は、場が流れた後、その次のプレイヤーから
        [Test]
        public void Play_EightCut_LeadGoesToNextPlayer_WhenPlayerFinished()
        {
            DaifugoGame game = CreateEightCutGame(0, "S3 S4", "S8", "S5 S6", "S7 S10");
            game.Play(0, Cards("S3"));

            DaifugoActionResult result = game.Play(1, Cards("S8"));

            Assert.IsTrue(result.IsPlayerFinished);
            Assert.IsTrue(result.IsFieldCleared);
            Assert.IsNull(game.FieldPlay);
            Assert.AreEqual(2, result.NextPlayer);
            Assert.AreEqual(2, game.CurrentPlayer);
        }

        // 8 切りでゲームが終わった場合は、EightCut だけが起き、場が流れた扱いにはしない
        [Test]
        public void Play_EightCut_EndsGame()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[] { Cards("S3 S4"), Cards("S8") },
                1,
                DaifugoRuleSettings.Basic.With(
                    playerCount: 2,
                    deck: Deck.Create(0),
                    isEightCutEnabled: true
                )
            );

            DaifugoActionResult result = game.Play(1, Cards("S8"));

            Assert.IsTrue(result.IsGameOver);
            Assert.IsTrue(result.Has(DaifugoActionEvent.EightCut));
            Assert.IsFalse(result.IsFieldCleared);
            Assert.AreEqual(DaifugoPhase.Finished, game.Phase);
        }

        private static DaifugoGame CreateRevolutionGame(int startPlayer, params string[] hands)
        {
            return DaifugoGame.FromHands(
                hands.Select(hand => (IReadOnlyList<Card>)CardNotation.ParseCards(hand)).ToList(),
                startPlayer,
                DaifugoRuleSettings.Basic.With(playerCount: PlayerCount, isRevolutionEnabled: true)
            );
        }

        // 革命: 同じ数字を 4 枚出すと革命になり、場が流れても強さが逆のまま続く
        [Test]
        public void Play_Revolution_ReversesStrengthUntilGameEnds()
        {
            DaifugoGame game = CreateRevolutionGame(0, "S5 H5 D5 C5 S9", "S3 SK", "S4 SQ", "S6 SJ");

            DaifugoActionResult result = game.Play(0, Cards("S5 H5 D5 C5"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.RevolutionToggled));
            Assert.IsTrue(game.IsRevolution);

            game.Pass(1);
            game.Pass(2);
            Assert.IsTrue(game.Pass(3).IsFieldCleared);
            Assert.IsTrue(game.IsRevolution);

            game.Play(0, Cards("S9"));
            Assert.IsNull(game.FindPlay(1, Cards("SK")));
            Assert.IsNotNull(game.FindPlay(1, Cards("S3")));
            Assert.IsFalse(
                game.GetLegalPlays(1).Any(play => play.Cards.Contains(Card.Parse("SK")))
            );
        }

        // 革命中にもう一度 4 枚出すと、元の強さに戻る（革命返し）。出す手は革命中の強さで判定する
        [Test]
        public void Play_CounterRevolution_RestoresStrength()
        {
            DaifugoGame game = CreateRevolutionGame(
                0,
                "S5 H5 D5 C5 S3",
                "S4 H4 D4 C4 S6 H6 D6 C6 SK",
                "SQ",
                "SJ"
            );
            game.Play(0, Cards("S5 H5 D5 C5"));

            Assert.IsNull(game.FindPlay(1, Cards("S6 H6 D6 C6")));
            DaifugoActionResult result = game.Play(1, Cards("S4 H4 D4 C4"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.RevolutionToggled));
            Assert.IsFalse(game.IsRevolution);
        }

        // 革命が無効な場合は、4 枚出しても強さは変わらない
        [Test]
        public void Play_FourCards_DoesNotCauseRevolution_WhenDisabled()
        {
            DaifugoGame game = CreateGame(0, "S5 H5 D5 C5 S9", "S3 SK", "S4 SQ", "S6 SJ");

            DaifugoActionResult result = game.Play(0, Cards("S5 H5 D5 C5"));

            Assert.IsFalse(result.Has(DaifugoActionEvent.RevolutionToggled));
            Assert.IsFalse(game.IsRevolution);
        }

        // 革命は次のゲームに持ち越さない
        [Test]
        public void StartNextGame_IsNotRevolution()
        {
            var settings = DaifugoRuleSettings.Basic.With(
                playerCount: 4,
                isRevolutionEnabled: true
            );
            var previousResult = new DaifugoGameResult(new[] { 0, 1, 2, 3 });

            DaifugoGame game = DaifugoGame.StartNextGame(
                previousResult,
                settings,
                new DefaultRandomSource(seed: 1)
            );

            Assert.IsFalse(game.IsRevolution);
        }

        private static DaifugoGame CreateSuitLockGame(int startPlayer, params string[] hands)
        {
            return DaifugoGame.FromHands(
                hands.Select(hand => (IReadOnlyList<Card>)CardNotation.ParseCards(hand)).ToList(),
                startPlayer,
                DaifugoRuleSettings.Basic.With(playerCount: PlayerCount, isSuitLockEnabled: true)
            );
        }

        // 縛り: 続けて同じスートが出ると縛りになり、場が流れるまでそのスートしか出せない
        [Test]
        public void Play_SuitLock_RestrictsSuitsUntilFieldCleared()
        {
            DaifugoGame game = CreateSuitLockGame(0, "S3 H9", "S4 D5", "H6 SQ", "C7 C8");
            DaifugoActionResult firstResult = game.Play(0, Cards("S3"));

            Assert.IsFalse(firstResult.Has(DaifugoActionEvent.SuitLockStarted));
            Assert.IsFalse(game.IsSuitLocked);

            DaifugoActionResult result = game.Play(1, Cards("S4"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.SuitLockStarted));
            CollectionAssert.AreEqual(new[] { CardSuit.Spade }, game.LockedSuits);
            Assert.IsNull(game.FindPlay(2, Cards("H6")));
            Assert.IsNotNull(game.FindPlay(2, Cards("SQ")));
            CollectionAssert.AreEqual(
                new[] { "SQ" },
                game.GetLegalPlays(2).Select(play => CardNotation.Format(play.Cards))
            );
            Assert.Throws<InvalidOperationException>(() => game.Play(2, Cards("H6")));

            game.Pass(2);
            game.Pass(3);
            Assert.IsTrue(game.Pass(0).IsFieldCleared);
            Assert.IsFalse(game.IsSuitLocked);
            CollectionAssert.IsEmpty(game.LockedSuits);
        }

        // 縛りが無効な場合は、同じスートが続いても縛りにならない
        [Test]
        public void Play_SameSuits_DoesNotLock_WhenDisabled()
        {
            DaifugoGame game = CreateGame(0, "S3 H9", "S4 D5", "H6 SQ", "C7 C8");
            game.Play(0, Cards("S3"));

            DaifugoActionResult result = game.Play(1, Cards("S4"));

            Assert.IsFalse(result.Has(DaifugoActionEvent.SuitLockStarted));
            Assert.IsFalse(game.IsSuitLocked);
            Assert.IsNotNull(game.FindPlay(2, Cards("H6")));
        }

        // 縛りと 8 切りが同時に起きた場合は、場が流れるので縛りにならない
        [Test]
        public void Play_EightCut_CancelsSuitLock()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[] { Cards("S3 H9"), Cards("S8 D5"), Cards("H6 SQ"), Cards("C7 C10") },
                0,
                DaifugoRuleSettings.Basic.With(
                    playerCount: PlayerCount,
                    deck: Deck.Create(0),
                    isEightCutEnabled: true,
                    isSuitLockEnabled: true
                )
            );
            game.Play(0, Cards("S3"));

            DaifugoActionResult result = game.Play(1, Cards("S8"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.EightCut));
            Assert.IsFalse(result.Has(DaifugoActionEvent.SuitLockStarted));
            Assert.IsFalse(game.IsSuitLocked);
        }

        private static DaifugoGame CreateGameWithSettings(
            DaifugoRuleSettings settings,
            int startPlayer,
            params string[] hands
        )
        {
            return DaifugoGame.FromHands(
                hands.Select(hand => (IReadOnlyList<Card>)CardNotation.ParseCards(hand)).ToList(),
                startPlayer,
                settings
            );
        }

        // 11 バック: J を出すと、場が流れるまで強さが逆になる
        [Test]
        public void Play_ElevenBack_ReversesStrengthUntilFieldCleared()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(
                    playerCount: PlayerCount,
                    deck: Deck.Create(0),
                    isElevenBackEnabled: true
                ),
                0,
                "SJ S4",
                "H3 HK",
                "D5 D2",
                "C6 CQ"
            );

            DaifugoActionResult result = game.Play(0, Cards("SJ"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.ElevenBackStarted));
            Assert.IsTrue(game.IsElevenBack);
            Assert.IsTrue(game.IsStrengthReversed);
            Assert.IsFalse(game.IsRevolution);
            Assert.IsNull(game.FindPlay(1, Cards("HK")));
            Assert.IsNotNull(game.FindPlay(1, Cards("H3")));

            game.Play(1, Cards("H3"));
            Assert.IsNull(game.FindPlay(2, Cards("D2")));
            game.Pass(2);
            game.Pass(3);
            Assert.IsTrue(game.Pass(0).IsFieldCleared);

            Assert.IsFalse(game.IsElevenBack);
            Assert.IsFalse(game.IsStrengthReversed);
            game.Play(1, Cards("HK"));
            Assert.IsNotNull(game.FindPlay(2, Cards("D2")));
        }

        // 11 バックが無効な場合は、J を出しても強さは変わらない
        [Test]
        public void Play_Jack_DoesNotReverse_WhenElevenBackDisabled()
        {
            DaifugoGame game = CreateGame(0, "SJ S4", "H3 HK", "D5 D2", "C6 CQ");

            DaifugoActionResult result = game.Play(0, Cards("SJ"));

            Assert.IsFalse(result.Has(DaifugoActionEvent.ElevenBackStarted));
            Assert.IsFalse(game.IsElevenBack);
            Assert.IsNotNull(game.FindPlay(1, Cards("HK")));
        }

        // 革命中に 11 バックすると、場が流れるまで元の強さに戻る
        [Test]
        public void Play_ElevenBack_DuringRevolution_RestoresNormalStrength()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(
                    playerCount: PlayerCount,
                    deck: Deck.Create(0),
                    isRevolutionEnabled: true,
                    isElevenBackEnabled: true
                ),
                0,
                "S5 H5 D5 C5 SJ S3",
                "H4 HK",
                "D6 D7",
                "C8 C9"
            );
            game.Play(0, Cards("S5 H5 D5 C5"));
            game.Pass(1);
            game.Pass(2);
            game.Pass(3);

            game.Play(0, Cards("SJ"));

            Assert.IsTrue(game.IsRevolution);
            Assert.IsTrue(game.IsElevenBack);
            Assert.IsFalse(game.IsStrengthReversed);
            Assert.IsNotNull(game.FindPlay(1, Cards("HK")));
            Assert.IsNull(game.FindPlay(1, Cards("H4")));
        }

        // 11 バックと 8 切りが同時に起きた場合は、場が流れるので 11 バックにならない（J を 8 切りの数字にもする）
        [Test]
        public void Play_EightCut_CancelsElevenBack()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(
                    playerCount: PlayerCount,
                    deck: Deck.Create(0),
                    isEightCutEnabled: true,
                    isElevenBackEnabled: true,
                    eightCutRanks: new[] { CardRank.Jack }
                ),
                0,
                "SJ H3",
                "H4",
                "D5",
                "C6"
            );

            DaifugoActionResult result = game.Play(0, Cards("SJ"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.EightCut));
            Assert.IsFalse(result.Has(DaifugoActionEvent.ElevenBackStarted));
            Assert.IsFalse(game.IsElevenBack);
        }

        // 階段なしの場合、階段を出せない（場に階段が出ることもない）
        [Test]
        public void Play_Stairs_Throws_WhenStairsDisabled()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(
                    playerCount: PlayerCount,
                    deck: Deck.Create(0),
                    isStairsEnabled: false
                ),
                0,
                "S3 S4 S5 H9",
                "H3",
                "D3",
                "C3"
            );
            CardPlay stairs = PlayAnalyzer.Analyze(Cards("S3 S4 S5")).Single();

            Assert.IsNull(game.FindPlay(0, Cards("S3 S4 S5")));
            Assert.IsFalse(game.GetLegalPlays(0).Any(play => play.Type == PlayType.Stairs));
            Assert.Throws<InvalidOperationException>(() => game.Play(0, stairs));
        }

        // スペ 3 返し: ジョーカー 1 枚に♠3 を出すと場が流れ、♠3 を出したプレイヤーから再開する
        [Test]
        public void Play_SpadeThreeReturn_ClearsFieldAndSamePlayerLeads()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(isSpadeThreeReturnEnabled: true),
                0,
                "JK S5",
                "S3 H4",
                "D6 D7",
                "C8 C9"
            );
            game.Play(0, Cards("JK"));

            DaifugoActionResult result = game.Play(1, Cards("S3"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.SpadeThreeReturn));
            Assert.IsTrue(result.IsFieldCleared);
            Assert.IsFalse(result.Has(DaifugoActionEvent.EightCut));
            Assert.IsNull(game.FieldPlay);
            Assert.AreEqual(1, game.CurrentPlayer);
        }

        // スペ 3 返し: ジョーカー 2 枚に♠3 を 2 枚出しても場が流れ、♠3 を出したプレイヤーから再開する
        [Test]
        public void Play_SpadeThreeReturn_WithPair_ClearsFieldAndSamePlayerLeads()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(
                    isSpadeThreeReturnEnabled: true,
                    deck: Deck.Create(2).AddCards(CardNotation.ParseCards("S3"))
                ),
                0,
                "JK JK S5",
                "S3 S3 H4",
                "D6 D7",
                "C8 C9"
            );
            game.Play(0, Cards("JK JK"));

            DaifugoActionResult result = game.Play(1, Cards("S3 S3"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.SpadeThreeReturn));
            Assert.IsTrue(result.IsFieldCleared);
            Assert.IsNull(game.FieldPlay);
            Assert.AreEqual(1, game.CurrentPlayer);
        }

        // スペ 3 返しで上がった場合は、場が流れた後、その次のプレイヤーから
        [Test]
        public void Play_SpadeThreeReturn_LeadGoesToNextPlayer_WhenPlayerFinished()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(isSpadeThreeReturnEnabled: true),
                0,
                "JK S5",
                "S3",
                "D6 D7",
                "C8 C9"
            );
            game.Play(0, Cards("JK"));

            DaifugoActionResult result = game.Play(1, Cards("S3"));

            Assert.IsTrue(result.IsPlayerFinished);
            Assert.IsTrue(result.IsFieldCleared);
            Assert.AreEqual(2, game.CurrentPlayer);
        }

        // スペ 3 返しが無効な場合は、ジョーカー 1 枚に♠3 を出せない
        [Test]
        public void FindPlay_SpadeThreeOnJoker_ReturnsNull_WhenDisabled()
        {
            DaifugoGame game = CreateGame(0, "JK S5", "S3 H4", "D6 D7", "C8 C9");
            game.Play(0, Cards("JK"));

            Assert.IsNull(game.FindPlay(1, Cards("S3")));
            CollectionAssert.IsEmpty(game.GetLegalPlays(1));
        }

        private static DaifugoGame CreateDaifugoFallGame(
            bool isDaifugoFallEnabled,
            int startPlayer,
            DaifugoGameResult previousResult,
            params string[] hands
        )
        {
            return DaifugoGame.FromHands(
                hands.Select(hand => (IReadOnlyList<Card>)CardNotation.ParseCards(hand)).ToList(),
                startPlayer,
                DaifugoRuleSettings.Basic.With(isDaifugoFallEnabled: isDaifugoFallEnabled),
                previousResult
            );
        }

        // 都落ち: 前のゲームの大富豪以外が最初に上がると、大富豪はその場で抜け、ゲームが終わると最下位になる
        [Test]
        public void Play_DaifugoFall_WhenOtherPlayerFinishesFirst()
        {
            // 前のゲーム: プレイヤー 0 が大富豪
            var previousResult = new DaifugoGameResult(new[] { 0, 1, 2, 3 });
            DaifugoGame game = CreateDaifugoFallGame(
                true,
                1,
                previousResult,
                "S3 S4",
                "S5",
                "D6 D7",
                "C8 C9"
            );

            DaifugoActionResult result = game.Play(1, Cards("S5"));

            Assert.AreEqual(0, result.FallenPlayer);
            Assert.AreEqual(0, game.FallenPlayer);
            Assert.IsTrue(game.IsFinished(0));
            Assert.AreEqual(2, game.ActivePlayerCount);
            Assert.AreEqual(2, game.CurrentPlayer);
            CollectionAssert.AreEqual(Cards("S3 S4"), game.GetHand(0));

            // 都落ちしたプレイヤーには手番が回らない
            game.Pass(2);
            Assert.IsTrue(game.Pass(3).IsFieldCleared);
            Assert.AreEqual(2, game.CurrentPlayer);
            game.Play(2, Cards("D6"));
            game.Play(3, Cards("C8"));
            game.Pass(2);
            DaifugoActionResult lastResult = game.Play(3, Cards("C9"));

            Assert.IsTrue(lastResult.IsGameOver);
            Assert.AreEqual(2, lastResult.LastPlacePlayer);
            CollectionAssert.AreEqual(new[] { 1, 3, 2, 0 }, game.FinishOrder);
            Assert.AreEqual(DaifugoTitle.Daihinmin, game.GetResult().Titles[0]);
        }

        // 大富豪が最初に上がった場合は、都落ちしない
        [Test]
        public void Play_NoDaifugoFall_WhenDaifugoFinishesFirst()
        {
            var previousResult = new DaifugoGameResult(new[] { 0, 1, 2, 3 });
            DaifugoGame game = CreateDaifugoFallGame(
                true,
                0,
                previousResult,
                "S3",
                "S5 S6",
                "D6 D7",
                "C8 C9"
            );

            DaifugoActionResult result = game.Play(0, Cards("S3"));

            Assert.AreEqual(DaifugoGame.NoPlayer, result.FallenPlayer);
            Assert.AreEqual(DaifugoGame.NoPlayer, game.FallenPlayer);
        }

        // 都落ちが無効な場合は、大富豪以外が最初に上がっても大富豪は続ける
        [Test]
        public void Play_NoDaifugoFall_WhenDisabled()
        {
            var previousResult = new DaifugoGameResult(new[] { 0, 1, 2, 3 });
            DaifugoGame game = CreateDaifugoFallGame(
                false,
                1,
                previousResult,
                "S3 S4",
                "S5",
                "D6 D7",
                "C8 C9"
            );

            DaifugoActionResult result = game.Play(1, Cards("S5"));

            Assert.AreEqual(DaifugoGame.NoPlayer, result.FallenPlayer);
            Assert.IsFalse(game.IsFinished(0));
            Assert.AreEqual(3, game.ActivePlayerCount);
        }

        // 1 ゲーム目（前のゲームの結果がない）は都落ちしない
        [Test]
        public void Play_NoDaifugoFall_InFirstGame()
        {
            DaifugoGame game = CreateDaifugoFallGame(
                true,
                1,
                null,
                "S3 S4",
                "S5",
                "D6 D7",
                "C8 C9"
            );

            DaifugoActionResult result = game.Play(1, Cards("S5"));

            Assert.AreEqual(DaifugoGame.NoPlayer, result.FallenPlayer);
        }

        // 2 人で都落ちした場合は、その場でゲームが終わる（最後まで残ったプレイヤーはいない）
        [Test]
        public void Play_DaifugoFall_EndsGame_WithTwoPlayers()
        {
            var previousResult = new DaifugoGameResult(new[] { 0, 1 });
            DaifugoGame game = CreateDaifugoFallGame(true, 1, previousResult, "S3 S4", "S5");

            DaifugoActionResult result = game.Play(1, Cards("S5"));

            Assert.IsTrue(result.IsGameOver);
            Assert.AreEqual(0, result.FallenPlayer);
            Assert.AreEqual(DaifugoGame.NoPlayer, result.LastPlacePlayer);
            CollectionAssert.AreEqual(new[] { 1, 0 }, game.FinishOrder);
        }

        // 手札と前のゲームの結果で人数が違う場合は例外
        [Test]
        public void FromHands_Throws_WhenPreviousResultPlayerCountDiffers()
        {
            Assert.Throws<ArgumentException>(() =>
                CreateDaifugoFallGame(true, 0, new DaifugoGameResult(new[] { 0, 1, 2 }), "S3", "S4")
            );
        }

        private static readonly DaifugoRuleSettings ForbiddenFinishSettings =
            DaifugoRuleSettings.Basic.With(isForbiddenFinishEnabled: true);

        // 反則上がり: 禁止のカードで上がると、上がりと認められず抜けて、ゲームが終わると最下位になる
        // 出したカードは場に残り、他のプレイヤーは続ける
        [Test]
        public void Play_ForbiddenFinish_PlayerBecomesLastPlace()
        {
            DaifugoGame game = CreateGameWithSettings(
                ForbiddenFinishSettings,
                0,
                "S2",
                "S5 S6",
                "D7 D9"
            );

            Assert.IsTrue(game.IsForbiddenFinish(0, PlayAnalyzer.Analyze(Cards("S2")).Single()));
            DaifugoActionResult result = game.Play(0, Cards("S2"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.ForbiddenFinish));
            Assert.IsFalse(result.IsPlayerFinished);
            Assert.IsTrue(game.IsFinished(0));
            CollectionAssert.AreEqual(new[] { 0 }, game.ForbiddenFinishPlayers);
            CollectionAssert.IsEmpty(game.FinishOrder);
            CollectionAssert.AreEqual(Cards("S2"), game.FieldPlay.Cards);
            Assert.AreEqual(1, game.CurrentPlayer);

            game.Pass(1);
            Assert.IsTrue(game.Pass(2).IsFieldCleared);
            Assert.AreEqual(1, game.CurrentPlayer);
            game.Play(1, Cards("S5"));
            game.Play(2, Cards("D7"));
            game.Pass(1);
            DaifugoActionResult lastResult = game.Play(2, Cards("D9"));

            Assert.IsTrue(lastResult.IsGameOver);
            Assert.AreEqual(1, lastResult.LastPlacePlayer);
            CollectionAssert.AreEqual(new[] { 2, 1, 0 }, game.FinishOrder);
        }

        // 2 人以上が反則上がりした場合は、先に反則したプレイヤーから最下位、その 1 つ上…になる
        [Test]
        public void Play_ForbiddenFinish_FirstOffenderIsLowest()
        {
            DaifugoGame game = CreateGameWithSettings(
                ForbiddenFinishSettings,
                0,
                "S2",
                "JK",
                "S5 S6",
                "D7 D8"
            );
            game.Play(0, Cards("S2"));
            Assert.IsTrue(game.Play(1, Cards("JK")).Has(DaifugoActionEvent.ForbiddenFinish));
            game.Pass(2);
            Assert.IsTrue(game.Pass(3).IsFieldCleared);
            game.Play(2, Cards("S5"));
            game.Play(3, Cards("D7"));
            game.Pass(2);

            DaifugoActionResult result = game.Play(3, Cards("D8"));

            Assert.IsTrue(result.IsGameOver);
            CollectionAssert.AreEqual(new[] { 3, 2, 1, 0 }, game.FinishOrder);
        }

        // 反則上がりした結果、残りが 1 人になったらゲームが終わる
        [Test]
        public void Play_ForbiddenFinish_EndsGame_WhenOnePlayerRemains()
        {
            DaifugoGame game = CreateGameWithSettings(ForbiddenFinishSettings, 0, "S2", "S5");

            DaifugoActionResult result = game.Play(0, Cards("S2"));

            Assert.IsTrue(result.IsGameOver);
            Assert.IsTrue(result.Has(DaifugoActionEvent.ForbiddenFinish));
            Assert.AreEqual(1, result.LastPlacePlayer);
            CollectionAssert.AreEqual(new[] { 1, 0 }, game.FinishOrder);
        }

        // 禁止上がりが無効なら、禁止のカードでも普通に上がれる
        [Test]
        public void Play_CanFinishWithTwo_WhenForbiddenFinishDisabled()
        {
            DaifugoGame game = CreateGame(0, "S2", "S5 S6", "D7 D9");

            DaifugoActionResult result = game.Play(0, Cards("S2"));

            Assert.IsTrue(result.IsPlayerFinished);
            Assert.IsFalse(result.Has(DaifugoActionEvent.ForbiddenFinish));
        }

        // 8 は、8 切りが有効な時だけ禁止になる
        [TestCase(false, false)]
        [TestCase(true, true)]
        public void Play_FinishWithEight_IsForbidden_OnlyWithEightCut(
            bool isEightCutEnabled,
            bool expectedForbidden
        )
        {
            DaifugoGame game = CreateGameWithSettings(
                ForbiddenFinishSettings.With(isEightCutEnabled: isEightCutEnabled),
                0,
                "S8",
                "S5 S6",
                "D7 D9"
            );

            DaifugoActionResult result = game.Play(0, Cards("S8"));

            Assert.AreEqual(expectedForbidden, result.Has(DaifugoActionEvent.ForbiddenFinish));
            Assert.AreEqual(!expectedForbidden, result.IsPlayerFinished);
        }

        // スペ 3 返しの♠3 で上がると反則上がり（スペ 3 返しで場は流れる）
        [Test]
        public void Play_SpadeThreeReturn_AsLastCard_IsForbiddenFinish()
        {
            DaifugoGame game = CreateGameWithSettings(
                ForbiddenFinishSettings.With(isSpadeThreeReturnEnabled: true),
                0,
                "JK S5",
                "S3",
                "D7 D9"
            );
            game.Play(0, Cards("JK"));

            DaifugoActionResult result = game.Play(1, Cards("S3"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.ForbiddenFinish));
            Assert.IsTrue(result.Has(DaifugoActionEvent.SpadeThreeReturn));
            Assert.IsTrue(result.IsFieldCleared);
            Assert.AreEqual(2, game.CurrentPlayer);
        }

        // スペ 3 返しのカードを変えると、そのカードで上がると反則上がり（♠3 は普通のカードとして上がれる）
        [Test]
        public void Play_ChangedSpadeThreeReturnCard_AsLastCard_IsForbiddenFinish()
        {
            DaifugoRuleSettings settings = ForbiddenFinishSettings.With(
                isSpadeThreeReturnEnabled: true,
                spadeThreeReturnCards: CardNotation.ParseCards("H5")
            );
            DaifugoGame game = CreateGameWithSettings(settings, 0, "JK S5", "H5", "D7 D9");
            game.Play(0, Cards("JK"));

            DaifugoActionResult result = game.Play(1, Cards("H5"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.ForbiddenFinish));
            Assert.IsTrue(result.Has(DaifugoActionEvent.SpadeThreeReturn));
            Assert.IsFalse(
                DaifugoRules.IsForbiddenFinishPlay(
                    PlayAnalyzer.Analyze(Cards("S3"))[0],
                    new DaifugoPlayContext(settings)
                )
            );
        }

        // 反則上がりは上がりに数えないので、都落ちのきっかけにならない
        [Test]
        public void Play_ForbiddenFinish_DoesNotCauseDaifugoFall()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[] { Cards("S3 S4"), Cards("S2"), Cards("D9"), Cards("C5 C6") },
                1,
                ForbiddenFinishSettings.With(isDaifugoFallEnabled: true),
                new DaifugoGameResult(new[] { 0, 1, 2, 3 })
            );

            DaifugoActionResult result = game.Play(1, Cards("S2"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.ForbiddenFinish));
            Assert.AreEqual(DaifugoGame.NoPlayer, game.FallenPlayer);
        }

        // 都落ちと反則上がりの両方がある場合は、反則上がりしたプレイヤーが都落ちしたプレイヤーより下になる
        [Test]
        public void Play_ForbiddenFinish_IsBelowFallenPlayer()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[] { Cards("S3 S4"), Cards("S2"), Cards("D9"), Cards("C5 C6") },
                2,
                ForbiddenFinishSettings.With(isDaifugoFallEnabled: true),
                new DaifugoGameResult(new[] { 0, 1, 2, 3 })
            );
            Assert.AreEqual(0, game.Play(2, Cards("D9")).FallenPlayer);
            game.Pass(3);

            DaifugoActionResult result = game.Play(1, Cards("S2"));

            Assert.IsTrue(result.IsGameOver);
            Assert.AreEqual(3, result.LastPlacePlayer);
            CollectionAssert.AreEqual(new[] { 2, 3, 0, 1 }, game.FinishOrder);
        }

        // 出すと残りが禁止のカードだけになる手か（人間への警告に使う）
        [Test]
        public void LeavesOnlyForbiddenCards_ReturnsTrue_WhenRemainingCardsAreAllForbidden()
        {
            DaifugoGame game = CreateGameWithSettings(
                ForbiddenFinishSettings,
                0,
                "S2 S5",
                "S6 S7",
                "D7 D9"
            );

            Assert.IsTrue(
                game.LeavesOnlyForbiddenCards(0, PlayAnalyzer.Analyze(Cards("S5")).Single())
            );
            Assert.IsFalse(
                game.LeavesOnlyForbiddenCards(0, PlayAnalyzer.Analyze(Cards("S2")).Single())
            );
        }

        // PlayContext は、今の場・強さの向き・縛り・ルール設定を表す
        [Test]
        public void PlayContext_ReflectsCurrentField()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[] { Cards("S3 S4 H9"), Cards("S5 S6 H10"), Cards("D3 D4 H8") },
                0,
                DaifugoRuleSettings.Basic.With(isSuitLockEnabled: true)
            );
            game.Play(0, Cards("S3"));
            game.Play(1, Cards("S5"));

            DaifugoPlayContext context = game.PlayContext;

            Assert.AreSame(game.Settings, context.Settings);
            CollectionAssert.AreEqual(Cards("S5"), context.FieldPlay.Cards);
            Assert.IsFalse(context.IsStrengthReversed);
            CollectionAssert.AreEqual(new[] { CardSuit.Spade }, context.LockedSuits);
            CollectionAssert.AreEqual(
                game.GetLegalPlays(2).Select(play => play.ToString()),
                DaifugoRules.GetLegalPlays(game.GetHand(2), context).Select(play => play.ToString())
            );
        }

        // 普通に出しただけなら、起きたことは何もない
        [Test]
        public void Play_HasNoEvents_WhenNothingHappens()
        {
            DaifugoGame game = CreateGame(0, "S3 S4", "S5 S6", "S7 S8", "S9 S10");

            DaifugoActionResult result = game.Play(0, Cards("S3"));

            CollectionAssert.IsEmpty(result.Events);
            Assert.IsFalse(result.IsPlayerFinished);
            Assert.IsFalse(result.IsFieldCleared);
            Assert.IsFalse(result.IsGameOver);
        }

        // 全員がパスして場が流れると、起きたことは FieldCleared だけ
        [Test]
        public void Pass_HasFieldClearedEvent_WhenFieldCleared()
        {
            DaifugoGame game = CreateGame(0, "S3 S4", "S5 S6", "S7 S8", "S9 S10");
            game.Play(0, Cards("S3"));
            CollectionAssert.IsEmpty(game.Pass(1).Events);
            game.Pass(2);

            DaifugoActionResult result = game.Pass(3);

            CollectionAssert.AreEqual(new[] { DaifugoActionEvent.FieldCleared }, result.Events);
        }

        // 起きたことは起きた順に並ぶ（8 切りで上がると、8 切り → 上がり → 場が流れる）
        [Test]
        public void Play_ListsEventsInOrder()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[] { Cards("S8"), Cards("S3 S4"), Cards("S5 S6") },
                0,
                DaifugoRuleSettings.Basic.With(isEightCutEnabled: true)
            );

            DaifugoActionResult result = game.Play(0, Cards("S8"));

            CollectionAssert.AreEqual(
                new[]
                {
                    DaifugoActionEvent.EightCut,
                    DaifugoActionEvent.PlayerFinished,
                    DaifugoActionEvent.FieldCleared,
                },
                result.Events
            );
        }

        // 最後の 1 人が決まると、上がり → ゲーム終了の順で起き、場が流れたことにはならない
        [Test]
        public void Play_ListsGameOverEventLast()
        {
            DaifugoGame game = CreateGame(0, "S3", "S4");

            DaifugoActionResult result = game.Play(0, Cards("S3"));

            CollectionAssert.AreEqual(
                new[] { DaifugoActionEvent.PlayerFinished, DaifugoActionEvent.GameOver },
                result.Events
            );
            Assert.IsTrue(result.IsGameOver);
            Assert.IsFalse(result.IsFieldCleared);
        }

        // 縛りになる手で上がってゲームが終わった場合、縛りは起きなかったことにする
        [Test]
        public void Play_ExcludesSuitLockEvent_WhenGameOver()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[] { Cards("S3 S9"), Cards("S4") },
                0,
                DaifugoRuleSettings.Basic.With(isSuitLockEnabled: true)
            );
            game.Play(0, Cards("S3"));

            DaifugoActionResult result = game.Play(1, Cards("S4"));

            CollectionAssert.AreEqual(
                new[] { DaifugoActionEvent.PlayerFinished, DaifugoActionEvent.GameOver },
                result.Events
            );
        }

        private static readonly DaifugoRuleSettings PassLockout = DaifugoRuleSettings.Basic.With(
            isPassLockoutEnabled: true
        );

        private static DaifugoGame CreatePassLockoutGame(bool isEnabled)
        {
            return DaifugoGame.FromHands(
                new[]
                {
                    Cards("S3 S9 SK"),
                    Cards("S5 S6 S10"),
                    Cards("S7 S8 SJ"),
                    Cards("D4 D5 DQ"),
                },
                0,
                isEnabled ? PassLockout : DaifugoRuleSettings.Basic
            );
        }

        // パス禁止: 出せる手がある時はパスできない。なしの場合はパスできる
        [TestCase(true)]
        [TestCase(false)]
        public void CanPass_ReturnsFalse_WhenForcedPlayAndHasLegalPlay(bool isForcedPlayEnabled)
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(isForcedPlayEnabled: isForcedPlayEnabled),
                0,
                "S9 SK",
                "S5 S10",
                "S7 S8"
            );
            game.Play(0, Cards("S9"));

            Assert.AreEqual(!isForcedPlayEnabled, game.CanPass(1));
            Assert.AreEqual(!isForcedPlayEnabled, DaifugoPlayerView.Create(game, 1).CanPass);
            if (isForcedPlayEnabled)
            {
                Assert.Throws<InvalidOperationException>(() => game.Pass(1));
            }
        }

        // パス禁止: 出せる手がない時はパスできる。手番でないプレイヤー・場が空の時は、今までどおりパスできない
        [Test]
        public void CanPass_ReturnsTrue_WhenForcedPlayAndNoLegalPlay()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(isForcedPlayEnabled: true),
                0,
                "S9 SK",
                "S5 S6",
                "S7 S8"
            );
            Assert.IsFalse(game.CanPass(0));
            game.Play(0, Cards("S9"));

            Assert.IsTrue(game.CanPass(1));
            Assert.IsFalse(game.CanPass(2));
            Assert.AreEqual(2, game.Pass(1).NextPlayer);
        }

        // パス禁止: 出せる手が全て反則上がりになる時だけは、パスできる（禁止上がりがなければ、必ず出す）
        [TestCase(true)]
        [TestCase(false)]
        public void CanPass_AllowsAvoidingForbiddenFinish_WhenForcedPlay(
            bool isForbiddenFinishEnabled
        )
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(
                    isForcedPlayEnabled: true,
                    isForbiddenFinishEnabled: isForbiddenFinishEnabled
                ),
                0,
                "S9 SK",
                "S2",
                "S7 S8"
            );
            game.Play(0, Cards("S9"));

            Assert.AreEqual(isForbiddenFinishEnabled, game.CanPass(1));
            Assert.IsNotNull(game.FindPlay(1, Cards("S2")));
        }

        // パスしたら出せないルール: パスしたプレイヤーには、場が流れるまで手番が回らない
        [Test]
        public void Pass_SkipsPassedPlayer_WhenPassLockoutEnabled()
        {
            DaifugoGame game = CreatePassLockoutGame(isEnabled: true);
            game.Play(0, Cards("S3"));
            game.Pass(1);
            game.Play(2, Cards("S7"));
            game.Pass(3);

            DaifugoActionResult result = game.Play(0, Cards("S9"));

            Assert.AreEqual(2, result.NextPlayer);
            Assert.AreEqual(2, game.CurrentPlayer);
            CollectionAssert.AreEqual(new[] { 1, 3 }, game.PassedPlayers);
            CollectionAssert.IsEmpty(game.GetLegalPlays(1));
        }

        // パスしたら出せないルールがなければ、パスしても次の手番で出せる
        [Test]
        public void Pass_DoesNotSkipPassedPlayer_WhenPassLockoutDisabled()
        {
            DaifugoGame game = CreatePassLockoutGame(isEnabled: false);
            game.Play(0, Cards("S3"));
            game.Pass(1);
            game.Play(2, Cards("S7"));
            game.Pass(3);

            DaifugoActionResult result = game.Play(0, Cards("S9"));

            Assert.AreEqual(1, result.NextPlayer);
            Assert.IsNotNull(game.FindPlay(1, Cards("S10")));
        }

        // パスしたら出せないルール: 場に出したプレイヤー以外が全員パスし終わると場が流れ、場に出したプレイヤーから再開する
        [Test]
        public void Pass_ClearsField_WhenAllOthersHavePassed_WithPassLockout()
        {
            DaifugoGame game = CreatePassLockoutGame(isEnabled: true);
            game.Play(0, Cards("S3"));
            game.Pass(1);
            game.Play(2, Cards("S7"));
            game.Pass(3);
            game.Play(0, Cards("S9"));

            DaifugoActionResult result = game.Pass(2);

            Assert.IsTrue(result.IsFieldCleared);
            Assert.AreEqual(0, result.NextPlayer);
            Assert.IsNull(game.FieldPlay);
            CollectionAssert.IsEmpty(game.PassedPlayers);
        }

        // パスしたら出せないルール: 出した時に、返せるプレイヤー（上がっておらず、パスしていない）がいなければ、すぐに場が流れる
        [Test]
        public void Play_ClearsField_WhenNoOneCanRespond_WithPassLockout()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[] { Cards("S3"), Cards("S5 S6"), Cards("S7 S8") },
                0,
                PassLockout
            );
            game.Play(0, Cards("S3"));
            game.Pass(1);

            DaifugoActionResult result = game.Play(2, Cards("S7"));

            CollectionAssert.AreEqual(new[] { DaifugoActionEvent.FieldCleared }, result.Events);
            Assert.AreEqual(2, result.NextPlayer);
            Assert.IsNull(game.FieldPlay);
        }

        // パスしたら出せないルール: 場に出したプレイヤーが上がっていた場合、全員がパスすると、その次のプレイヤーから
        [Test]
        public void Pass_StartsFromNextOfFinishedFieldPlayer_WithPassLockout()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[] { Cards("S3 S4"), Cards("S9"), Cards("S5 S6"), Cards("S7 S8") },
                0,
                PassLockout
            );
            game.Play(0, Cards("S3"));
            game.Play(1, Cards("S9"));
            game.Pass(2);
            game.Pass(3);

            DaifugoActionResult result = game.Pass(0);

            Assert.IsTrue(result.IsFieldCleared);
            Assert.AreEqual(2, result.NextPlayer);
        }

        // 1 ゲーム目の最初の手番は、設定で♣3 を持っているプレイヤーからにできる
        [Test]
        public void StartFirstGame_StartsFromClubThreeHolder_WhenSet()
        {
            DaifugoGame game = DaifugoGame.StartFirstGame(
                DaifugoRuleSettings.Basic.With(startCard: ClubThree),
                new DefaultRandomSource(seed: 1)
            );

            CollectionAssert.Contains(game.GetHand(game.CurrentPlayer), ClubThree);
        }

        // 最初の手番を決めるカードは、どのカードにもできる（♥K にすると♥K を持っているプレイヤーから）
        [Test]
        public void StartFirstGame_StartsFromStartCardHolder_WithAnyCard()
        {
            Card kingOfHearts = Card.Parse("HK");
            DaifugoGame game = DaifugoGame.StartFirstGame(
                DaifugoRuleSettings.Basic.With(startCard: kingOfHearts),
                new DefaultRandomSource(seed: 1)
            );

            CollectionAssert.Contains(game.GetHand(game.CurrentPlayer), kingOfHearts);
        }

        // 1 ゲーム目の最初の手番は、設定でランダムにできる（配り方はカードで決める場合と同じ）
        [Test]
        public void StartFirstGame_StartsFromRandomPlayer_WhenSet()
        {
            DaifugoRuleSettings randomStart = DaifugoRuleSettings.Basic.With(
                firstGameStart: DaifugoFirstGameStart.Random
            );
            var startPlayers = new HashSet<int>();
            for (int seed = 0; seed < 20; seed++)
            {
                DaifugoGame game = DaifugoGame.StartFirstGame(
                    randomStart,
                    new DefaultRandomSource(seed)
                );
                DaifugoGame cardStartGame = DaifugoGame.StartFirstGame(
                    DaifugoRuleSettings.Basic,
                    new DefaultRandomSource(seed)
                );

                CollectionAssert.AreEqual(cardStartGame.GetHand(0), game.GetHand(0));
                Assert.That(game.CurrentPlayer, Is.InRange(0, PlayerCount - 1));
                startPlayers.Add(game.CurrentPlayer);
            }

            Assert.Greater(startPlayers.Count, 1);
        }

        // カード交換で、身分が上のプレイヤーが渡すカードを全て渡す（手札の先頭から）
        private static void FinishExchanges(DaifugoGame game)
        {
            while (game.PendingExchanges.Count > 0)
            {
                DaifugoExchangeRequest request = game.PendingExchanges[0];
                game.GiveExchangeCards(
                    request.Giver,
                    game.GetHand(request.Giver).Take(request.CardCount).ToList()
                );
            }
        }

        // 2 ゲーム目以降の最初の手番は、設定で大富豪からにできる
        [Test]
        public void StartNextGame_StartsFromDaifugo_WhenSet()
        {
            // 1 位（大富豪）: 2
            var previousResult = new DaifugoGameResult(new[] { 2, 0, 3, 1 });
            DaifugoGame game = DaifugoGame.StartNextGame(
                previousResult,
                DaifugoRuleSettings.Basic.With(nextGameStart: DaifugoNextGameStart.Daifugo),
                new DefaultRandomSource(seed: 1)
            );

            FinishExchanges(game);

            Assert.AreEqual(DaifugoPhase.Playing, game.Phase);
            Assert.AreEqual(2, game.CurrentPlayer);
        }

        // 2 ゲーム目以降を 1 ゲーム目と同じ決め方にすると、カード交換の後にそのカードを持っているプレイヤーから始める
        [TestCase("D3")]
        [TestCase("C3")]
        [TestCase("HK")]
        public void StartNextGame_StartsFromStartCardHolderAfterExchange_WhenSameAsFirstGame(
            string startCard
        )
        {
            var previousResult = new DaifugoGameResult(new[] { 2, 0, 3, 1 });
            DaifugoGame game = DaifugoGame.StartNextGame(
                previousResult,
                DaifugoRuleSettings.Basic.With(
                    startCard: Card.Parse(startCard),
                    nextGameStart: DaifugoNextGameStart.SameAsFirstGame
                ),
                new DefaultRandomSource(seed: 1)
            );

            FinishExchanges(game);

            CollectionAssert.Contains(game.GetHand(game.CurrentPlayer), Card.Parse(startCard));
        }

        // 2 ゲーム目以降を 1 ゲーム目と同じ決め方にして、1 ゲーム目がランダムなら、ランダムなプレイヤーから始める
        [Test]
        public void StartNextGame_StartsFromRandomPlayer_WhenSameAsFirstGameAndRandom()
        {
            var previousResult = new DaifugoGameResult(new[] { 2, 0, 3, 1 });
            DaifugoRuleSettings settings = DaifugoRuleSettings.Basic.With(
                firstGameStart: DaifugoFirstGameStart.Random,
                nextGameStart: DaifugoNextGameStart.SameAsFirstGame
            );
            var startPlayers = new HashSet<int>();
            for (int seed = 0; seed < 20; seed++)
            {
                DaifugoGame game = DaifugoGame.StartNextGame(
                    previousResult,
                    settings,
                    new DefaultRandomSource(seed)
                );
                FinishExchanges(game);
                startPlayers.Add(game.CurrentPlayer);
            }

            Assert.Greater(startPlayers.Count, 1);
        }

        // 2 ゲーム目以降をランダムにすると、1 ゲーム目をカードで決める設定でも、ランダムなプレイヤーから始める
        [Test]
        public void StartNextGame_StartsFromRandomPlayer_WhenRandom()
        {
            var previousResult = new DaifugoGameResult(new[] { 2, 0, 3, 1 });
            DaifugoRuleSettings settings = DaifugoRuleSettings.Basic.With(
                nextGameStart: DaifugoNextGameStart.Random
            );
            var startPlayers = new HashSet<int>();
            bool hasStartWithoutStartCard = false;
            for (int seed = 0; seed < 50; seed++)
            {
                DaifugoGame game = DaifugoGame.StartNextGame(
                    previousResult,
                    settings,
                    new DefaultRandomSource(seed)
                );
                FinishExchanges(game);

                Assert.AreEqual(DaifugoPhase.Playing, game.Phase);
                startPlayers.Add(game.CurrentPlayer);
                hasStartWithoutStartCard |= !game.GetHand(game.CurrentPlayer)
                    .Contains(settings.StartCard);
            }

            CollectionAssert.AreEquivalent(Enumerable.Range(0, PlayerCount), startPlayers);
            Assert.IsTrue(hasStartWithoutStartCard);
        }

        // 片縛り: スートの一部だけが同じでも、同じスートで縛りになる
        [Test]
        public void Play_StartsPartialSuitLock_WhenPartialSuitLockEnabled()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[] { Cards("S3 H3 S9"), Cards("S4 D4 C9"), Cards("H5 C5 D9") },
                0,
                DaifugoRuleSettings.Basic.With(
                    isSuitLockEnabled: true,
                    isPartialSuitLockEnabled: true
                )
            );
            game.Play(0, Cards("S3 H3"));

            DaifugoActionResult result = game.Play(1, Cards("S4 D4"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.SuitLockStarted));
            CollectionAssert.AreEqual(new[] { CardSuit.Spade }, game.LockedSuits);
            // ♠を含まない 2 枚は出せない
            Assert.IsNull(game.FindPlay(2, Cards("H5 C5")));
        }

        // 片縛りだけが有効でも（縛りが無効でも）縛りになる。スートが全て同じ時は、その全てのスートで縛られる
        [TestCase("S4 D4", "S")]
        [TestCase("S4 H4", "SH")]
        public void Play_StartsSuitLock_WhenOnlyPartialSuitLockEnabled(
            string second,
            string expectedSuits
        )
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[] { Cards("S3 H3 S9"), Cards("S4 D4 H4 C9"), Cards("H5 C5 D9") },
                0,
                DaifugoRuleSettings.Basic.With(isPartialSuitLockEnabled: true)
            );
            game.Play(0, Cards("S3 H3"));

            DaifugoActionResult result = game.Play(1, Cards(second));

            Assert.IsTrue(result.Has(DaifugoActionEvent.SuitLockStarted));
            Assert.AreEqual(
                expectedSuits,
                string.Concat(game.LockedSuits.Select(suit => suit.ToString()[0]))
            );
        }

        private static readonly DaifugoRuleSettings FiveSkip = DaifugoRuleSettings.Basic.With(
            isFiveSkipEnabled: true
        );

        // 5 スキップ: 5 を出すと、次のプレイヤーを飛ばす（飛ばされたプレイヤーはパスした扱い）
        [Test]
        public void Play_FiveSkip_SkipsNextPlayer()
        {
            DaifugoGame game = CreateGameWithSettings(
                FiveSkip,
                0,
                "S3 S5 S9",
                "S4 S6",
                "S7 S8",
                "D4 D6"
            );

            DaifugoActionResult result = game.Play(0, Cards("S5"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.FiveSkip));
            CollectionAssert.AreEqual(new[] { 1 }, result.SkippedPlayers);
            Assert.AreEqual(2, result.NextPlayer);
            CollectionAssert.AreEqual(new[] { 1 }, game.PassedPlayers);
        }

        // 5 スキップ: 5 を 2 枚出すと、2 人飛ばす
        [Test]
        public void Play_FiveSkip_SkipsAsManyPlayersAsFives()
        {
            DaifugoGame game = CreateGameWithSettings(
                FiveSkip,
                0,
                "S5 H5 S9",
                "S4 S6",
                "S7 S8",
                "D4 D6"
            );

            DaifugoActionResult result = game.Play(0, Cards("S5 H5"));

            CollectionAssert.AreEqual(new[] { 1, 2 }, result.SkippedPlayers);
            Assert.AreEqual(3, result.NextPlayer);
        }

        // 5 スキップ: 他のプレイヤーを全員飛ばすと場が流れ、出したプレイヤーから再開する
        [Test]
        public void Play_FiveSkip_ClearsField_WhenAllOthersSkipped()
        {
            DaifugoGame game = CreateGameWithSettings(FiveSkip, 0, "S5 H5 S9", "S4 S6", "S7 S8");

            DaifugoActionResult result = game.Play(0, Cards("S5 H5"));

            CollectionAssert.AreEqual(new[] { 1, 2 }, result.SkippedPlayers);
            Assert.IsTrue(result.IsFieldCleared);
            Assert.AreEqual(0, result.NextPlayer);
        }

        // 5 スキップ: 飛ばされたプレイヤーもパスに数えるので、残りが全員パスすると場が流れる
        [Test]
        public void Pass_ClearsField_CountingSkippedPlayer()
        {
            DaifugoGame game = CreateGameWithSettings(
                FiveSkip,
                0,
                "S3 S5 S9",
                "S4 S6",
                "S7 S8",
                "D4 D6"
            );
            game.Play(0, Cards("S5"));
            game.Pass(2);

            DaifugoActionResult result = game.Pass(3);

            Assert.IsTrue(result.IsFieldCleared);
            Assert.AreEqual(0, result.NextPlayer);
        }

        private static readonly DaifugoRuleSettings SevenPass = DaifugoRuleSettings.Basic.With(
            isSevenPassEnabled: true
        );

        // 7 渡し: 7 を出すと、次のプレイヤーに渡すカードを選ぶまで手番が進まない。渡すと次のプレイヤーの手番になる
        [Test]
        public void Play_SevenPass_WaitsForCardsAndGivesToNextPlayer()
        {
            DaifugoGame game = CreateGameWithSettings(
                SevenPass,
                0,
                "S3 S7 S9 SK",
                "S4 S8",
                "D4 D5"
            );

            DaifugoActionResult playResult = game.Play(0, Cards("S7"));

            Assert.IsTrue(playResult.Has(DaifugoActionEvent.SevenPass));
            DaifugoPendingChoice choice = playResult.PendingChoice;
            Assert.AreEqual(DaifugoChoiceKind.GiveCards, choice.Kind);
            Assert.AreEqual(1, choice.Count);
            Assert.AreEqual(1, choice.Receiver);
            Assert.AreEqual(0, playResult.NextPlayer);
            Assert.AreSame(choice, game.PendingChoice);
            CollectionAssert.IsEmpty(game.GetLegalPlays(0));
            Assert.IsFalse(game.CanPass(0));
            Assert.Throws<InvalidOperationException>(() => game.Play(0, Cards("S9")));

            DaifugoActionResult result = game.GiveCards(0, Cards("S3"));

            Assert.AreSame(choice, result.ResolvedChoice);
            CollectionAssert.AreEqual(Cards("S3"), result.ChosenCards);
            Assert.IsFalse(result.IsPass);
            Assert.IsNull(game.PendingChoice);
            Assert.AreEqual(1, result.NextPlayer);
            CollectionAssert.AreEqual(Cards("S9 SK"), game.GetHand(0));
            CollectionAssert.AreEqual(Cards("S3 S4 S8"), game.GetHand(1));
        }

        // 7 渡し: 渡して手札がなくなったら上がり
        [Test]
        public void GiveCards_FinishesPlayer_WhenHandBecomesEmpty()
        {
            DaifugoGame game = CreateGameWithSettings(SevenPass, 0, "S3 S7", "S4 S8", "D4 D5");
            game.Play(0, Cards("S7"));

            DaifugoActionResult result = game.GiveCards(0, Cards("S3"));

            Assert.IsTrue(result.IsPlayerFinished);
            CollectionAssert.AreEqual(new[] { 0 }, result.FinishedPlayers);
            CollectionAssert.AreEqual(new[] { 0 }, game.FinishOrder);
        }

        // 7 渡し: 選ぶ枚数が違う・持っていないカードは渡せない
        [Test]
        public void GiveCards_Throws_WhenCardsAreInvalid()
        {
            DaifugoGame game = CreateGameWithSettings(
                SevenPass,
                0,
                "S3 S7 S9 SK",
                "S4 S8",
                "D4 D5"
            );
            game.Play(0, Cards("S7"));

            Assert.Throws<InvalidOperationException>(() => game.GiveCards(0, Cards("S3 S9")));
            Assert.Throws<InvalidOperationException>(() => game.GiveCards(0, Cards("H3")));
            Assert.Throws<InvalidOperationException>(() => game.DiscardCards(0, Cards("S3")));
        }

        // 7 渡し: 出した手で手札がなくなった場合は、渡さずに上がる
        [Test]
        public void Play_SevenPass_DoesNotWait_WhenHandIsEmpty()
        {
            DaifugoGame game = CreateGameWithSettings(SevenPass, 0, "S7", "S4 S8", "D4 D5");

            DaifugoActionResult result = game.Play(0, Cards("S7"));

            Assert.IsNull(result.PendingChoice);
            Assert.IsFalse(result.Has(DaifugoActionEvent.SevenPass));
            Assert.IsTrue(result.IsPlayerFinished);
        }

        private static readonly DaifugoRuleSettings NineReturn = DaifugoRuleSettings.Basic.With(
            isNineReturnEnabled: true
        );

        // 9 戻し: 9 を出すと、前のプレイヤーに渡すカードを選ぶまで手番が進まない。渡すと次のプレイヤーの手番になる
        [Test]
        public void Play_NineReturn_WaitsForCardsAndGivesToPreviousPlayer()
        {
            DaifugoGame game = CreateGameWithSettings(
                NineReturn,
                0,
                "S3 S4 S9 SK",
                "D4 D5",
                "C4 C5"
            );

            DaifugoActionResult playResult = game.Play(0, Cards("S9"));

            Assert.IsTrue(playResult.Has(DaifugoActionEvent.NineReturn));
            DaifugoPendingChoice choice = playResult.PendingChoice;
            Assert.AreEqual(DaifugoChoiceKind.ReturnCards, choice.Kind);
            Assert.AreEqual(1, choice.Count);
            Assert.AreEqual(2, choice.Receiver);
            Assert.AreEqual(0, playResult.NextPlayer);
            Assert.Throws<InvalidOperationException>(() => game.GiveCards(0, Cards("S3")));

            DaifugoActionResult result = game.ReturnCards(0, Cards("S3"));

            Assert.AreSame(choice, result.ResolvedChoice);
            CollectionAssert.AreEqual(Cards("S3"), result.ChosenCards);
            Assert.IsNull(game.PendingChoice);
            Assert.AreEqual(1, result.NextPlayer);
            CollectionAssert.AreEqual(Cards("S4 SK"), game.GetHand(0));
            CollectionAssert.AreEqual(Cards("D4 D5"), game.GetHand(1));
            CollectionAssert.AreEqual(Cards("S3 C4 C5"), game.GetHand(2));
        }

        // 9 戻し: 渡す枚数は 9 の枚数で、ResolveChoice() でも渡せる
        [Test]
        public void ResolveChoice_NineReturn_GivesCountOfNines()
        {
            DaifugoGame game = CreateGameWithSettings(
                NineReturn,
                0,
                "S9 H9 S3 S4 SK",
                "D4 D5",
                "C4 C5"
            );

            DaifugoActionResult playResult = game.Play(0, Cards("S9 H9"));
            Assert.AreEqual(2, playResult.PendingChoice.Count);
            DaifugoActionResult result = game.ResolveChoice(
                0,
                DaifugoChoiceAnswer.FromCards(Cards("S3 S4"))
            );

            Assert.AreEqual(DaifugoChoiceKind.ReturnCards, result.ResolvedChoice.Kind);
            CollectionAssert.AreEqual(Cards("SK"), game.GetHand(0));
            CollectionAssert.AreEqual(Cards("S3 S4 C4 C5"), game.GetHand(2));
        }

        // 9 戻し: 前のプレイヤーが上がっていたら、さらに前のまだ上がっていないプレイヤーに渡す
        [Test]
        public void Play_NineReturn_SkipsFinishedPlayers()
        {
            DaifugoGame game = CreateGameWithSettings(NineReturn, 2, "S3 S9 SK", "D4 D5", "S4");
            game.Play(2, Cards("S4"));

            DaifugoActionResult result = game.Play(0, Cards("S9"));

            Assert.AreEqual(1, result.PendingChoice.Receiver);
        }

        // 9 戻し: 「前」は手番の回る向きの逆（9 リバースと一緒に起きた場合は、変わった後の向きで決める）
        [Test]
        public void Play_NineReturn_FollowsTurnOrderAfterNineReverse()
        {
            DaifugoGame game = CreateGameWithSettings(
                NineReturn.With(isNineReverseEnabled: true),
                0,
                "S3 S9 SK",
                "D4 D5",
                "C4 C5"
            );

            DaifugoActionResult playResult = game.Play(0, Cards("S9"));
            Assert.IsTrue(playResult.Has(DaifugoActionEvent.NineReverse));
            Assert.AreEqual(1, playResult.PendingChoice.Receiver);

            DaifugoActionResult result = game.ReturnCards(0, Cards("S3"));

            Assert.AreEqual(2, result.NextPlayer);
            CollectionAssert.AreEqual(Cards("S3 D4 D5"), game.GetHand(1));
        }

        // 7 と 9 を両方含む手は、7 渡し → 9 戻しの順に選ぶ
        [Test]
        public void Play_SevenPassThenNineReturn()
        {
            DaifugoGame game = CreateGameWithSettings(
                SevenPass.With(isNineReturnEnabled: true),
                0,
                "S7 S8 S9 H3 H4 H5",
                "D4 D6",
                "C4 C5"
            );

            DaifugoActionResult playResult = game.Play(0, Cards("S7 S8 S9"));
            Assert.AreEqual(DaifugoChoiceKind.GiveCards, playResult.PendingChoice.Kind);
            DaifugoActionResult giveResult = game.GiveCards(0, Cards("H3"));
            Assert.AreEqual(DaifugoChoiceKind.ReturnCards, giveResult.PendingChoice.Kind);

            DaifugoActionResult result = game.ReturnCards(0, Cards("H4"));

            Assert.IsNull(result.PendingChoice);
            CollectionAssert.AreEqual(Cards("H5"), game.GetHand(0));
            CollectionAssert.AreEqual(Cards("H3 D4 D6"), game.GetHand(1));
            CollectionAssert.AreEqual(Cards("H4 C4 C5"), game.GetHand(2));
        }

        private static readonly DaifugoRuleSettings PassAround = DaifugoRuleSettings.Basic.With(
            isPassAroundEnabled: true
        );

        // K 牧師: K を出すと、出したプレイヤーから手番の回る順に全員が渡すカードを選び、全員が選び終わったら同時に次のプレイヤーに渡す
        [Test]
        public void Play_PassAround_AllPlayersChooseThenPassAtOnce()
        {
            DaifugoGame game = CreateGameWithSettings(PassAround, 0, "S3 S4 SK", "D5 D6", "C7 C8");

            DaifugoActionResult playResult = game.Play(0, Cards("SK"));

            Assert.IsTrue(playResult.Has(DaifugoActionEvent.PassAround));
            DaifugoPendingChoice choice = playResult.PendingChoice;
            Assert.AreEqual(DaifugoChoiceKind.PassAroundCards, choice.Kind);
            Assert.AreEqual(0, choice.Player);
            Assert.AreEqual(1, choice.Count);
            Assert.AreEqual(1, choice.Receiver);

            DaifugoActionResult first = game.PassAroundCards(0, Cards("S3"));
            Assert.AreEqual(1, first.PendingChoice.Player);
            Assert.AreEqual(2, first.PendingChoice.Receiver);
            // まだ渡していないので、手札はそのまま
            CollectionAssert.AreEqual(Cards("S3 S4"), game.GetHand(0));
            CollectionAssert.AreEqual(Cards("D5 D6"), game.GetHand(1));
            Assert.Throws<InvalidOperationException>(() => game.PassAroundCards(1, Cards("S3")));

            DaifugoActionResult second = game.PassAroundCards(1, Cards("D5"));
            Assert.AreEqual(2, second.PendingChoice.Player);
            Assert.AreEqual(0, second.PendingChoice.Receiver);

            DaifugoActionResult result = game.ResolveChoice(
                2,
                DaifugoChoiceAnswer.FromCards(Cards("C7"))
            );

            Assert.IsTrue(result.Has(DaifugoActionEvent.CardsPassedAround));
            Assert.IsNull(result.PendingChoice);
            Assert.AreEqual(3, result.RotatedCards.Count);
            Assert.AreEqual(1, result.NextPlayer);
            CollectionAssert.AreEqual(Cards("S4 C7"), game.GetHand(0));
            CollectionAssert.AreEqual(Cards("S3 D6"), game.GetHand(1));
            CollectionAssert.AreEqual(Cards("D5 C8"), game.GetHand(2));
        }

        // K 牧師: 渡す枚数は K の枚数で、それぞれの手札の枚数を超えない
        [Test]
        public void Play_PassAround_CountIsKingCountLimitedToHand()
        {
            DaifugoGame game = CreateGameWithSettings(
                PassAround,
                0,
                "SK HK S3 S4 S5",
                "D5 D6 D7",
                "C7"
            );

            DaifugoActionResult playResult = game.Play(0, Cards("SK HK"));
            Assert.AreEqual(2, playResult.PendingChoice.Count);
            DaifugoActionResult first = game.PassAroundCards(0, Cards("S3 S4"));
            Assert.AreEqual(2, first.PendingChoice.Count);
            DaifugoActionResult second = game.PassAroundCards(1, Cards("D5 D6"));

            Assert.AreEqual(1, second.PendingChoice.Count);
        }

        // K 牧師: 上がったプレイヤーは選ばず、渡しも受け取りもしない
        [Test]
        public void Play_PassAround_SkipsFinishedPlayers()
        {
            DaifugoGame game = CreateGameWithSettings(PassAround, 2, "S3 S5 SK", "D5 D6", "S4");
            game.Play(2, Cards("S4"));
            game.Play(0, Cards("SK"));
            game.PassAroundCards(0, Cards("S3"));

            DaifugoActionResult result = game.PassAroundCards(1, Cards("D5"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.CardsPassedAround));
            CollectionAssert.AreEqual(Cards("S5 D5"), game.GetHand(0));
            CollectionAssert.AreEqual(Cards("S3 D6"), game.GetHand(1));
        }

        // K 牧師: Q ボンバーで手札がなくなったプレイヤーは、渡しも受け取りもせずに上がる
        [Test]
        public void Play_QueenBomberThenPassAround_EmptiedPlayerFinishes()
        {
            DaifugoGame game = CreateGameWithSettings(
                PassAround.With(isQueenBomberEnabled: true),
                0,
                "SJ SQ SK S3 S4",
                "H5",
                "C7 C8"
            );
            game.Play(0, Cards("SJ SQ SK"));

            DaifugoActionResult bombResult = game.BombRanks(0, new[] { CardRank.Five });
            Assert.AreEqual(DaifugoChoiceKind.PassAroundCards, bombResult.PendingChoice.Kind);
            Assert.AreEqual(2, bombResult.PendingChoice.Receiver);
            game.PassAroundCards(0, Cards("S3"));
            DaifugoActionResult result = game.PassAroundCards(2, Cards("C7"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.CardsPassedAround));
            CollectionAssert.AreEqual(Cards("S4 C7"), game.GetHand(0));
            CollectionAssert.IsEmpty(game.GetHand(1));
            CollectionAssert.AreEqual(Cards("S3 C8"), game.GetHand(2));
            Assert.IsTrue(game.IsFinished(1));
            CollectionAssert.AreEqual(new[] { 1 }, game.FinishOrder);
        }

        // K 牧師: 出したプレイヤーが K で出し切った場合は起きない
        [Test]
        public void Play_PassAround_DoesNotHappen_WhenPlayerFinishes()
        {
            DaifugoGame game = CreateGameWithSettings(PassAround, 0, "SK", "D5 D6", "C7 C8");

            DaifugoActionResult result = game.Play(0, Cards("SK"));

            Assert.IsNull(result.PendingChoice);
            Assert.IsFalse(result.Has(DaifugoActionEvent.PassAround));
            Assert.IsTrue(result.IsPlayerFinished);
        }

        // K 牧師: 選ぶ途中でリタイアしたプレイヤーは、渡しも受け取りもしない（その前のプレイヤーは、さらに次のプレイヤーに渡す）
        [Test]
        public void Retire_DuringPassAround_SkipsRetiredPlayer()
        {
            DaifugoGame game = CreateGameWithSettings(PassAround, 0, "S3 S4 SK", "D5 D6", "C7 C8");
            game.Play(0, Cards("SK"));
            game.PassAroundCards(0, Cards("S3"));
            DaifugoActionResult retireResult = game.Retire(1);
            Assert.AreEqual(2, retireResult.PendingChoice.Player);

            game.PassAroundCards(2, Cards("C7"));

            CollectionAssert.AreEqual(Cards("S4 C7"), game.GetHand(0));
            CollectionAssert.AreEqual(Cards("D5 D6"), game.GetHand(1));
            CollectionAssert.AreEqual(Cards("S3 C8"), game.GetHand(2));
        }

        // K 牧師: 7 渡しなど出したプレイヤーが選ぶことの後に、全員が選ぶ
        [Test]
        public void Play_SevenPassThenPassAround()
        {
            DaifugoGame game = CreateGameWithSettings(
                SevenPass.With(isPassAroundEnabled: true, sevenPassRanks: new[] { CardRank.Queen }),
                0,
                "SJ SQ SK H3 H4",
                "D5 D6",
                "C7 C8"
            );

            DaifugoActionResult playResult = game.Play(0, Cards("SJ SQ SK"));
            Assert.AreEqual(DaifugoChoiceKind.GiveCards, playResult.PendingChoice.Kind);
            DaifugoActionResult giveResult = game.GiveCards(0, Cards("H3"));

            Assert.IsTrue(giveResult.Has(DaifugoActionEvent.PassAround));
            Assert.AreEqual(DaifugoChoiceKind.PassAroundCards, giveResult.PendingChoice.Kind);
            Assert.AreEqual(0, giveResult.PendingChoice.Player);
            CollectionAssert.AreEqual(Cards("H3 D5 D6"), game.GetHand(1));
        }

        private static readonly DaifugoRuleSettings NineDemand = DaifugoRuleSettings.Basic.With(
            isNineDemandEnabled: true
        );

        // 9 もらい: 9 を出すと、相手と数字を選ぶまで手番が進まない。相手はその数字のカードを全て渡す
        [Test]
        public void Play_NineDemand_TakesAllCardsOfRankFromTarget()
        {
            DaifugoGame game = CreateGameWithSettings(
                NineDemand,
                0,
                "S3 S9 SK",
                "D4 D2 H2",
                "C4 C2"
            );

            DaifugoActionResult playResult = game.Play(0, Cards("S9"));

            Assert.IsTrue(playResult.Has(DaifugoActionEvent.NineDemand));
            DaifugoPendingChoice choice = playResult.PendingChoice;
            Assert.AreEqual(DaifugoChoiceKind.DemandCards, choice.Kind);
            Assert.AreEqual(1, choice.Count);
            Assert.AreEqual(0, playResult.NextPlayer);
            CollectionAssert.AreEqual(new[] { 1, 2 }, game.GetDemandTargets(0));

            DaifugoActionResult result = game.DemandCards(0, 1, CardRank.Two);

            Assert.AreSame(choice, result.ResolvedChoice);
            CollectionAssert.AreEqual(new[] { CardRank.Two }, result.ChosenRanks);
            Assert.AreEqual(1, result.DemandRecord.Giver);
            Assert.AreEqual(0, result.DemandRecord.Receiver);
            CollectionAssert.AreEquivalent(Cards("D2 H2"), result.DemandRecord.Cards);
            Assert.IsNull(game.PendingChoice);
            Assert.AreEqual(1, result.NextPlayer);
            CollectionAssert.AreEquivalent(Cards("S3 SK D2 H2"), game.GetHand(0));
            CollectionAssert.AreEqual(Cards("D4"), game.GetHand(1));
            CollectionAssert.AreEqual(Cards("C4 C2"), game.GetHand(2));
        }

        // 9 もらい: 相手が持っていなければ何も起きない。ジョーカーも（CardRank.None で）もらえる
        [Test]
        public void ResolveChoice_NineDemand_JokerAndMissingRank()
        {
            DaifugoGame game = CreateGameWithSettings(
                NineDemand,
                0,
                "S3 S9 H9 SK",
                "D4 JK JK",
                "C4 C5"
            );

            DaifugoActionResult playResult = game.Play(0, Cards("S9 H9"));
            // 9 を 2 枚出しても、もらうのは 1 回
            Assert.AreEqual(1, playResult.PendingChoice.Count);

            DaifugoActionResult result = game.ResolveChoice(
                0,
                DaifugoChoiceAnswer.FromDemand(2, CardRank.None)
            );

            Assert.AreEqual(DaifugoChoiceKind.DemandCards, result.ResolvedChoice.Kind);
            Assert.AreEqual(0, result.DemandRecord.Cards.Count);
            CollectionAssert.AreEqual(Cards("S3 SK"), game.GetHand(0));
            CollectionAssert.AreEqual(Cards("C4 C5"), game.GetHand(2));
        }

        // 9 もらい: 自分・上がったプレイヤーは相手に選べず、数字でもジョーカーでもないものは選べない
        [Test]
        public void DemandCards_InvalidTargetOrRank_Throws()
        {
            DaifugoGame game = CreateGameWithSettings(NineDemand, 2, "S3 S9 SK", "D4 D5", "S4");
            game.Play(2, Cards("S4"));
            game.Play(0, Cards("S9"));

            CollectionAssert.AreEqual(new[] { 1 }, game.GetDemandTargets(0));
            Assert.Throws<InvalidOperationException>(() => game.DemandCards(0, 0, CardRank.Four));
            Assert.Throws<InvalidOperationException>(() => game.DemandCards(0, 2, CardRank.Four));
            Assert.Throws<InvalidOperationException>(() => game.DemandCards(1, 1, CardRank.Four));
            Assert.Throws<InvalidOperationException>(() => game.DemandCards(0, 1, (CardRank)1));

            DaifugoActionResult result = game.DemandCards(0, 1, CardRank.Four);

            CollectionAssert.AreEqual(Cards("D4"), result.DemandRecord.Cards);
        }

        // 9 もらい: 渡して手札がなくなった相手は、上がる
        [Test]
        public void DemandCards_TargetWithEmptyHand_Finishes()
        {
            DaifugoGame game = CreateGameWithSettings(NineDemand, 0, "S3 S9 SK", "D2 H2", "C4 C5");
            game.Play(0, Cards("S9"));

            DaifugoActionResult result = game.DemandCards(0, 1, CardRank.Two);

            CollectionAssert.AreEqual(new[] { 1 }, result.FinishedPlayers);
            CollectionAssert.AreEqual(new[] { 1 }, game.FinishOrder);
            Assert.AreEqual(2, result.NextPlayer);
        }

        // 9 もらい: 9 を出して上がった場合は起きない
        [Test]
        public void Play_NineDemand_NotWhenPlayerFinishes()
        {
            DaifugoGame game = CreateGameWithSettings(NineDemand, 0, "S9", "D4 D5", "C4 C5");

            DaifugoActionResult result = game.Play(0, Cards("S9"));

            Assert.IsFalse(result.Has(DaifugoActionEvent.NineDemand));
            Assert.IsNull(result.PendingChoice);
            Assert.IsTrue(result.IsPlayerFinished);
        }

        // 9 もらい: 6 バリア中は起きない
        [Test]
        public void Play_NineDemand_NotDuringSixBarrier()
        {
            DaifugoGame game = CreateGameWithSettings(
                NineDemand.With(isSixBarrierEnabled: true),
                0,
                "S6 S3",
                "D9 D4",
                "C4 C5"
            );
            game.Play(0, Cards("S6"));

            DaifugoActionResult result = game.Play(1, Cards("D9"));

            Assert.IsFalse(result.Has(DaifugoActionEvent.NineDemand));
            Assert.IsNull(result.PendingChoice);
        }

        // Q ボンバーと 9 もらいを両方含む手は、Q ボンバー → 9 もらいの順に選ぶ
        [Test]
        public void Play_QueenBomberThenNineDemand()
        {
            DaifugoGame game = CreateGameWithSettings(
                NineDemand.With(isQueenBomberEnabled: true, isStairsEnabled: true),
                0,
                "S9 S10 SJ SQ H3 H4",
                "D4 D2",
                "C4 C5"
            );

            DaifugoActionResult playResult = game.Play(0, Cards("S9 S10 SJ SQ"));
            Assert.AreEqual(DaifugoChoiceKind.BombRanks, playResult.PendingChoice.Kind);
            DaifugoActionResult bombResult = game.BombRanks(0, new[] { CardRank.Four });
            Assert.AreEqual(DaifugoChoiceKind.DemandCards, bombResult.PendingChoice.Kind);

            DaifugoActionResult result = game.DemandCards(0, 1, CardRank.Two);

            Assert.IsNull(result.PendingChoice);
            CollectionAssert.AreEqual(Cards("H3 D2"), game.GetHand(0));
            Assert.AreEqual(0, game.GetHand(1).Count);
        }

        private static readonly DaifugoRuleSettings TenDiscard = DaifugoRuleSettings.Basic.With(
            isTenDiscardEnabled: true
        );

        // 10 捨て: 10 を出すと、捨てるカードを選ぶ。捨てたカードは場に出たカードに加わる
        [Test]
        public void Play_TenDiscard_DiscardsChosenCards()
        {
            DaifugoGame game = CreateGameWithSettings(
                TenDiscard,
                0,
                "S3 S4 S10 SK",
                "S5 S8",
                "D4 D5"
            );
            DaifugoActionResult playResult = game.Play(0, Cards("S10"));
            Assert.IsTrue(playResult.Has(DaifugoActionEvent.TenDiscard));
            Assert.AreEqual(DaifugoChoiceKind.DiscardCards, playResult.PendingChoice.Kind);

            DaifugoActionResult result = game.DiscardCards(0, Cards("S3"));

            CollectionAssert.AreEqual(Cards("S4 SK"), game.GetHand(0));
            CollectionAssert.Contains(game.PlayedCards, Card.Parse("S3"));
            Assert.AreEqual(1, result.NextPlayer);
        }

        // 10 捨て: 捨てる枚数は 10 の枚数だが、残りの手札の枚数を超えない
        [Test]
        public void Play_TenDiscard_LimitsCountToHand()
        {
            DaifugoGame game = CreateGameWithSettings(
                TenDiscard,
                0,
                "S10 H10 S3",
                "S5 S8",
                "D4 D5"
            );

            DaifugoActionResult result = game.Play(0, Cards("S10 H10"));

            Assert.AreEqual(1, result.PendingChoice.Count);
        }

        // 7 と 10 を両方含む手は、7 渡し → 10 捨ての順に選ぶ
        [Test]
        public void Play_SevenPassThenTenDiscard()
        {
            DaifugoGame game = CreateGameWithSettings(
                SevenPass.With(isTenDiscardEnabled: true),
                0,
                "S7 S8 S9 S10 H3 H4 H5",
                "D4 D6",
                "C4 C5"
            );

            DaifugoActionResult playResult = game.Play(0, Cards("S7 S8 S9 S10"));
            Assert.AreEqual(DaifugoChoiceKind.GiveCards, playResult.PendingChoice.Kind);
            DaifugoActionResult giveResult = game.GiveCards(0, Cards("H3"));
            Assert.AreEqual(DaifugoChoiceKind.DiscardCards, giveResult.PendingChoice.Kind);
            Assert.AreEqual(0, giveResult.NextPlayer);

            DaifugoActionResult result = game.DiscardCards(0, Cards("H4"));

            Assert.IsNull(result.PendingChoice);
            CollectionAssert.AreEqual(Cards("H5"), game.GetHand(0));
            Assert.AreEqual(1, result.NextPlayer);
        }

        // 8 切りの数字を 4 にすると 4 切りになる（4 で場が流れ、8 では流れない）
        [Test]
        public void Play_EightCutRanks_FourCut()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(
                    isEightCutEnabled: true,
                    eightCutRanks: new[] { CardRank.Four }
                ),
                0,
                "S3 S8",
                "S4 S5",
                "H6 H10",
                "D6 D7"
            );
            game.Play(0, Cards("S3"));

            DaifugoActionResult fourResult = game.Play(1, Cards("S4"));

            Assert.IsTrue(fourResult.Has(DaifugoActionEvent.EightCut));
            Assert.IsTrue(fourResult.IsFieldCleared);
            Assert.AreEqual(1, game.CurrentPlayer);

            game.Play(1, Cards("S5"));
            game.Pass(2);
            game.Pass(3);
            DaifugoActionResult eightResult = game.Play(0, Cards("S8"));

            Assert.IsFalse(eightResult.Has(DaifugoActionEvent.EightCut));
            Assert.IsFalse(eightResult.IsFieldCleared);
        }

        // 11 バックの数字を 4・7・J にすると、どれでも 11 バックになる。11 バック中にもう一度出しても 11 バックのまま
        [Test]
        public void Play_ElevenBackRanks_AnyRankStartsBack_AndStaysDuringBack()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(
                    deck: Deck.Create(0),
                    isElevenBackEnabled: true,
                    elevenBackRanks: new[] { CardRank.Four, CardRank.Seven, CardRank.Jack }
                ),
                0,
                "S7 SK",
                "H4 HQ",
                "D3 D2",
                "C5 CA"
            );

            DaifugoActionResult sevenResult = game.Play(0, Cards("S7"));
            Assert.IsTrue(sevenResult.Has(DaifugoActionEvent.ElevenBackStarted));
            Assert.IsTrue(game.IsStrengthReversed);

            DaifugoActionResult fourResult = game.Play(1, Cards("H4"));

            Assert.IsFalse(fourResult.Has(DaifugoActionEvent.ElevenBackStarted));
            Assert.IsTrue(game.IsElevenBack);
            Assert.IsTrue(game.IsStrengthReversed);
            Assert.IsNotNull(game.FindPlay(2, Cards("D3")));
            Assert.IsNull(game.FindPlay(2, Cards("D2")));
        }

        // 1 つの数字に複数の効果を割り当てると、全て起きる（7 で 9 リバース・7 渡し・10 捨て）
        [Test]
        public void Play_RankWithMultipleEffects_TriggersAll()
        {
            CardRank[] seven = { CardRank.Seven };
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(
                    isNineReverseEnabled: true,
                    isSevenPassEnabled: true,
                    isTenDiscardEnabled: true,
                    nineReverseRanks: seven,
                    tenDiscardRanks: seven
                ),
                0,
                "S7 H3 H4 H5",
                "D4 D6",
                "C4 C5",
                "S9 S10"
            );

            DaifugoActionResult playResult = game.Play(0, Cards("S7"));

            Assert.IsTrue(playResult.Has(DaifugoActionEvent.NineReverse));
            Assert.IsTrue(playResult.Has(DaifugoActionEvent.SevenPass));
            Assert.IsTrue(playResult.Has(DaifugoActionEvent.TenDiscard));
            Assert.IsTrue(game.IsTurnOrderReversed);
            Assert.AreEqual(DaifugoChoiceKind.GiveCards, playResult.PendingChoice.Kind);

            // 向きが逆なので、7 渡しのカードは手番が次に回るプレイヤー 3 に渡る
            DaifugoActionResult giveResult = game.GiveCards(0, Cards("H3"));
            Assert.AreEqual(DaifugoChoiceKind.DiscardCards, giveResult.PendingChoice.Kind);
            DaifugoActionResult result = game.DiscardCards(0, Cards("H4"));

            CollectionAssert.AreEqual(Cards("H5"), game.GetHand(0));
            CollectionAssert.Contains(game.GetHand(3), Card.Parse("H3"));
            Assert.AreEqual(3, result.NextPlayer);
        }

        // 5 スキップの数字を複数にすると、手の中のそれらの数字のカードの枚数だけ飛ばす（4 5 6 の階段で 4・6 なら 2 人）
        [Test]
        public void Play_FiveSkipRanks_SkipsByCountOfRanks()
        {
            DaifugoGame game = CreateGameWithSettings(
                FiveSkip.With(fiveSkipRanks: new[] { CardRank.Four, CardRank.Six }),
                0,
                "S4 S5 S6 S9",
                "H3 H7",
                "D3 D7",
                "C3 C8"
            );

            DaifugoActionResult result = game.Play(0, Cards("S4 S5 S6"));

            CollectionAssert.AreEqual(new[] { 1, 2 }, result.SkippedPlayers);
            Assert.AreEqual(3, result.NextPlayer);
        }

        // Q ボンバーの数字を変えると、その数字で指定する（K を出すと Q ボンバー。Q では起きない）
        [Test]
        public void Play_QueenBomberRanks_UsesConfiguredRank()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(
                    isQueenBomberEnabled: true,
                    queenBomberRanks: new[] { CardRank.King }
                ),
                0,
                "SQ SK S3",
                "H4 H6 HA",
                "D5 D2"
            );

            DaifugoActionResult queenResult = game.Play(0, Cards("SQ"));
            Assert.IsNull(queenResult.PendingChoice);
            game.Play(1, Cards("HA"));
            game.Pass(2);
            game.Pass(0);
            game.Play(1, Cards("H4"));
            game.Pass(2);

            DaifugoActionResult kingResult = game.Play(0, Cards("SK"));

            Assert.IsTrue(kingResult.Has(DaifugoActionEvent.QueenBomber));
            Assert.AreEqual(DaifugoChoiceKind.BombRanks, kingResult.PendingChoice.Kind);
            Assert.AreEqual(1, kingResult.PendingChoice.Count);
        }

        private static readonly DaifugoRuleSettings NineReverse = DaifugoRuleSettings.Basic.With(
            isNineReverseEnabled: true
        );

        // 9 リバース: 9 を出すと、場が流れるまで手番の回る向きが逆になる
        [Test]
        public void Play_NineReverse_ReversesTurnOrderUntilFieldCleared()
        {
            DaifugoGame game = CreateGameWithSettings(
                NineReverse,
                0,
                "S3 S9",
                "S4 S8",
                "D4 D5",
                "C4 C5"
            );

            DaifugoActionResult result = game.Play(0, Cards("S9"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.NineReverse));
            Assert.IsTrue(game.IsTurnOrderReversed);
            Assert.AreEqual(3, result.NextPlayer);
            game.Pass(3);
            Assert.AreEqual(2, game.CurrentPlayer);
            game.Pass(2);
            DaifugoActionResult clearResult = game.Pass(1);
            Assert.IsTrue(clearResult.IsFieldCleared);
            Assert.IsFalse(game.IsTurnOrderReversed);
            Assert.AreEqual(0, game.CurrentPlayer);
        }

        // 9 リバース: 逆向きで場が流れた時、場に出したプレイヤーが上がっていれば、逆向きで次のプレイヤーから
        [Test]
        public void Pass_LeaderFollowsReversedOrder_WhenFieldPlayerFinished()
        {
            DaifugoGame game = CreateGameWithSettings(
                NineReverse,
                1,
                "S3 S4",
                "S9",
                "D4 D5",
                "C4 C5"
            );
            game.Play(1, Cards("S9"));
            game.Pass(0);
            game.Pass(3);

            DaifugoActionResult result = game.Pass(2);

            Assert.IsTrue(result.IsFieldCleared);
            Assert.AreEqual(0, result.NextPlayer);
        }

        private static readonly DaifugoRuleSettings QueenBomber = DaifugoRuleSettings.Basic.With(
            isQueenBomberEnabled: true
        );

        // Q ボンバー: Q を出すと数字を指定し、まだ上がっていない全員がその数字のカードを全て捨てる
        [Test]
        public void Play_QueenBomber_RemovesRankFromAllHands()
        {
            DaifugoGame game = CreateGameWithSettings(
                QueenBomber,
                0,
                "SQ S3 H3 S4",
                "D3 C5 S6",
                "C3 S7 S8"
            );
            DaifugoActionResult playResult = game.Play(0, Cards("SQ"));
            Assert.IsTrue(playResult.Has(DaifugoActionEvent.QueenBomber));
            Assert.AreEqual(DaifugoChoiceKind.BombRanks, playResult.PendingChoice.Kind);
            Assert.AreEqual(1, playResult.PendingChoice.Count);

            DaifugoActionResult result = game.BombRanks(0, new[] { CardRank.Three });

            CollectionAssert.AreEqual(new[] { CardRank.Three }, result.ChosenRanks);
            CollectionAssert.AreEqual(Cards("S4"), game.GetHand(0));
            CollectionAssert.AreEqual(Cards("C5 S6"), game.GetHand(1));
            CollectionAssert.AreEqual(Cards("S7 S8"), game.GetHand(2));
            CollectionAssert.AreEquivalent(Cards("S3 H3"), result.BombedCards[0]);
            CollectionAssert.AreEqual(Cards("D3"), result.BombedCards[1]);
            CollectionAssert.IsSubsetOf(Cards("S3 H3 D3 C3"), game.PlayedCards);
            Assert.AreEqual(1, result.NextPlayer);
        }

        // Q ボンバー: 捨てて手札がなくなった他のプレイヤーも上がる
        [Test]
        public void BombRanks_FinishesOtherPlayer_WhenHandBecomesEmpty()
        {
            DaifugoGame game = CreateGameWithSettings(QueenBomber, 0, "SQ S3 S4", "D3", "C3 S7");
            game.Play(0, Cards("SQ"));

            DaifugoActionResult result = game.BombRanks(0, new[] { CardRank.Three });

            CollectionAssert.AreEqual(new[] { 1 }, result.FinishedPlayers);
            Assert.IsFalse(result.IsPlayerFinished);
            Assert.IsTrue(game.IsFinished(1));
            Assert.AreEqual(2, result.NextPlayer);
        }

        // Q ボンバー: 数字の数が違う・重なる場合は選べない
        [Test]
        public void BombRanks_Throws_WhenRanksAreInvalid()
        {
            DaifugoGame game = CreateGameWithSettings(
                QueenBomber,
                0,
                "SQ HQ S3 S4",
                "D3 D9",
                "C3 S7"
            );
            DaifugoActionResult playResult = game.Play(0, Cards("SQ HQ"));
            Assert.AreEqual(2, playResult.PendingChoice.Count);

            Assert.Throws<InvalidOperationException>(() =>
                game.BombRanks(0, new[] { CardRank.Three })
            );
            Assert.Throws<InvalidOperationException>(() =>
                game.BombRanks(0, new[] { CardRank.Three, CardRank.Three })
            );
            Assert.Throws<InvalidOperationException>(() =>
                game.BombRanks(0, new[] { CardRank.Three, CardRank.None })
            );
        }

        private static readonly DaifugoRuleSettings NumberLock = DaifugoRuleSettings.Basic.With(
            isNumberLockEnabled: true
        );

        // 数字縛り: 1 つ強い数字が続くと縛りになり、次は 1 つ強い数字しか出せない。ジョーカーだけの手はその数字の代わりになる
        [Test]
        public void Play_NumberLock_RequiresNextRank()
        {
            DaifugoGame game = CreateGameWithSettings(
                NumberLock,
                0,
                "S5 S9 SK",
                "S6 JK SA",
                "S7 S8 D9"
            );
            game.Play(0, Cards("S5"));

            DaifugoActionResult result = game.Play(1, Cards("S6"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.NumberLockStarted));
            Assert.AreEqual(CardRank.Six, game.LockedRank);
            Assert.IsNull(game.FindPlay(2, Cards("S8")));
            game.Play(2, Cards("S7"));
            Assert.AreEqual(CardRank.Seven, game.LockedRank);
            Assert.IsNull(game.FindPlay(0, Cards("S9")));
            game.Pass(0);
            game.Play(1, Cards("JK"));
            Assert.AreEqual(CardRank.Eight, game.LockedRank);
            Assert.IsNull(game.FindPlay(2, Cards("S8")));
            Assert.IsNotNull(game.FindPlay(2, Cards("D9")));
        }

        // 数字縛り・差の数字縛り中も、ジョーカーだけの手の上にジョーカーだけの手は出せない（ジョーカーは数字の代わりにならない）
        [Test]
        [TestCase(false)]
        [TestCase(true)]
        public void Play_NumberLock_JokerCannotBeatJoker(bool isStepNumberLock)
        {
            DaifugoGame game = CreateGameWithSettings(
                isStepNumberLock ? StepNumberLock : NumberLock,
                0,
                "S5 JK SK",
                isStepNumberLock ? "S7 SA" : "S6 SA",
                "S8 JK D9"
            );
            game.Play(0, Cards("S5"));
            game.Play(1, Cards(isStepNumberLock ? "S7" : "S6"));
            Assert.IsNotNull(game.LockedRank);

            game.Play(2, Cards("JK"));

            Assert.IsNull(game.FindPlay(0, Cards("JK")));
        }

        // 数字縛りで 2 に縛られていても、ジョーカーだけの手は出せる（縛られた数字は 2 のまま）
        [Test]
        public void Play_NumberLock_JokerCanBePlayed_WhenNoNextRank()
        {
            DaifugoGame game = CreateGameWithSettings(NumberLock, 0, "SA S9", "S2 SK", "JK D9");
            game.Play(0, Cards("SA"));
            game.Play(1, Cards("S2"));
            Assert.AreEqual(CardRank.Two, game.LockedRank);

            game.Play(2, Cards("JK"));

            Assert.AreEqual(CardRank.Two, game.LockedRank);
            Assert.IsNotNull(game.FieldPlay);
            Assert.IsTrue(game.FieldPlay.IsJokerOnly);
        }

        // 数字縛りは、場が流れると解除される
        [Test]
        public void Pass_ClearsNumberLock_WhenFieldCleared()
        {
            DaifugoGame game = CreateGameWithSettings(NumberLock, 0, "S5 S9", "S6 SA", "S8 D9");
            game.Play(0, Cards("S5"));
            game.Play(1, Cards("S6"));
            game.Pass(2);
            game.Pass(0);

            Assert.IsNull(game.LockedRank);
            Assert.IsNull(game.FieldPlay);
        }

        private static readonly DaifugoRuleSettings StepNumberLock = DaifugoRuleSettings.Basic.With(
            isStepNumberLockEnabled: true
        );

        // 差の数字縛り: 2 つ強い数字が続くと縛りになり、次も 2 つ強い数字しか出せない。ジョーカーだけの手はその数字の代わりになる
        [Test]
        public void Play_StepNumberLock_RequiresRankByStep()
        {
            DaifugoGame game = CreateGameWithSettings(
                StepNumberLock,
                0,
                "S5 S10 SK",
                "S7 JK SA",
                "S8 S9 DK"
            );
            game.Play(0, Cards("S5"));

            DaifugoActionResult result = game.Play(1, Cards("S7"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.StepNumberLockStarted));
            Assert.IsFalse(result.Has(DaifugoActionEvent.NumberLockStarted));
            Assert.AreEqual(CardRank.Seven, game.LockedRank);
            Assert.AreEqual(2, game.LockedRankStep);
            Assert.IsNull(game.FindPlay(2, Cards("S8")));
            result = game.Play(2, Cards("S9"));
            Assert.IsFalse(result.Has(DaifugoActionEvent.StepNumberLockStarted));
            Assert.AreEqual(CardRank.Nine, game.LockedRank);
            Assert.IsNull(game.FindPlay(0, Cards("S10")));
            game.Pass(0);
            game.Play(1, Cards("JK"));
            Assert.AreEqual(CardRank.Jack, game.LockedRank);
            Assert.IsNotNull(game.FindPlay(2, Cards("DK")));
        }

        // 差の数字縛りだけが有効なら、1 つ強い数字が続いても縛りにならない。場が流れると解除される
        [Test]
        public void StepNumberLock_DoesNotStartByNextRank_AndClearsWithField()
        {
            DaifugoGame game = CreateGameWithSettings(StepNumberLock, 0, "S5 S9", "S6 SA", "S8 D9");
            game.Play(0, Cards("S5"));
            game.Play(1, Cards("S6"));
            Assert.IsFalse(game.IsNumberLocked);

            game.Play(2, Cards("S8"));
            Assert.AreEqual(2, game.LockedRankStep);
            game.Pass(0);
            game.Pass(1);

            Assert.IsNull(game.LockedRank);
            Assert.AreEqual(0, game.LockedRankStep);
        }

        // 数字縛りと両方有効なら、先に続いた差で縛られ、場が流れるまで差は変わらない
        [TestCase("S6", DaifugoActionEvent.NumberLockStarted, 1, "S7", "S8")]
        [TestCase("S7", DaifugoActionEvent.StepNumberLockStarted, 2, "S9", "S8")]
        public void Play_LocksByFirstStep_WhenBothNumberLocksEnabled(
            string second,
            DaifugoActionEvent expectedEvent,
            int expectedStep,
            string playable,
            string notPlayable
        )
        {
            DaifugoGame game = CreateGameWithSettings(
                StepNumberLock.With(isNumberLockEnabled: true),
                0,
                "S5 SK",
                "S6 S7 SA",
                "S7 S8 S9 DK"
            );
            game.Play(0, Cards("S5"));

            DaifugoActionResult result = game.Play(1, Cards(second));

            Assert.IsTrue(result.Has(expectedEvent));
            Assert.AreEqual(expectedStep, game.LockedRankStep);
            Assert.IsNull(game.FindPlay(2, Cards(notPlayable)));
            game.Play(2, Cards(playable));
            Assert.AreEqual(expectedStep, game.LockedRankStep);
        }

        // 差を複数にすると、どの差でも縛りになり、次からは縛りになった時の差だけ強い数字しか出せない
        [TestCase("S6", 1, "S7", "S8")]
        [TestCase("S7", 2, "S9", "S8")]
        [TestCase("S8", 3, "SJ", "S9")]
        [TestCase("S9", 0, "S10", null)] // 4 つ差は縛りにならない
        public void Play_StepNumberLock_KeepsStartedStep_WhenMultipleSteps(
            string second,
            int expectedStep,
            string playable,
            string notPlayable
        )
        {
            DaifugoGame game = CreateGameWithSettings(
                StepNumberLock.With(stepNumberLockSteps: new[] { 1, 2, 3 }),
                0,
                "S5 SK",
                "S6 S7 S8 S9 SA",
                "S7 S8 S9 S10 SJ DK"
            );
            game.Play(0, Cards("S5"));

            DaifugoActionResult result = game.Play(1, Cards(second));

            Assert.AreEqual(expectedStep > 0, result.Has(DaifugoActionEvent.StepNumberLockStarted));
            Assert.AreEqual(expectedStep, game.LockedRankStep);
            Assert.IsNotNull(game.FindPlay(2, Cards(playable)));
            if (notPlayable != null)
            {
                Assert.IsNull(game.FindPlay(2, Cards(notPlayable)));
            }
        }

        // 差に 1 を含めて数字縛りと両方有効にした場合、1 つ差は数字縛りとして 1 回だけ起きる
        [Test]
        public void Play_StartsNumberLockOnce_WhenStepsContainOne()
        {
            DaifugoGame game = CreateGameWithSettings(
                StepNumberLock.With(
                    isNumberLockEnabled: true,
                    stepNumberLockSteps: new[] { 1, 2, 3 }
                ),
                0,
                "S5 SK",
                "S6 SA",
                "S7 DK"
            );
            game.Play(0, Cards("S5"));

            DaifugoActionResult result = game.Play(1, Cards("S6"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.NumberLockStarted));
            Assert.IsFalse(result.Has(DaifugoActionEvent.StepNumberLockStarted));
            Assert.AreEqual(1, game.LockedRankStep);
        }

        // 8 切りで同時に場が流れる場合、差の数字縛りは起きなかったことにする
        [Test]
        public void Play_StepNumberLock_DoesNotStart_WhenEightCut()
        {
            DaifugoGame game = CreateGameWithSettings(
                StepNumberLock.With(isEightCutEnabled: true),
                0,
                "S6 S9",
                "S8 SA",
                "S7 D9"
            );
            game.Play(0, Cards("S6"));

            DaifugoActionResult result = game.Play(1, Cards("S8"));

            Assert.IsFalse(result.Has(DaifugoActionEvent.StepNumberLockStarted));
            Assert.IsFalse(game.IsNumberLocked);
        }

        private static readonly DaifugoRuleSettings Gekokujo = DaifugoRuleSettings.Basic.With(
            isGekokujoEnabled: true,
            isDaifugoFallEnabled: true
        );

        // 下剋上: 前のゲームの大貧民が最初に上がると、その場でゲームが終わり、順位が前のゲームと逆になる（都落ちは起きない）
        [Test]
        public void Play_Gekokujo_EndsGameWithReversedOrder()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[] { Cards("S4 S5"), Cards("S6 S7"), Cards("S8 S9"), Cards("S3") },
                3,
                Gekokujo,
                new DaifugoGameResult(new[] { 0, 1, 2, 3 })
            );

            DaifugoActionResult result = game.Play(3, Cards("S3"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.Gekokujo));
            Assert.IsTrue(result.IsGameOver);
            Assert.IsFalse(result.Has(DaifugoActionEvent.DaifugoFall));
            Assert.AreEqual(DaifugoPhase.Finished, game.Phase);
            CollectionAssert.AreEqual(new[] { 3, 2, 1, 0 }, game.FinishOrder);
            Assert.AreEqual(0, result.LastPlacePlayer);
        }

        // 下剋上は、大貧民以外が最初に上がった場合や、1 ゲーム目には起きない
        [Test]
        public void Play_DoesNotGekokujo_WhenOtherPlayerFinishesFirst()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[] { Cards("S4 S5"), Cards("S3"), Cards("S8 S9"), Cards("S6 S7") },
                1,
                Gekokujo.With(isDaifugoFallEnabled: false),
                new DaifugoGameResult(new[] { 0, 1, 2, 3 })
            );
            DaifugoGame firstGame = CreateGameWithSettings(
                Gekokujo,
                3,
                "S4 S5",
                "S6 S7",
                "S8 S9",
                "S3"
            );

            Assert.IsFalse(game.Play(1, Cards("S3")).Has(DaifugoActionEvent.Gekokujo));
            Assert.IsFalse(firstGame.Play(3, Cards("S3")).Has(DaifugoActionEvent.Gekokujo));
        }

        private static readonly DaifugoRuleSettings DaifugoLeeway = DaifugoRuleSettings.Basic.With(
            isDaifugoLeewayEnabled: true
        );

        // 大富豪の余裕: 前のゲームの大富豪は、最初の手番では出せる手がなく、パスするしかない。2 回目の手番からは普通に出せる
        [Test]
        public void Pass_DaifugoLeeway_DaifugoMustPassOnFirstTurn()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[] { Cards("S4 S6 SK"), Cards("S5 S7"), Cards("D4 D5"), Cards("S3 C3") },
                3,
                DaifugoLeeway,
                new DaifugoGameResult(new[] { 0, 1, 2, 3 })
            );
            game.Play(3, Cards("S3"));

            Assert.IsTrue(game.IsPassRequired(0));
            Assert.IsEmpty(game.GetLegalPlays(0));
            Assert.IsNull(game.FindPlay(0, Cards("S4")));
            Assert.IsTrue(game.CanPass(0));
            Assert.Throws<InvalidOperationException>(() => game.Play(0, Cards("S4")));

            DaifugoActionResult result = game.Pass(0);

            Assert.IsTrue(result.Has(DaifugoActionEvent.DaifugoLeeway));
            Assert.IsFalse(game.IsPassRequired(0));
            game.Play(1, Cards("S5"));
            Assert.IsFalse(game.Pass(2).Has(DaifugoActionEvent.DaifugoLeeway));
            game.Pass(3);
            Assert.AreEqual(0, game.CurrentPlayer);
            Assert.IsNotNull(game.FindPlay(0, Cards("S6")));
        }

        // 大富豪の余裕: 大富豪が最初に出すプレイヤーの時は、場が空のままパスし、次のプレイヤーが代わりに出す（場は流れない）
        [Test]
        public void Pass_DaifugoLeeway_NextPlayerLeads_WhenDaifugoIsLeader()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[] { Cards("S4 S6"), Cards("S5 S7"), Cards("D4 D5"), Cards("S3 C3") },
                0,
                DaifugoLeeway,
                new DaifugoGameResult(new[] { 0, 1, 2, 3 })
            );

            Assert.IsTrue(game.CanPass(0));

            DaifugoActionResult result = game.Pass(0);

            Assert.IsTrue(result.Has(DaifugoActionEvent.DaifugoLeeway));
            Assert.IsFalse(result.Has(DaifugoActionEvent.FieldCleared));
            Assert.AreEqual(1, game.CurrentPlayer);
            Assert.IsNull(game.FieldPlay);
            Assert.IsFalse(game.CanPass(1));
        }

        // 大富豪の余裕は、1 ゲーム目（前のゲームの大富豪がいない）と、ルールが無効な時は起きない
        [Test]
        public void CanPass_DaifugoLeeway_DoesNotApply_InFirstGameOrWhenDisabled()
        {
            DaifugoGame firstGame = CreateGameWithSettings(DaifugoLeeway, 0, "S4 S6", "S5 S7");
            DaifugoGame disabledGame = DaifugoGame.FromHands(
                new[] { Cards("S4 S6"), Cards("S5 S7") },
                0,
                DaifugoRuleSettings.Basic,
                new DaifugoGameResult(new[] { 0, 1 })
            );

            Assert.IsFalse(firstGame.IsPassRequired(0));
            Assert.IsFalse(firstGame.CanPass(0));
            Assert.IsNotEmpty(firstGame.GetLegalPlays(0));
            Assert.IsFalse(disabledGame.IsPassRequired(0));
            Assert.IsFalse(disabledGame.CanPass(0));
        }

        // 大富豪の余裕: 最初の手番を 5 スキップで飛ばされた時も、最初の手番が終わった扱いになる
        [Test]
        public void Play_DaifugoLeeway_FiveSkippedDaifugoCanPlayAfterwards()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[] { Cards("S5 S9"), Cards("S6 SK"), Cards("D3 D4"), Cards("C3 C4") },
                0,
                DaifugoLeeway.With(isFiveSkipEnabled: true),
                new DaifugoGameResult(new[] { 1, 0, 2, 3 })
            );

            DaifugoActionResult result = game.Play(0, Cards("S5"));

            CollectionAssert.AreEqual(new[] { 1 }, result.SkippedPlayers);
            Assert.IsFalse(result.Has(DaifugoActionEvent.DaifugoLeeway));
            Assert.IsFalse(game.IsPassRequired(1));
        }

        // 大富豪の余裕: 最初の手番でパスするかどうかも、複製に写る
        [Test]
        public void Clone_CopiesDaifugoLeeway()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[] { Cards("S4 S6"), Cards("S5 S7") },
                0,
                DaifugoLeeway,
                new DaifugoGameResult(new[] { 0, 1 })
            );

            DaifugoGame clone = game.Clone();
            game.Pass(0);

            Assert.IsTrue(clone.IsPassRequired(0));
            Assert.IsTrue(clone.CanPass(0));
        }

        private static readonly DaifugoRuleSettings LuckySeven = DaifugoRuleSettings.Basic.With(
            isLuckySevenEnabled: true
        );

        // ラッキーセブン: 7 をちょうど 3 枚出すと、残りの手札を全て捨てて、その場で上がる（捨てたカードは場に出たカードに加わる）
        [Test]
        public void Play_LuckySeven_DiscardsHandAndFinishes()
        {
            DaifugoGame game = CreateGameWithSettings(
                LuckySeven,
                0,
                "S7 H7 D7 S3 HK",
                "S4 S5",
                "D4 D5"
            );

            DaifugoActionResult result = game.Play(0, Cards("S7 H7 D7"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.LuckySeven));
            Assert.IsTrue(result.IsPlayerFinished);
            CollectionAssert.AreEquivalent(Cards("S3 HK"), result.DiscardedHandCards);
            Assert.IsEmpty(game.GetHand(0));
            CollectionAssert.AreEqual(new[] { 0 }, game.FinishOrder);
            CollectionAssert.AreEquivalent(Cards("S7 H7 D7 S3 HK"), game.PlayedCards);
            Assert.AreEqual(1, result.NextPlayer);
        }

        // ラッキーセブンは、ジョーカーで補った 3 枚でも起きる
        [Test]
        public void Play_LuckySeven_WithJoker()
        {
            DaifugoGame game = CreateGameWithSettings(LuckySeven, 0, "S7 H7 JK S3", "S4 S5");

            DaifugoActionResult result = game.Play(0, Cards("S7 H7 JK"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.LuckySeven));
            Assert.IsTrue(result.IsPlayerFinished);
        }

        // ラッキーセブンは、ちょうど 3 枚の時だけ起きる（2 枚・4 枚・ルールが無効な時は起きない）
        [Test]
        public void Play_DoesNotLuckySeven_WithOtherCountsOrWhenDisabled()
        {
            DaifugoGame twoGame = CreateGameWithSettings(LuckySeven, 0, "S7 H7 S3", "S4 S5");
            DaifugoGame fourGame = CreateGameWithSettings(LuckySeven, 0, "S7 H7 D7 C7 S3", "S4 S5");
            DaifugoGame disabledGame = CreateGameWithSettings(
                DaifugoRuleSettings.Basic,
                0,
                "S7 H7 D7 S3",
                "S4 S5"
            );

            DaifugoActionResult twoResult = twoGame.Play(0, Cards("S7 H7"));
            DaifugoActionResult fourResult = fourGame.Play(0, Cards("S7 H7 D7 C7"));
            DaifugoActionResult disabledResult = disabledGame.Play(0, Cards("S7 H7 D7"));

            Assert.IsFalse(twoResult.Has(DaifugoActionEvent.LuckySeven));
            Assert.IsFalse(fourResult.Has(DaifugoActionEvent.LuckySeven));
            Assert.IsFalse(disabledResult.Has(DaifugoActionEvent.LuckySeven));
            Assert.IsEmpty(disabledResult.DiscardedHandCards);
            CollectionAssert.AreEqual(Cards("S3"), disabledGame.GetHand(0));
        }

        // ラッキーセブンの数字は変えられる（LuckySevenRanks）
        [Test]
        public void Play_LuckySeven_UsesConfiguredRanks()
        {
            DaifugoRuleSettings settings = LuckySeven.With(
                luckySevenRanks: new[] { CardRank.Five }
            );
            DaifugoGame fiveGame = CreateGameWithSettings(settings, 0, "S5 H5 D5 S3", "S4 S6");
            DaifugoGame sevenGame = CreateGameWithSettings(settings, 0, "S7 H7 D7 S3", "S4 S6");

            Assert.IsTrue(fiveGame.Play(0, Cards("S5 H5 D5")).Has(DaifugoActionEvent.LuckySeven));
            Assert.IsFalse(sevenGame.Play(0, Cards("S7 H7 D7")).Has(DaifugoActionEvent.LuckySeven));
        }

        // ラッキーセブンになる手は、残りが禁止のカードだけでも、後で反則上がりになる手として扱わない
        [Test]
        public void LeavesOnlyForbiddenCards_IsFalse_ForLuckySeven()
        {
            DaifugoGame game = CreateGameWithSettings(
                LuckySeven.With(isForbiddenFinishEnabled: true),
                0,
                "S7 H7 D7 JK",
                "S4 S5"
            );
            DaifugoGame disabledGame = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(isForbiddenFinishEnabled: true),
                0,
                "S7 H7 D7 JK",
                "S4 S5"
            );

            Assert.IsFalse(game.LeavesOnlyForbiddenCards(0, game.FindPlay(0, Cards("S7 H7 D7"))));
            Assert.IsTrue(
                disabledGame.LeavesOnlyForbiddenCards(
                    0,
                    disabledGame.FindPlay(0, Cards("S7 H7 D7"))
                )
            );
        }

        // ラッキーセブンで手札がなくなるので、同じ 7 で起きる 7 渡しは選ばない
        [Test]
        public void Play_LuckySeven_SkipsSevenPass()
        {
            DaifugoGame game = CreateGameWithSettings(
                LuckySeven.With(isSevenPassEnabled: true),
                0,
                "S7 H7 D7 S3",
                "S4 S5",
                "D4 D5"
            );

            DaifugoActionResult result = game.Play(0, Cards("S7 H7 D7"));

            Assert.IsNull(result.PendingChoice);
            Assert.IsNull(game.PendingChoice);
            Assert.IsTrue(result.IsPlayerFinished);
        }

        // ラッキーセブンは特殊カードの効果なので、6 バリア中は起きない
        [Test]
        public void Play_DoesNotLuckySeven_DuringSixBarrier()
        {
            DaifugoGame game = CreateGameWithSettings(
                LuckySeven.With(isSixBarrierEnabled: true),
                0,
                "S6 H6 D6 S3",
                "S7 H7 D7 S4"
            );
            game.Play(0, Cards("S6 H6 D6"));

            DaifugoActionResult result = game.Play(1, Cards("S7 H7 D7"));

            Assert.IsFalse(result.Has(DaifugoActionEvent.LuckySeven));
            CollectionAssert.AreEqual(Cards("S4"), game.GetHand(1));
        }

        // 暗殺: 2 の上に 3 を出すと、場は流れずに 3 が場に残る（次のプレイヤーは 3 より強い手を出せる）
        [Test]
        public void Play_Assassination_KeepsFieldWithWeakestPlay()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(isAssassinationEnabled: true),
                0,
                "S2 S9",
                "S3 S8",
                "S4 S7"
            );
            game.Play(0, Cards("S2"));

            DaifugoActionResult result = game.Play(1, Cards("S3"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.Assassination));
            Assert.IsFalse(result.IsFieldCleared);
            CollectionAssert.AreEqual(Cards("S3"), game.FieldPlay.Cards);
            Assert.AreEqual(2, game.CurrentPlayer);
            Assert.IsNotNull(game.FindPlay(2, Cards("S4")));
        }

        private static readonly DaifugoRuleSettings QueenUnlock = DaifugoRuleSettings.Basic.With(
            isSuitLockEnabled: true,
            isNumberLockEnabled: true,
            isQueenUnlockEnabled: true
        );

        // Q 解き: マークの縛り中に Q を出すと、出した後は縛りがなくなる（Q を出す時は縛りを守る）
        [Test]
        public void Play_QueenUnlock_ReleasesSuitLock()
        {
            DaifugoGame game = CreateGameWithSettings(
                QueenUnlock,
                0,
                "S5 SQ HQ S3",
                "S7 HK",
                "D4 D6"
            );
            game.Play(0, Cards("S5"));
            Assert.IsTrue(game.Play(1, Cards("S7")).Has(DaifugoActionEvent.SuitLockStarted));
            game.Pass(2);
            Assert.IsNull(game.FindPlay(0, Cards("HQ")));

            DaifugoActionResult result = game.Play(0, Cards("SQ"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.QueenUnlock));
            Assert.IsFalse(game.IsSuitLocked);
            Assert.IsNotNull(game.FindPlay(1, Cards("HK")));
        }

        // Q 解き: 数字縛り中に Q を出すと、数字の縛りもなくなる（Q で続けて縛りになる場合も、縛りにならない）
        [Test]
        public void Play_QueenUnlock_ReleasesNumberLock()
        {
            DaifugoGame game = CreateGameWithSettings(
                QueenUnlock,
                0,
                "S10 S3",
                "HJ S4",
                "DQ S5",
                "CA S6"
            );
            game.Play(0, Cards("S10"));
            Assert.IsTrue(game.Play(1, Cards("HJ")).Has(DaifugoActionEvent.NumberLockStarted));

            DaifugoActionResult result = game.Play(2, Cards("DQ"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.QueenUnlock));
            Assert.IsFalse(game.IsNumberLocked);
            Assert.IsNotNull(game.FindPlay(3, Cards("CA")));
        }

        // Q 解き: 縛られていない時に Q を出すと、Q で縛りになる場合も縛りにならない（縛りを解いていないので Q 解きは起きない）
        [Test]
        public void Play_QueenUnlock_PreventsNewLock_WithoutEvent()
        {
            DaifugoGame game = CreateGameWithSettings(QueenUnlock, 0, "S9 S3", "SQ S4", "HK S5");
            game.Play(0, Cards("S9"));

            DaifugoActionResult result = game.Play(1, Cards("SQ"));

            Assert.IsFalse(result.Has(DaifugoActionEvent.SuitLockStarted));
            Assert.IsFalse(result.Has(DaifugoActionEvent.QueenUnlock));
            Assert.IsFalse(game.IsSuitLocked);
        }

        // Q 解きは、ルールが無効な時・6 バリア中は起きない。数字は変えられる（QueenUnlockRanks）
        [Test]
        public void Play_QueenUnlock_DisabledOrSixBarrierOrOtherRanks()
        {
            DaifugoGame disabledGame = CreateGameWithSettings(
                QueenUnlock.With(isQueenUnlockEnabled: false),
                0,
                "S5 SQ S3",
                "S7 S4"
            );
            disabledGame.Play(0, Cards("S5"));
            disabledGame.Play(1, Cards("S7"));
            DaifugoActionResult disabledResult = disabledGame.Play(0, Cards("SQ"));

            DaifugoGame barrierGame = CreateGameWithSettings(
                QueenUnlock.With(isSixBarrierEnabled: true),
                0,
                "S6 SQ S3",
                "S8 S4"
            );
            barrierGame.Play(0, Cards("S6"));
            barrierGame.Play(1, Cards("S8"));
            DaifugoActionResult barrierResult = barrierGame.Play(0, Cards("SQ"));

            DaifugoGame kingGame = CreateGameWithSettings(
                QueenUnlock.With(queenUnlockRanks: new[] { CardRank.King }),
                0,
                "S5 SK S3",
                "S7 S4"
            );
            kingGame.Play(0, Cards("S5"));
            kingGame.Play(1, Cards("S7"));
            DaifugoActionResult kingResult = kingGame.Play(0, Cards("SK"));

            Assert.IsFalse(disabledResult.Has(DaifugoActionEvent.QueenUnlock));
            Assert.IsTrue(disabledGame.IsSuitLocked);
            Assert.IsFalse(barrierResult.Has(DaifugoActionEvent.QueenUnlock));
            Assert.IsTrue(barrierGame.IsSuitLocked);
            Assert.IsTrue(kingResult.Has(DaifugoActionEvent.QueenUnlock));
            Assert.IsFalse(kingGame.IsSuitLocked);
        }

        private static readonly DaifugoRuleSettings Uprising = DaifugoRuleSettings.Basic.With(
            isUprisingEnabled: true
        );

        // 一揆: 前のゲームの大貧民が同じ数字の 3 枚を出すと、革命になる（革命中なら元に戻る）
        [Test]
        public void Play_Uprising_TogglesRevolution_WhenDaihinminPlaysThreeOfARank()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[] { Cards("S4 S6"), Cards("H4 H6"), Cards("D4 D6"), Cards("S5 H5 D5 S7") },
                3,
                Uprising,
                new DaifugoGameResult(new[] { 0, 1, 2, 3 })
            );

            DaifugoActionResult result = game.Play(3, Cards("S5 H5 D5"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.Uprising));
            Assert.IsFalse(result.Has(DaifugoActionEvent.RevolutionToggled));
            Assert.IsTrue(game.IsRevolution);
        }

        // 一揆は、大貧民以外が出した時と、1 ゲーム目には起きない
        [Test]
        public void Play_DoesNotUprise_WhenNotDaihinminOrFirstGame()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[] { Cards("S4 S6"), Cards("H4 H6"), Cards("S5 H5 D5 S7"), Cards("D4 D6") },
                2,
                Uprising,
                new DaifugoGameResult(new[] { 0, 1, 2, 3 })
            );
            DaifugoGame firstGame = CreateGameWithSettings(
                Uprising,
                3,
                "S4 S6",
                "H4 H6",
                "D4 D6",
                "S5 H5 D5 S7"
            );

            DaifugoActionResult result = game.Play(2, Cards("S5 H5 D5"));
            DaifugoActionResult firstGameResult = firstGame.Play(3, Cards("S5 H5 D5"));

            Assert.IsFalse(result.Has(DaifugoActionEvent.Uprising));
            Assert.IsFalse(game.IsRevolution);
            Assert.IsFalse(firstGameResult.Has(DaifugoActionEvent.Uprising));
            Assert.IsFalse(firstGame.IsRevolution);
        }

        // 大貧民が革命になる 4 枚を出した時は、革命だけが起きる（一揆と合わせて 2 回入れ替わらない）
        [Test]
        public void Play_DaihinminRevolution_TogglesOnlyOnce_WhenUprisingEnabled()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[] { Cards("S4 S6"), Cards("H4 H6"), Cards("D4 D6"), Cards("S5 H5 D5 C5 S7") },
                3,
                Uprising.With(isRevolutionEnabled: true),
                new DaifugoGameResult(new[] { 0, 1, 2, 3 })
            );

            DaifugoActionResult result = game.Play(3, Cards("S5 H5 D5 C5"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.RevolutionToggled));
            Assert.IsFalse(result.Has(DaifugoActionEvent.Uprising));
            Assert.IsTrue(game.IsRevolution);
        }

        private static readonly DaifugoRuleSettings CardCountRanking =
            DaifugoRuleSettings.Basic.With(isCardCountRankingEnabled: true);

        // 残り枚数で順位: 誰かが上がった時点でゲームが終わり、残りのプレイヤーは手札の枚数が少ない順に順位が付く
        [Test]
        public void Play_CardCountRanking_RanksRemainingPlayersByCardCount()
        {
            DaifugoGame game = CreateGameWithSettings(
                CardCountRanking,
                0,
                "S3",
                "S4 S5 S6",
                "S7",
                "S8 S9"
            );

            DaifugoActionResult result = game.Play(0, Cards("S3"));

            Assert.IsTrue(result.IsPlayerFinished);
            Assert.IsTrue(result.Has(DaifugoActionEvent.CardCountRanking));
            Assert.IsTrue(result.IsGameOver);
            Assert.AreEqual(DaifugoPhase.Finished, game.Phase);
            CollectionAssert.AreEqual(new[] { 0, 2, 3, 1 }, game.FinishOrder);
            CollectionAssert.AreEqual(new[] { 0 }, result.FinishedPlayers);
            Assert.AreEqual(1, result.LastPlacePlayer);
            Assert.AreEqual(DaifugoGame.NoPlayer, result.NextPlayer);
        }

        // 残り枚数で順位: 枚数が同じなら、残りのカードが弱い方が上（一番強いカードから順に比べる）
        [Test]
        public void Play_CardCountRanking_WeakerHandRanksHigher_WhenCountIsSame()
        {
            DaifugoGame game = CreateGameWithSettings(
                CardCountRanking,
                0,
                "S3",
                "S5 SA",
                "S4 S2",
                "S6 HA",
                "S4 SK"
            );

            game.Play(0, Cards("S3"));

            CollectionAssert.AreEqual(new[] { 0, 4, 1, 3, 2 }, game.FinishOrder);
        }

        // 残り枚数で順位: 枚数も残りのカードの強さも同じなら、上がったプレイヤーの次から席順
        [Test]
        public void Play_CardCountRanking_UsesSeatOrderFromFinishedPlayer_WhenHandsAreEqual()
        {
            DaifugoGame game = CreateGameWithSettings(CardCountRanking, 2, "S4", "H4", "S3", "D4");

            game.Play(2, Cards("S3"));

            CollectionAssert.AreEqual(new[] { 2, 3, 0, 1 }, game.FinishOrder);
        }

        // 残り枚数で順位: 終わった時点で強さが逆（革命）なら、強い数字が弱い扱いになる。ジョーカーは最強のまま
        [Test]
        public void Play_CardCountRanking_UsesReversedStrength_AfterRevolution()
        {
            DaifugoGame game = CreateGameWithSettings(
                CardCountRanking.With(isRevolutionEnabled: true),
                0,
                "S5 H5 D5 C5",
                "S3",
                "S2",
                "JK"
            );

            DaifugoActionResult result = game.Play(0, Cards("S5 H5 D5 C5"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.RevolutionToggled));
            CollectionAssert.AreEqual(new[] { 0, 2, 1, 3 }, game.FinishOrder);
        }

        // 残り枚数で順位: 都落ちしたプレイヤーは、残りのプレイヤーより下になる
        [Test]
        public void Play_CardCountRanking_FallenPlayerRanksBelowRemainingPlayers()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[] { Cards("S4"), Cards("S3"), Cards("S5 S6"), Cards("S7") },
                1,
                CardCountRanking.With(isDaifugoFallEnabled: true),
                new DaifugoGameResult(new[] { 0, 1, 2, 3 })
            );

            DaifugoActionResult result = game.Play(1, Cards("S3"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.DaifugoFall));
            Assert.IsTrue(result.IsGameOver);
            CollectionAssert.AreEqual(new[] { 1, 3, 2, 0 }, game.FinishOrder);
            Assert.AreEqual(2, result.LastPlacePlayer);
        }

        // 残り枚数で順位: Q ボンバーで同時に複数人が上がった場合は、上がった全員の順位を付けてから終わる
        [Test]
        public void BombRanks_CardCountRanking_RanksAllFinishedPlayersFirst()
        {
            DaifugoGame game = CreateGameWithSettings(
                CardCountRanking.With(isQueenBomberEnabled: true),
                0,
                "SQ S3",
                "S4 S5",
                "D3",
                "C3 S6 S7"
            );
            game.Play(0, Cards("SQ"));

            DaifugoActionResult result = game.BombRanks(0, new[] { CardRank.Three });

            Assert.IsTrue(result.IsGameOver);
            CollectionAssert.AreEqual(new[] { 0, 2 }, result.FinishedPlayers);
            CollectionAssert.AreEqual(new[] { 0, 2, 1, 3 }, game.FinishOrder);
        }

        // 残り枚数で順位: 反則上がりでは終わらず、なしの場合は上がっても続く
        [Test]
        public void Play_CardCountRanking_DoesNotEnd_OnForbiddenFinishOrWhenDisabled()
        {
            DaifugoGame forbiddenGame = CreateGameWithSettings(
                CardCountRanking.With(isForbiddenFinishEnabled: true),
                0,
                "S2",
                "S4 S5",
                "S6 S7",
                "S8 S9"
            );
            DaifugoGame disabledGame = CreateGameWithSettings(
                DaifugoRuleSettings.Basic,
                0,
                "S3",
                "S4 S5",
                "S6 S7",
                "S8 S9"
            );

            DaifugoActionResult forbiddenResult = forbiddenGame.Play(0, Cards("S2"));
            DaifugoActionResult disabledResult = disabledGame.Play(0, Cards("S3"));

            Assert.IsTrue(forbiddenResult.Has(DaifugoActionEvent.ForbiddenFinish));
            Assert.IsFalse(forbiddenResult.IsGameOver);
            Assert.AreEqual(DaifugoPhase.Playing, forbiddenGame.Phase);
            Assert.IsFalse(disabledResult.IsGameOver);
            Assert.IsFalse(disabledResult.Has(DaifugoActionEvent.CardCountRanking));
        }

        // 残り枚数で順位: CPU だけで進めると、最初に誰かが上がった時点で全員の順位が付いて終わる
        [Test]
        public void CardCountRanking_CpuGamesEndAtFirstFinish()
        {
            const int gameCount = 5;
            const int maxActionCount = 3000;
            var cpu = new DaifugoCpuStrategy();
            for (int seed = 0; seed < gameCount; seed++)
            {
                DaifugoGame game = DaifugoGame.StartFirstGame(
                    DaifugoRuleSettings.Default.With(isCardCountRankingEnabled: true),
                    new DefaultRandomSource(seed)
                );
                for (
                    int count = 0;
                    count < maxActionCount && game.Phase == DaifugoPhase.Playing;
                    count++
                )
                {
                    ApplyCpuAction(game, cpu);
                }

                Assert.AreEqual(DaifugoPhase.Finished, game.Phase, $"seed={seed}");
                Assert.AreEqual(PlayerCount, game.FinishOrder.Distinct().Count(), $"seed={seed}");
                Assert.AreEqual(
                    1,
                    game.History.Count(result => result.Has(DaifugoActionEvent.PlayerFinished)),
                    $"seed={seed}"
                );
            }
        }

        // 階段革命: 4 枚以上の階段を出すと革命になる
        [Test]
        public void Play_StairsRevolution_TogglesRevolution()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(
                    isRevolutionEnabled: true,
                    isStairsRevolutionEnabled: true
                ),
                0,
                "S4 S5 S6 S7 H3",
                "H4",
                "D5",
                "C6"
            );

            DaifugoActionResult result = game.Play(0, Cards("S4 S5 S6 S7"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.RevolutionToggled));
            Assert.IsTrue(game.IsRevolution);
        }

        // 6 戻し: 11 バック中に 6 を出すと、11 バックが終わる
        [Test]
        public void Play_SixReturn_EndsElevenBack()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(isElevenBackEnabled: true, isSixReturnEnabled: true),
                0,
                "SJ S3",
                "H6 HK",
                "D2 D4",
                "C5 CQ"
            );
            game.Play(0, Cards("SJ"));
            Assert.IsTrue(game.IsElevenBack);

            DaifugoActionResult result = game.Play(1, Cards("H6"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.SixReturn));
            Assert.IsFalse(game.IsElevenBack);
            Assert.IsFalse(game.IsStrengthReversed);
            Assert.IsNotNull(game.FindPlay(2, Cards("D2")));
            Assert.IsNull(game.FindPlay(2, Cards("D4")));
        }

        // 6 戻しがない場合や、11 バック中でない場合は、6 を出しても何も起きない
        [Test]
        public void Play_SixReturn_DoesNothing_WhenDisabledOrNotElevenBack()
        {
            DaifugoGame disabled = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(isElevenBackEnabled: true),
                0,
                "SJ S3",
                "H6 HK",
                "D2 D4",
                "C5 CQ"
            );
            disabled.Play(0, Cards("SJ"));
            Assert.IsFalse(disabled.Play(1, Cards("H6")).Has(DaifugoActionEvent.SixReturn));
            Assert.IsTrue(disabled.IsElevenBack);

            DaifugoGame notElevenBack = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(isElevenBackEnabled: true, isSixReturnEnabled: true),
                0,
                "S6 S3",
                "H7 HK",
                "D2 D4",
                "C5 CQ"
            );
            Assert.IsFalse(notElevenBack.Play(0, Cards("S6")).Has(DaifugoActionEvent.SixReturn));
            Assert.IsFalse(notElevenBack.IsElevenBack);
        }

        // 10 封じ: 10 を出すと、場が流れるまで 2 とジョーカーを出せない（複製しても続く）
        [Test]
        public void Play_TenSeal_SealsStrongestRankAndJokerUntilFieldClears()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(isTenSealEnabled: true),
                0,
                "S10 S9",
                "S2 JK SA",
                "DJ DQ DK",
                "C7 C8"
            );

            DaifugoActionResult result = game.Play(0, Cards("S10"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.TenSealStarted));
            Assert.IsTrue(game.IsTenSealed);
            Assert.IsTrue(game.PlayContext.IsTenSealed);
            Assert.IsTrue(game.Clone().IsTenSealed);
            Assert.IsNull(game.FindPlay(1, Cards("S2")));
            Assert.IsNull(game.FindPlay(1, Cards("JK")));
            CollectionAssert.AreEqual(
                new[] { "SA" },
                game.GetLegalPlays(1).Select(play => CardNotation.Format(play.Cards))
            );

            // 封じられた後に出した手の上でも続く
            game.Pass(1);
            game.Play(2, Cards("DJ"));
            Assert.IsTrue(game.IsTenSealed);

            // 場が流れると解除される
            game.Pass(3);
            game.Pass(0);
            game.Pass(1);
            Assert.IsFalse(game.IsTenSealed);
            game.Play(2, Cards("DQ"));
            game.Pass(3);
            game.Pass(0);
            Assert.IsNotNull(game.FindPlay(1, Cards("S2")));
            Assert.IsNotNull(game.FindPlay(1, Cards("JK")));
        }

        // 10 封じ中に強さが逆になると、封じられる数字が 3 になる（2 は封じられない）
        [Test]
        public void Play_TenSeal_SealsWeakestRank_WhenStrengthReversed()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(isTenSealEnabled: true, isElevenBackEnabled: true),
                0,
                "S10 S9",
                "SJ SA",
                "S3 S5 JK",
                "C7 C8"
            );
            game.Play(0, Cards("S10"));
            game.Play(1, Cards("SJ"));

            Assert.IsTrue(game.IsTenSealed);
            Assert.IsTrue(game.IsStrengthReversed);
            Assert.IsNull(game.FindPlay(2, Cards("S3")));
            Assert.IsNull(game.FindPlay(2, Cards("JK")));
            Assert.IsNotNull(game.FindPlay(2, Cards("S5")));
        }

        // 10 封じ中にもう一度 10 を出しても、10 封じは始まり直さない（封じは続く）
        [Test]
        public void Play_TenSeal_DoesNotStartAgain_WhenAlreadySealed()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(isTenSealEnabled: true),
                0,
                "S8 S9 S10 S3",
                "H9 H10 HJ H3",
                "D3 D4",
                "C3 C4"
            );
            Assert.IsTrue(game.Play(0, Cards("S8 S9 S10")).Has(DaifugoActionEvent.TenSealStarted));

            DaifugoActionResult result = game.Play(1, Cards("H9 H10 HJ"));

            Assert.IsFalse(result.Has(DaifugoActionEvent.TenSealStarted));
            Assert.IsTrue(game.IsTenSealed);
        }

        // 8 切りなどで同時に場が流れる場合は、10 封じは起きない
        [Test]
        public void Play_TenSeal_NotStarted_WhenFieldClearsAtSameTime()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(
                    isTenSealEnabled: true,
                    isEightCutEnabled: true,
                    eightCutRanks: new[] { CardRank.Ten }
                ),
                0,
                "S10 H3",
                "H4 HK",
                "D2 D4",
                "C5 CQ"
            );

            DaifugoActionResult result = game.Play(0, Cards("S10"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.EightCut));
            Assert.IsFalse(result.Has(DaifugoActionEvent.TenSealStarted));
            Assert.IsFalse(game.IsTenSealed);
        }

        // 10 封じがない場合は、10 を出しても何も起きない
        [Test]
        public void Play_TenSeal_DoesNothing_WhenDisabled()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic,
                0,
                "S10 S9",
                "S2 JK SA",
                "DJ DQ DK",
                "C7 C8"
            );

            Assert.IsFalse(game.Play(0, Cards("S10")).Has(DaifugoActionEvent.TenSealStarted));
            Assert.IsFalse(game.IsTenSealed);
            Assert.IsNotNull(game.FindPlay(1, Cards("S2")));
            Assert.IsNotNull(game.FindPlay(1, Cards("JK")));
        }

        // 6 バリア: 6 を出すと、場が流れるまで、その後に出した手の効果（8 切り・11 バックなど）が起きない（複製しても続く）
        [Test]
        public void Play_SixBarrier_SuppressesEffectsUntilFieldClears()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(
                    isSixBarrierEnabled: true,
                    isEightCutEnabled: true,
                    isElevenBackEnabled: true
                ),
                0,
                "S6 S9",
                "S8 SK",
                "DJ D3 D4",
                "C4 C5"
            );

            DaifugoActionResult result = game.Play(0, Cards("S6"));
            Assert.IsTrue(result.Has(DaifugoActionEvent.SixBarrierStarted));
            Assert.IsTrue(game.IsSixBarrier);
            Assert.IsTrue(game.PlayContext.IsSixBarrier);
            Assert.IsTrue(game.Clone().IsSixBarrier);

            // 8 を出しても 8 切りにならず、場は流れない
            DaifugoActionResult eight = game.Play(1, Cards("S8"));
            Assert.IsFalse(eight.Has(DaifugoActionEvent.EightCut));
            Assert.IsFalse(eight.IsFieldCleared);
            Assert.AreEqual(2, game.CurrentPlayer);

            // J を出しても 11 バックにならない
            Assert.IsFalse(game.Play(2, Cards("DJ")).Has(DaifugoActionEvent.ElevenBackStarted));
            Assert.IsFalse(game.IsElevenBack);

            // 場が流れると解除される
            game.Pass(3);
            game.Pass(0);
            game.Pass(1);
            Assert.IsFalse(game.IsSixBarrier);
        }

        // 6 バリア中は、7 渡し・9 リバースなども起きない（選ぶことも、手番の向きが変わることもない）
        [Test]
        public void Play_SixBarrier_SuppressesChoicesAndTurnEffects()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(
                    isSixBarrierEnabled: true,
                    isSevenPassEnabled: true,
                    isNineReverseEnabled: true
                ),
                0,
                "S6 S3",
                "S7 H3",
                "S9 D3",
                "C10 C3"
            );
            game.Play(0, Cards("S6"));

            DaifugoActionResult seven = game.Play(1, Cards("S7"));
            Assert.IsFalse(seven.Has(DaifugoActionEvent.SevenPass));
            Assert.IsNull(game.PendingChoice);
            Assert.AreEqual(2, game.CurrentPlayer);

            DaifugoActionResult nine = game.Play(2, Cards("S9"));
            Assert.IsFalse(nine.Has(DaifugoActionEvent.NineReverse));
            Assert.IsFalse(game.IsTurnOrderReversed);
            Assert.AreEqual(3, game.CurrentPlayer);
        }

        // 6 バリアになった手そのものの効果は起きる（8 切りで場が流れる場合は、6 バリアは起きない）
        [Test]
        public void Play_SixBarrier_KeepsOwnEffects_AndNotStarted_WhenFieldClears()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(
                    isSixBarrierEnabled: true,
                    isEightCutEnabled: true,
                    eightCutRanks: new[] { CardRank.Six }
                ),
                0,
                "S6 H3",
                "H4 HK",
                "D2 D4",
                "C5 CQ"
            );

            DaifugoActionResult result = game.Play(0, Cards("S6"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.EightCut));
            Assert.IsFalse(result.Has(DaifugoActionEvent.SixBarrierStarted));
            Assert.IsFalse(game.IsSixBarrier);
        }

        // 6 バリア中は 8 切りが起きないので、7 カウンターで返す機会もない
        [Test]
        public void Play_SixBarrier_NoEightCutCounter()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(
                    isSixBarrierEnabled: true,
                    isEightCutEnabled: true,
                    isSevenCounterEnabled: true
                ),
                0,
                "S6 S3",
                "S8 H3",
                "D7 D3",
                "C4 C3"
            );
            game.Play(0, Cards("S6"));

            DaifugoActionResult result = game.Play(1, Cards("S8"));

            Assert.IsFalse(result.Has(DaifugoActionEvent.EightCutCounterChance));
            Assert.IsNull(game.PendingChoice);
            Assert.AreEqual(2, game.CurrentPlayer);
        }

        // 6 バリア中は、8 切りの数字やジョーカーで上がっても反則上がりにならない
        [Test]
        public void Play_SixBarrier_FinishingWithSpecialCardsIsNotForbidden()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(
                    isSixBarrierEnabled: true,
                    isEightCutEnabled: true,
                    isForbiddenFinishEnabled: true
                ),
                0,
                "S6 S3",
                "S8",
                "JK",
                "C4 C3"
            );
            game.Play(0, Cards("S6"));

            DaifugoActionResult eight = game.Play(1, Cards("S8"));
            DaifugoActionResult joker = game.Play(2, Cards("JK"));

            Assert.IsTrue(eight.Has(DaifugoActionEvent.PlayerFinished));
            Assert.IsFalse(eight.Has(DaifugoActionEvent.ForbiddenFinish));
            Assert.IsTrue(joker.Has(DaifugoActionEvent.PlayerFinished));
            Assert.IsFalse(joker.Has(DaifugoActionEvent.ForbiddenFinish));
        }

        // 6 バリアがない場合は、6 を出しても何も起きず、8 切りもそのまま起きる
        [Test]
        public void Play_SixBarrier_DoesNothing_WhenDisabled()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(isEightCutEnabled: true),
                0,
                "S6 S9",
                "S8 SK",
                "DJ D3 D4",
                "C4 C5"
            );

            Assert.IsFalse(game.Play(0, Cards("S6")).Has(DaifugoActionEvent.SixBarrierStarted));
            Assert.IsFalse(game.IsSixBarrier);
            Assert.IsTrue(game.Play(1, Cards("S8")).Has(DaifugoActionEvent.EightCut));
        }

        // 砂嵐: 3 を 3 枚出すと（場の 3 枚出しの強さに関係なく）場が流れ、出したプレイヤーから再開する
        [Test]
        public void Play_Sandstorm_ClearsFieldAndSamePlayerLeads()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(isSandstormEnabled: true),
                0,
                "S2 H2 D2 S4",
                "S3 H3 D3 S5",
                "C6 C7",
                "C8 C9"
            );
            game.Play(0, Cards("S2 H2 D2"));

            DaifugoActionResult result = game.Play(1, Cards("S3 H3 D3"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.Sandstorm));
            Assert.IsTrue(result.IsFieldCleared);
            Assert.IsNull(game.FieldPlay);
            Assert.AreEqual(1, game.CurrentPlayer);
        }

        // 救急車: 9 を 2 枚出すと場が流れ、出したプレイヤーから再開する
        [Test]
        public void Play_Ambulance_ClearsFieldAndSamePlayerLeads()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(isAmbulanceEnabled: true),
                0,
                "S5 H5 S4",
                "S9 H9 S6",
                "C6 C7",
                "C8 C10"
            );
            game.Play(0, Cards("S5 H5"));

            DaifugoActionResult result = game.Play(1, Cards("S9 H9"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.Ambulance));
            Assert.IsTrue(result.IsFieldCleared);
            Assert.AreEqual(1, game.CurrentPlayer);
        }

        // 救急車がない場合は、9 を 2 枚出しても場は流れない
        [Test]
        public void Play_Ambulance_DoesNothing_WhenDisabled()
        {
            DaifugoGame game = CreateGame(0, "S5 H5 S4", "S9 H9 S6", "C6 C7", "C8 C10");
            game.Play(0, Cards("S5 H5"));

            DaifugoActionResult result = game.Play(1, Cards("S9 H9"));

            Assert.IsFalse(result.Has(DaifugoActionEvent.Ambulance));
            Assert.IsFalse(result.IsFieldCleared);
        }

        // エンペラー: エンペラーには、より強いエンペラーでだけ返せる
        [Test]
        public void Play_Emperor_CanBeBeatenOnlyByStrongerEmperor()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(isEmperorEnabled: true),
                0,
                "S3 H4 D5 C6 H10",
                "C7 H8 D9 S10 H3",
                "S7 S8 S9 SJ",
                "CK"
            );

            game.Play(0, Cards("S3 H4 D5 C6"));

            Assert.AreEqual(PlayType.Emperor, game.FieldPlay.Type);
            Assert.IsNull(game.FindPlay(1, Cards("H3")));
            Assert.IsNotNull(game.FindPlay(1, Cards("C7 H8 D9 S10")));
            game.Play(1, Cards("C7 H8 D9 S10"));
            Assert.IsNull(game.FindPlay(2, Cards("S7 S8 S9 SJ")));
            Assert.AreEqual(0, game.GetLegalPlays(2).Count);
        }

        // エンペラーがない場合は、エンペラーの形では出せない
        [Test]
        public void Play_Emperor_CannotPlay_WhenDisabled()
        {
            DaifugoGame game = CreateGame(0, "S3 H4 D5 C6 S10", "H3", "D3", "C3");

            Assert.IsNull(game.FindPlay(0, Cards("S3 H4 D5 C6")));
            Assert.IsFalse(game.GetLegalPlays(0).Any(play => play.Type == PlayType.Emperor));
        }

        // 選んだカードの出し方を全て返す（自分の手番で、手札にあるカードだけ）
        [Test]
        public void FindPlays_ReturnsAllInterpretations()
        {
            DaifugoGame game = CreateGame(0, "S6 S7 JK S3", "H4", "D4", "C4");

            CollectionAssert.AreEqual(
                new[] { CardRank.Six, CardRank.Five },
                game.FindPlays(0, Cards("S6 S7 JK")).Select(play => play.LowestRank)
            );
            Assert.AreEqual(0, game.FindPlays(1, Cards("H4")).Count);
            Assert.AreEqual(0, game.FindPlays(0, Cards("S6 S7 S8")).Count);

            // 下側に補った出し方を選んで出せる
            CardPlay lower = game.FindPlays(0, Cards("S6 S7 JK"))[1];
            game.Play(0, lower);
            Assert.AreEqual(CardRank.Five, game.FieldPlay.LowestRank);
        }

        private static readonly DaifugoGameResult CataclysmPreviousResult = new DaifugoGameResult(
            new[] { 0, 1, 2, 3 }
        );

        // 天変地異: 大貧民の手札が 10 以下の数字だけなら、カード交換の代わりに大貧民と大富豪の手札を全て入れ替える
        [Test]
        public void StartNextGame_Cataclysm_SwapsHandsOfDaihinminAndDaifugo()
        {
            // シード 2279 で配ると、大貧民（プレイヤー 3）の手札が 10 以下の数字だけになる
            DaifugoRuleSettings noCataclysm = DaifugoRuleSettings.Basic.With(
                deck: Deck.Create(jokerCount: 1),
                isEvenDealEnabled: false
            );
            DaifugoRuleSettings settings = noCataclysm.With(isCataclysmEnabled: true);
            DaifugoGame noCataclysmGame = DaifugoGame.StartNextGame(
                CataclysmPreviousResult,
                noCataclysm,
                new DefaultRandomSource(seed: 2279)
            );
            List<Card> dealtDaihinminHand = noCataclysmGame.GetHand(3).ToList();
            Assert.IsTrue(DaifugoRules.CausesCataclysm(dealtDaihinminHand, settings));

            DaifugoGame game = DaifugoGame.StartNextGame(
                CataclysmPreviousResult,
                settings,
                new DefaultRandomSource(seed: 2279)
            );

            Assert.IsTrue(game.IsCataclysm);
            Assert.AreEqual(DaifugoPhase.Playing, game.Phase);
            Assert.AreEqual(0, game.PendingExchanges.Count);
            Assert.AreEqual(3, game.CurrentPlayer);
            CollectionAssert.AreEquivalent(dealtDaihinminHand, game.GetHand(0));
            Assert.IsTrue(DaifugoRules.CausesCataclysm(game.GetHand(0), settings));
            // 入れ替えたカードは ExchangeRecords に入る（大貧民 → 大富豪、大富豪 → 大貧民）。富豪と貧民の交換はない
            Assert.AreEqual(2, game.ExchangeRecords.Count);
            Assert.AreEqual(3, game.ExchangeRecords[0].Giver);
            Assert.AreEqual(0, game.ExchangeRecords[0].Receiver);
            Assert.AreEqual(0, game.ExchangeRecords[1].Giver);
            CollectionAssert.AreEquivalent(game.ExchangeRecords[1].Cards, game.GetHand(3));
        }

        // 天変地異の数字を変えると、その数字で判定する（同じ配り方でも、数字を空にすると天変地異は起きない）
        [Test]
        public void StartNextGame_Cataclysm_UsesCataclysmRanks()
        {
            DaifugoGame game = DaifugoGame.StartNextGame(
                CataclysmPreviousResult,
                DaifugoRuleSettings.Basic.With(
                    isCataclysmEnabled: true,
                    cataclysmRanks: Array.Empty<CardRank>()
                ),
                new DefaultRandomSource(seed: 2279)
            );

            Assert.IsFalse(game.IsCataclysm);
            Assert.AreEqual(DaifugoPhase.Exchanging, game.Phase);
        }

        // 天変地異: 大貧民の手札に 11 以上のカードがあれば、いつもどおりカード交換をする
        [Test]
        public void StartNextGame_Cataclysm_ExchangesNormally_WhenDaihinminHasStrongCard()
        {
            DaifugoGame game = DaifugoGame.StartNextGame(
                CataclysmPreviousResult,
                DaifugoRuleSettings.Basic.With(isCataclysmEnabled: true),
                new DefaultRandomSource(seed: 1)
            );

            Assert.IsFalse(game.IsCataclysm);
            Assert.AreEqual(DaifugoPhase.Exchanging, game.Phase);
            Assert.AreEqual(2, game.PendingExchanges.Count);
        }

        // 最初の手番は、♦3 を持っているプレイヤー。誰も持っていなければ、一番弱いカードを持っているプレイヤー
        private static void AssertStartsFromStartCardOrWeakestHolder(DaifugoGame game)
        {
            List<Card> allCards = Enumerable
                .Range(0, game.PlayerCount)
                .SelectMany(player => game.GetHand(player))
                .ToList();
            allCards.Sort(Card.CompareByStrength);
            Card expected = allCards.Contains(DiamondThree) ? DiamondThree : allCards[0];
            CollectionAssert.Contains(game.GetHand(game.CurrentPlayer), expected);
        }

        // 配る枚数を決めた場合は、その枚数ずつ配り、残りは使わない
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void StartFirstGame_DealsHandCardCount(int seed)
        {
            DaifugoGame game = DaifugoGame.StartFirstGame(
                DaifugoRuleSettings.Default.With(handCardCount: 3),
                new DefaultRandomSource(seed)
            );

            for (int player = 0; player < PlayerCount; player++)
            {
                Assert.AreEqual(3, game.GetHand(player).Count);
            }

            AssertStartsFromStartCardOrWeakestHolder(game);
        }

        // 山札を指定した場合は、その山札を配る（手札の枚数を揃えない場合は全て。同じカードが複数あってもよい）
        [Test]
        public void StartFirstGame_DealsCustomDeck()
        {
            List<Card> deck = Deck.Create(jokerCount: 1)
                .Concat(Deck.Create(jokerCount: 1))
                .ToList();
            DaifugoGame game = DaifugoGame.StartFirstGame(
                DaifugoRuleSettings.Default.With(deck: deck, isEvenDealEnabled: false),
                new DefaultRandomSource(seed: 1)
            );

            CollectionAssert.AreEquivalent(
                deck,
                Enumerable.Range(0, PlayerCount).SelectMany(player => game.GetHand(player))
            );
            CollectionAssert.Contains(game.GetHand(game.CurrentPlayer), DiamondThree);
        }

        // 山札に♦3 がない場合は、一番弱いカード（強さが同じならスートの順）を持っているプレイヤーから始める
        [Test]
        public void StartFirstGame_StartsFromWeakestCardHolder_WhenNoDiamondThree()
        {
            List<Card> deck = Deck.Create(jokerCount: 0)
                .Where(card => card.Rank >= CardRank.Four && card.Rank <= CardRank.Six)
                .ToList();
            DaifugoGame game = DaifugoGame.StartFirstGame(
                DaifugoRuleSettings.Default.With(deck: deck),
                new DefaultRandomSource(seed: 1)
            );

            CollectionAssert.Contains(game.GetHand(game.CurrentPlayer), Card.Parse("S4"));
        }

        // ♦3 を複数のプレイヤーが持っている場合は、その中からランダムに決める（どちらから始まることもある）
        [Test]
        public void StartFirstGame_StartsFromOneOfHolders_WhenDuplicateDiamondThree()
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Default.With(
                playerCount: 2,
                deck: CardNotation.ParseCards("D3 D3 S4 S5")
            );
            var startPlayers = new HashSet<int>();

            for (int seed = 0; seed < 20; seed++)
            {
                DaifugoGame game = DaifugoGame.StartFirstGame(
                    settings,
                    new DefaultRandomSource(seed)
                );
                CollectionAssert.Contains(game.GetHand(game.CurrentPlayer), DiamondThree);
                if (
                    game.GetHand(0).Contains(DiamondThree) && game.GetHand(1).Contains(DiamondThree)
                )
                {
                    startPlayers.Add(game.CurrentPlayer);
                }
            }

            CollectionAssert.AreEquivalent(new[] { 0, 1 }, startPlayers);
        }

        // 2 ゲーム目以降に 1 ゲーム目と同じ決め方をする場合も、♦3 が配られなければ一番弱いカードを持っているプレイヤーから
        [TestCase(1)]
        [TestCase(2)]
        public void StartNextGame_StartsFromWeakestCardHolder_WhenNoDiamondThree(int seed)
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Basic.With(
                handCardCount: 2,
                nextGameStart: DaifugoNextGameStart.SameAsFirstGame,
                daifugoExchangeCardCount: 0,
                fugoExchangeCardCount: 0
            );

            DaifugoGame game = DaifugoGame.StartNextGame(
                new DaifugoGameResult(new[] { 0, 1, 2, 3 }),
                settings,
                new DefaultRandomSource(seed)
            );

            Assert.AreEqual(DaifugoPhase.Playing, game.Phase);
            AssertStartsFromStartCardOrWeakestHolder(game);
        }

        // プレイヤーに見せる設定では、山札があり得るカードと同じになる（伏せて抜いたカードは見えない）
        [Test]
        public void PlayerViewSettings_HidesRemovedCards()
        {
            List<Card> fullDeck = Deck.Create();
            List<Card> deck = fullDeck.Skip(10).ToList();
            DaifugoGame game = DaifugoGame.StartFirstGame(
                DaifugoRuleSettings.Default.With(deck: deck, possibleCards: fullDeck),
                new DefaultRandomSource(seed: 1)
            );

            DaifugoRuleSettings viewSettings = DaifugoPlayerView.Create(game, 0).Settings;

            CollectionAssert.AreEqual(deck, game.Settings.DeckCards);
            CollectionAssert.AreEquivalent(fullDeck, viewSettings.DeckCards);
            CollectionAssert.AreEquivalent(fullDeck, viewSettings.PossibleCards);
        }

        // Q ボンバーで指定する数字の数は、数字の種類の数（13）まで（同じカードが複数ある山札で Q を 14 枚出した場合）
        [Test]
        public void Play_QueenBomber_LimitsRankCountToRankKinds()
        {
            string queens = string.Join(" ", Enumerable.Repeat("SQ", 14));
            DaifugoGame game = CreateGameWithSettings(QueenBomber, 0, queens + " S3", "D4");

            DaifugoActionResult result = game.Play(0, Cards(queens));

            Assert.AreEqual(13, result.PendingChoice.Count);
        }

        // 状態を読むプロパティは読み取り専用で、キャストしても書き換えられない（ルールを通さずに状態を変えられない）
        [Test]
        public void StateLists_AreReadOnly()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[]
                {
                    CardNotation.ParseCards("S3 H4 H9"),
                    CardNotation.ParseCards("S5 D9"),
                    CardNotation.ParseCards("C6 D10"),
                },
                startPlayer: 0,
                DaifugoRuleSettings.Basic.With(isSuitLockEnabled: true, isPassLockoutEnabled: true)
            );
            game.Play(0, CardNotation.ParseCards("S3"));
            game.Play(1, CardNotation.ParseCards("S5"));
            game.Pass(2);

            // 中身がある状態で確かめる（♠縛り・プレイヤー 2 がパス）
            CollectionAssert.IsNotEmpty(game.LockedSuits);
            CollectionAssert.IsNotEmpty(game.PassedPlayers);
            ReadOnlyAssert.IsReadOnly(game.GetHand(0));
            ReadOnlyAssert.IsReadOnly(game.LockedSuits);
            ReadOnlyAssert.IsReadOnly(game.PassedPlayers);
            ReadOnlyAssert.IsReadOnly(game.FinishOrder);
            ReadOnlyAssert.IsReadOnly(game.PlayedCards);
            ReadOnlyAssert.IsReadOnly(game.ForbiddenFinishPlayers);
            ReadOnlyAssert.IsReadOnly(game.History);
            ReadOnlyAssert.IsReadOnly(game.History[0].Events);
            ReadOnlyAssert.IsReadOnly(game.History[0].Play.Cards);
        }

        // カード交換の状態も読み取り専用で、キャストしても書き換えられない
        [Test]
        public void ExchangeLists_AreReadOnly()
        {
            DaifugoGame game = DaifugoGame.StartNextGame(
                new DaifugoGameResult(new[] { 2, 0, 3, 1 }),
                DaifugoRuleSettings.Default,
                new DefaultRandomSource(seed: 1)
            );

            CollectionAssert.IsNotEmpty(game.PendingExchanges);
            ReadOnlyAssert.IsReadOnly(game.PendingExchanges);
            game.GiveExchangeCards(2, game.GetHand(2).Take(2).ToList());
            CollectionAssert.IsNotEmpty(game.ExchangeRecords);
            ReadOnlyAssert.IsReadOnly(game.ExchangeRecords);
            ReadOnlyAssert.IsReadOnly(game.ExchangeRecords[0].Cards);
        }

        // 読み取り専用で返した手札は、その後の操作も反映する（手札の写しではない）
        [Test]
        public void GetHand_ReflectsLaterPlays()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[] { CardNotation.ParseCards("S3 S4"), CardNotation.ParseCards("H5 H6") },
                startPlayer: 0,
                DaifugoRuleSettings.Basic
            );
            IReadOnlyList<Card> hand = game.GetHand(0);

            game.Play(0, CardNotation.ParseCards("S3"));

            CollectionAssert.AreEqual(CardNotation.ParseCards("S4"), hand);
        }

        private static readonly DaifugoRuleSettings EightCutCounters =
            DaifugoRuleSettings.Basic.With(
                isEightCutEnabled: true,
                isFourStopEnabled: true,
                isSevenCounterEnabled: true
            );

        // 4 止め: 8 切りの後、4 を持っているプレイヤーが出すかどうかを選ぶ。出すと、そのプレイヤーが場を流してそこから再開する
        [Test]
        public void CounterEightCut_FourStop_ClearsFieldAndLeadsFromCounterPlayer()
        {
            DaifugoGame game = CreateGameWithSettings(
                EightCutCounters,
                0,
                "S8 S3 SK",
                "D4 S4 SQ",
                "C5 C6"
            );

            DaifugoActionResult playResult = game.Play(0, Cards("S8"));

            Assert.IsTrue(playResult.Has(DaifugoActionEvent.EightCut));
            Assert.IsTrue(playResult.Has(DaifugoActionEvent.EightCutCounterChance));
            Assert.IsFalse(playResult.IsFieldCleared);
            DaifugoPendingChoice choice = playResult.PendingChoice;
            Assert.AreEqual(DaifugoChoiceKind.EightCutCounter, choice.Kind);
            Assert.AreEqual(1, choice.Player);
            Assert.AreEqual(2, choice.Count);
            Assert.AreEqual(1, playResult.NextPlayer);
            Assert.AreEqual(0, game.CurrentPlayer);
            Assert.AreEqual(1, game.GetEightCutCounters(1).Count);
            CollectionAssert.IsEmpty(game.GetEightCutCounters(2));
            Assert.Throws<InvalidOperationException>(() => game.Play(0, Cards("S3")));
            Assert.Throws<InvalidOperationException>(() => game.CounterEightCut(2, Cards("C5")));

            DaifugoActionResult result = game.CounterEightCut(1, Cards("S4 D4"));

            Assert.AreEqual(1, result.Player);
            Assert.AreSame(choice, result.ResolvedChoice);
            CollectionAssert.AreEqual(Cards("S4 D4"), result.ChosenCards);
            Assert.IsTrue(result.Has(DaifugoActionEvent.FourStop));
            Assert.IsTrue(result.IsFieldCleared);
            Assert.IsFalse(result.IsPass);
            Assert.AreEqual(1, result.NextPlayer);
            Assert.AreEqual(1, game.CurrentPlayer);
            Assert.IsNull(game.FieldPlay);
            Assert.IsNull(game.PendingChoice);
            CollectionAssert.AreEqual(Cards("SQ"), game.GetHand(1));
            CollectionAssert.AreEqual(Cards("S8 S4 D4"), game.PlayedCards);
        }

        // 7 カウンター: 出すと 8 切りが取り消され、場は流れず、8 を出したプレイヤーの次のプレイヤーから続ける
        [Test]
        public void CounterEightCut_SevenCounter_CancelsEightCut()
        {
            DaifugoGame game = CreateGameWithSettings(
                EightCutCounters,
                0,
                "S8 S3 SK",
                "S9 SQ",
                "D7 C6"
            );
            game.Play(0, Cards("S8"));
            Assert.AreEqual(2, game.PendingChoice.Player);

            DaifugoActionResult result = game.CounterEightCut(2, Cards("D7"));

            Assert.AreEqual(2, result.Player);
            Assert.IsTrue(result.Has(DaifugoActionEvent.SevenCounter));
            Assert.IsFalse(result.IsFieldCleared);
            Assert.AreEqual(1, result.NextPlayer);
            Assert.AreEqual(Cards("S8").Single(), game.FieldPlay.Cards.Single());
            Assert.AreEqual(0, game.FieldPlayer);
            CollectionAssert.AreEqual(Cards("C6"), game.GetHand(2));
            CollectionAssert.Contains(game.PlayedCards, Card.Parse("D7"));
        }

        // 7 カウンターで場が流れなくなったら、8 切りで起きなかったことにした縛りが起きる
        [Test]
        public void CounterEightCut_SevenCounter_StartsSuitLock()
        {
            DaifugoGame game = CreateGameWithSettings(
                EightCutCounters.With(isSuitLockEnabled: true),
                2,
                "S8 S3 SK",
                "D7 SQ",
                "S6 C9"
            );
            game.Play(2, Cards("S6"));
            DaifugoActionResult playResult = game.Play(0, Cards("S8"));
            Assert.IsFalse(playResult.Has(DaifugoActionEvent.SuitLockStarted));

            DaifugoActionResult result = game.CounterEightCut(1, Cards("D7"));

            CollectionAssert.AreEqual(
                new[] { DaifugoActionEvent.SevenCounter, DaifugoActionEvent.SuitLockStarted },
                result.Events
            );
            Assert.IsTrue(game.IsSuitLocked);
            Assert.AreEqual(1, result.NextPlayer);
        }

        private static readonly DaifugoRuleSettings TenReturnSettings =
            DaifugoRuleSettings.Basic.With(isEightCutEnabled: true, isTenReturnEnabled: true);

        // 10 返し: 8 切りの後、同じスートの 10 を出すと、そのプレイヤーが場を流してそこから再開する
        [Test]
        public void CounterEightCut_TenReturn_ClearsFieldAndLeadsFromCounterPlayer()
        {
            DaifugoGame game = CreateGameWithSettings(
                TenReturnSettings,
                0,
                "S8 S3 SK",
                "H10 SQ",
                "S10 C6",
                "C4 C5"
            );
            DaifugoActionResult playResult = game.Play(0, Cards("S8"));
            Assert.IsTrue(playResult.Has(DaifugoActionEvent.EightCutCounterChance));
            Assert.IsFalse(playResult.IsFieldCleared);
            Assert.AreEqual(2, game.PendingChoice.Player);
            CollectionAssert.IsEmpty(game.GetEightCutCounters(1));

            DaifugoActionResult result = game.CounterEightCut(2, Cards("S10"));

            Assert.AreEqual(2, result.Player);
            CollectionAssert.AreEqual(Cards("S10"), result.ChosenCards);
            Assert.IsTrue(result.Has(DaifugoActionEvent.TenReturn));
            Assert.IsTrue(result.IsFieldCleared);
            Assert.AreEqual(2, result.NextPlayer);
            Assert.AreEqual(2, game.CurrentPlayer);
            Assert.IsNull(game.FieldPlay);
            CollectionAssert.AreEqual(Cards("C6"), game.GetHand(2));
            CollectionAssert.AreEqual(Cards("S8 S10"), game.PlayedCards);
        }

        // 10 返しの 10 で手札がなくなったら上がり、場が流れた後はその次のプレイヤーから再開する
        [Test]
        public void CounterEightCut_TenReturn_FinishesCounterPlayer()
        {
            DaifugoGame game = CreateGameWithSettings(
                TenReturnSettings,
                0,
                "S8 S3 SK",
                "S10",
                "C5 C6"
            );
            game.Play(0, Cards("S8"));

            DaifugoActionResult result = game.CounterEightCut(1, Cards("S10"));

            CollectionAssert.AreEqual(new[] { 1 }, result.FinishedPlayers);
            Assert.IsTrue(result.IsFieldCleared);
            Assert.AreEqual(2, result.NextPlayer);
        }

        // 出さない場合は、次に返せるプレイヤー（手番の回る順）が選ぶ。誰も出さなければ、8 切りで場が流れる
        [Test]
        public void CounterEightCut_Pass_AsksNextCounterPlayerThenClearsField()
        {
            DaifugoGame game = CreateGameWithSettings(
                EightCutCounters,
                0,
                "S8 S3 SK",
                "D7 SQ",
                "C5 C6",
                "S4 H4 C9"
            );
            game.Play(0, Cards("S8"));
            Assert.AreEqual(1, game.PendingChoice.Player);

            DaifugoActionResult firstPass = game.CounterEightCut(1, Array.Empty<Card>());

            Assert.AreEqual(DaifugoChoiceKind.EightCutCounter, firstPass.ResolvedChoice.Kind);
            CollectionAssert.IsEmpty(firstPass.ChosenCards);
            Assert.IsFalse(firstPass.IsFieldCleared);
            Assert.AreEqual(3, firstPass.PendingChoice.Player);
            Assert.AreEqual(3, firstPass.NextPlayer);

            DaifugoActionResult secondPass = game.ResolveChoice(3, DaifugoChoiceAnswer.Pass());

            Assert.IsTrue(secondPass.IsFieldCleared);
            Assert.IsNull(secondPass.PendingChoice);
            Assert.AreEqual(0, secondPass.NextPlayer);
            Assert.IsNull(game.FieldPlay);
            CollectionAssert.AreEqual(Cards("D7 SQ"), game.GetHand(1));
        }

        // 返せるカードを誰も持っていない・ルールが無効・8 切りでない場合は、選ばずにそのまま進む
        [Test]
        public void Play_EightCut_DoesNotWait_WhenNobodyCanCounter()
        {
            DaifugoGame noCardsGame = CreateGameWithSettings(
                EightCutCounters,
                0,
                "S8 S3",
                "S4 H7",
                "C5 C6"
            );
            DaifugoActionResult noCardsResult = noCardsGame.Play(0, Cards("S8"));
            Assert.IsNull(noCardsResult.PendingChoice);
            Assert.IsFalse(noCardsResult.Has(DaifugoActionEvent.EightCutCounterChance));
            Assert.IsTrue(noCardsResult.IsFieldCleared);

            DaifugoGame disabledGame = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(isEightCutEnabled: true),
                0,
                "S8 S3",
                "S4 H4 D7",
                "C5 C6"
            );
            Assert.IsNull(disabledGame.Play(0, Cards("S8")).PendingChoice);

            DaifugoGame notEightCutGame = CreateGameWithSettings(
                EightCutCounters,
                0,
                "S9 S3",
                "S4 H4 D7",
                "C5 C6"
            );
            Assert.IsNull(notEightCutGame.Play(0, Cards("S9")).PendingChoice);
        }

        // 8 を出して手札がなくなった（上がった）場合は、返せない
        [Test]
        public void Play_EightCut_DoesNotWait_WhenEightCutPlayerFinished()
        {
            DaifugoGame game = CreateGameWithSettings(
                EightCutCounters,
                0,
                "S8",
                "S4 H4 D7",
                "C5 C6"
            );

            DaifugoActionResult result = game.Play(0, Cards("S8"));

            Assert.IsNull(result.PendingChoice);
            Assert.IsTrue(result.IsPlayerFinished);
            Assert.IsTrue(result.IsFieldCleared);
            Assert.AreEqual(1, result.NextPlayer);
        }

        // 4 止めで手札がなくなったら上がり、次のプレイヤーから再開する
        [Test]
        public void CounterEightCut_FinishesCounterPlayer_WhenHandBecomesEmpty()
        {
            DaifugoGame game = CreateGameWithSettings(
                EightCutCounters,
                0,
                "S8 S3 SK",
                "S4 H4",
                "C5 C6"
            );
            game.Play(0, Cards("S8"));

            DaifugoActionResult result = game.CounterEightCut(1, Cards("S4 H4"));

            Assert.IsTrue(result.IsPlayerFinished);
            CollectionAssert.AreEqual(new[] { 1 }, result.FinishedPlayers);
            Assert.IsTrue(result.IsFieldCleared);
            Assert.AreEqual(2, result.NextPlayer);
            CollectionAssert.AreEqual(new[] { 1 }, game.FinishOrder);
        }

        // 禁止上がりが有効な時、禁止のカード（ジョーカー）を含む 4 止めで出し切ると反則上がりになる
        [Test]
        public void CounterEightCut_ForbiddenFinish_WhenFinishingWithJoker()
        {
            DaifugoGame game = CreateGameWithSettings(
                EightCutCounters.With(isForbiddenFinishEnabled: true),
                0,
                "S8 S3 SK",
                "S4 JK",
                "C5 C6"
            );
            game.Play(0, Cards("S8"));

            DaifugoActionResult result = game.CounterEightCut(1, Cards("S4 JK"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.ForbiddenFinish));
            Assert.IsFalse(result.IsPlayerFinished);
            CollectionAssert.AreEqual(new[] { 1 }, game.ForbiddenFinishPlayers);
            Assert.AreEqual(2, result.NextPlayer);
        }

        // 返せないカード・持っていないカードでは出せない
        [Test]
        public void CounterEightCut_Throws_WhenInvalidCards()
        {
            DaifugoGame game = CreateGameWithSettings(
                EightCutCounters,
                0,
                "S8 S3 SK",
                "S4 H4 D7 SQ",
                "C5 C6"
            );
            game.Play(0, Cards("S8"));

            Assert.Throws<InvalidOperationException>(() => game.CounterEightCut(1, Cards("S4")));
            Assert.Throws<InvalidOperationException>(() => game.CounterEightCut(1, Cards("SQ")));
            Assert.Throws<InvalidOperationException>(() => game.CounterEightCut(1, Cards("S4 D4")));
            Assert.Throws<ArgumentNullException>(() => game.CounterEightCut(1, null));
            Assert.AreEqual(1, game.PendingChoice.Player);
        }

        // 7 渡しなど、出したプレイヤーが選ぶことが先で、その後に 4 止め・7 カウンターを選ぶ
        [Test]
        public void Play_EightCutCounter_ComesAfterSevenPass()
        {
            DaifugoGame game = CreateGameWithSettings(
                EightCutCounters.With(
                    isSevenPassEnabled: true,
                    eightCutRanks: new[] { CardRank.Seven }
                ),
                0,
                "S7 S3 SK",
                "S4 H4 SQ",
                "C5 C6"
            );

            DaifugoActionResult playResult = game.Play(0, Cards("S7"));
            Assert.AreEqual(DaifugoChoiceKind.GiveCards, playResult.PendingChoice.Kind);
            Assert.IsFalse(playResult.Has(DaifugoActionEvent.EightCutCounterChance));

            DaifugoActionResult giveResult = game.GiveCards(0, Cards("S3"));

            Assert.IsTrue(giveResult.Has(DaifugoActionEvent.EightCutCounterChance));
            Assert.AreEqual(DaifugoChoiceKind.EightCutCounter, giveResult.PendingChoice.Kind);
            Assert.AreEqual(1, giveResult.PendingChoice.Player);
        }

        // 選ぶのを待っている間も複製でき、それぞれ別に続けられる。選ぶことは、選ぶプレイヤーにだけ見える
        [Test]
        public void EightCutCounter_IsClonedAndVisibleOnlyToChooser()
        {
            DaifugoGame game = CreateGameWithSettings(
                EightCutCounters,
                0,
                "S8 S3 SK",
                "D4 S4 SQ",
                "D7 C6"
            );
            game.Play(0, Cards("S8"));
            DaifugoGame clone = game.Clone();

            clone.CounterEightCut(1, Array.Empty<Card>());

            Assert.AreEqual(2, clone.PendingChoice.Player);
            Assert.AreEqual(1, game.PendingChoice.Player);
            Assert.IsNotNull(DaifugoPlayerView.Create(game, 1).PendingChoice);
            Assert.IsNull(DaifugoPlayerView.Create(game, 2).PendingChoice);
            Assert.IsNull(DaifugoPlayerView.Create(game, 0).PendingChoice);
        }

        // リタイアすると、手札を残したまま抜けて次のプレイヤーに進み、ゲームが終わると最下位になる（パスとは別の操作）
        [Test]
        public void Retire_DropsPlayerToLastPlace()
        {
            DaifugoGame game = CreateGame(0, "S3 SK", "S5 S6", "D7 D9");

            DaifugoActionResult result = game.Retire(0);

            CollectionAssert.AreEqual(new[] { DaifugoActionEvent.PlayerRetired }, result.Events);
            Assert.IsFalse(result.IsPass);
            Assert.IsFalse(result.IsPlayerFinished);
            Assert.AreEqual("Player 0: Retire [PlayerRetired]", result.ToString());
            Assert.AreSame(result, game.History.Single());
            Assert.AreEqual(1, result.NextPlayer);
            Assert.AreEqual(1, game.CurrentPlayer);
            Assert.IsTrue(game.IsFinished(0));
            Assert.AreEqual(2, game.GetHand(0).Count);
            CollectionAssert.AreEqual(new[] { 0 }, game.RetiredPlayers);
            CollectionAssert.IsEmpty(game.FinishOrder);
            ReadOnlyAssert.IsReadOnly(game.RetiredPlayers);

            game.Play(1, Cards("S5"));
            game.Play(2, Cards("D7"));
            // リタイアしたプレイヤーは飛ばす
            Assert.AreEqual(1, game.CurrentPlayer);
            Assert.IsTrue(game.Pass(1).IsFieldCleared);
            DaifugoActionResult lastResult = game.Play(2, Cards("D9"));

            Assert.IsTrue(lastResult.IsGameOver);
            CollectionAssert.AreEqual(new[] { 2, 1, 0 }, game.FinishOrder);
        }

        // 他に返せるプレイヤーが残っていない時にリタイアすると、場が流れて、場に出したプレイヤーから再開する
        [TestCase(false)]
        [TestCase(true)]
        public void Retire_ClearsField_WhenLastResponder(bool isPassLockoutEnabled)
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(isPassLockoutEnabled: isPassLockoutEnabled),
                0,
                "S3 S4",
                "S5 S6",
                "S7 S8"
            );
            game.Play(0, Cards("S3"));
            game.Pass(1);

            DaifugoActionResult result = game.Retire(2);

            Assert.IsTrue(result.IsFieldCleared);
            Assert.IsNull(game.FieldPlay);
            Assert.AreEqual(0, game.CurrentPlayer);
        }

        // 返せるプレイヤーが残っていれば、場はそのまま続く
        [TestCase(false)]
        [TestCase(true)]
        public void Retire_KeepsField_WhenResponderRemains(bool isPassLockoutEnabled)
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(isPassLockoutEnabled: isPassLockoutEnabled),
                0,
                "S3 S4",
                "S5 S6",
                "S7 S8"
            );
            game.Play(0, Cards("S3"));

            Assert.IsFalse(game.Retire(1).IsFieldCleared);

            Assert.AreEqual(2, game.CurrentPlayer);
            Assert.IsTrue(game.Pass(2).IsFieldCleared);
            Assert.AreEqual(0, game.CurrentPlayer);
        }

        // リタイアして残りが 1 人になったら、ゲームが終わる
        [Test]
        public void Retire_EndsGame_WhenOnePlayerRemains()
        {
            DaifugoGame game = CreateGame(0, "S3 S4", "S5 S6");

            DaifugoActionResult result = game.Retire(0);

            Assert.IsTrue(result.IsGameOver);
            Assert.AreEqual(1, result.LastPlacePlayer);
            Assert.AreEqual(DaifugoGame.NoPlayer, result.NextPlayer);
            Assert.AreEqual(DaifugoPhase.Finished, game.Phase);
            CollectionAssert.AreEqual(new[] { 1, 0 }, game.GetResult().FinishOrder);
        }

        // 反則上がりとリタイアは、合わせて先に抜けたプレイヤーから最下位になる
        [TestCase(true, new[] { 3, 2, 1, 0 })]
        [TestCase(false, new[] { 3, 2, 0, 1 })]
        public void Retire_AndForbiddenFinish_FirstDroppedIsLowest(
            bool isRetireFirst,
            int[] expected
        )
        {
            DaifugoGame game = CreateGameWithSettings(
                ForbiddenFinishSettings,
                isRetireFirst ? 0 : 1,
                isRetireFirst ? "S3" : "S3 S4",
                "S2",
                "S5 S6",
                "D7"
            );
            if (isRetireFirst)
            {
                game.Retire(0);
                game.Play(1, Cards("S2"));
                game.Pass(2);
                game.Pass(3);
            }
            else
            {
                game.Play(1, Cards("S2"));
                game.Pass(2);
                game.Pass(3);
                game.Retire(0);
            }

            Assert.AreEqual(2, game.CurrentPlayer);
            game.Play(2, Cards("S5"));
            game.Play(3, Cards("D7"));

            CollectionAssert.AreEqual(expected, game.FinishOrder);
        }

        // リタイアは上がりに数えないので、都落ちのきっかけにならない。都落ちしたプレイヤーがいれば、それより下になる
        [Test]
        public void Retire_IsBelowFallenPlayer()
        {
            DaifugoGame game = DaifugoGame.FromHands(
                new[] { Cards("S3 S4"), Cards("S5 S6"), Cards("S7"), Cards("S8 S9") },
                1,
                DaifugoRuleSettings.Basic.With(isDaifugoFallEnabled: true),
                new DaifugoGameResult(new[] { 0, 1, 2, 3 })
            );

            Assert.AreEqual(DaifugoGame.NoPlayer, game.Retire(1).FallenPlayer);
            Assert.AreEqual(0, game.Play(2, Cards("S7")).FallenPlayer);

            CollectionAssert.AreEqual(new[] { 2, 3, 0, 1 }, game.FinishOrder);
        }

        // 7 渡し・10 捨て・Q ボンバーを選ぶ途中でリタイアすると、残りは選ばずに、出したカードの続き（次の手番）に進む
        [TestCase("S7")]
        [TestCase("ST")]
        [TestCase("SQ")]
        [TestCase("S7 S8 S9 ST")]
        public void Retire_SkipsPendingChoice(string playedCards)
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(
                    isSevenPassEnabled: true,
                    isTenDiscardEnabled: true,
                    isQueenBomberEnabled: true
                ),
                0,
                playedCards + " D3 D4 D5",
                "C3 C4",
                "C5 C6"
            );
            game.Play(0, Cards(playedCards));
            Assert.IsNotNull(game.PendingChoice);

            DaifugoActionResult result = game.Retire(0);

            Assert.IsNull(game.PendingChoice);
            Assert.IsNull(result.PendingChoice);
            Assert.AreEqual(3, game.GetHand(0).Count);
            Assert.AreEqual(1, game.CurrentPlayer);
            CollectionAssert.AreEqual(Cards(playedCards), game.FieldPlay.Cards);
            // 場に出したプレイヤーが抜けているので、全員がパスしたら次のプレイヤーから再開する
            game.Pass(1);
            Assert.IsTrue(game.Pass(2).IsFieldCleared);
            Assert.AreEqual(1, game.CurrentPlayer);
        }

        // 8 切りの 7 渡しでリタイアした場合は、場が流れて次のプレイヤーから再開する
        [Test]
        public void Retire_ClearsField_WhenPendingChoiceOfEightCut()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(
                    isSevenPassEnabled: true,
                    isEightCutEnabled: true,
                    eightCutRanks: new[] { CardRank.Seven }
                ),
                0,
                "S7 D3 D4",
                "C3 C4",
                "C5 C6"
            );
            game.Play(0, Cards("S7"));

            Assert.IsTrue(game.Retire(0).IsFieldCleared);

            Assert.AreEqual(1, game.CurrentPlayer);
        }

        // 4 止め・7 カウンターを選ぶ時にリタイアすると、出さずに抜けて、次に返せるプレイヤーが選ぶ
        [Test]
        public void Retire_PassesEightCutCounter()
        {
            DaifugoGame game = CreateGameWithSettings(
                EightCutCounters,
                0,
                "S8 S3 SK",
                "D4 S4 SQ",
                "D7 C6"
            );
            game.Play(0, Cards("S8"));

            DaifugoActionResult result = game.Retire(1);

            Assert.AreEqual(2, result.PendingChoice.Player);
            Assert.IsTrue(game.CounterEightCut(2, Array.Empty<Card>()).IsFieldCleared);
            Assert.AreEqual(0, game.CurrentPlayer);
        }

        // 手番でないプレイヤー・選ぶのを待っていないプレイヤー・抜けたプレイヤーは、リタイアできない
        [Test]
        public void Retire_Throws_WhenNotWaitedFor()
        {
            DaifugoGame game = CreateGameWithSettings(
                EightCutCounters,
                0,
                "S8 S3 SK",
                "D4 S4 SQ",
                "D7 C6"
            );
            Assert.Throws<InvalidOperationException>(() => game.Retire(1));

            game.Play(0, Cards("S8"));
            Assert.Throws<InvalidOperationException>(() => game.Retire(0));

            game.Retire(1);
            Assert.Throws<InvalidOperationException>(() => game.Retire(1));
        }

        // リタイアした状態も複製でき、複製のリタイアは元のゲームに影響しない
        [Test]
        public void Retire_IsCloned()
        {
            DaifugoGame game = CreateGame(0, "S3 S4", "S5 S6", "S7 S8");
            DaifugoGame clone = game.Clone();
            clone.Retire(0);
            CollectionAssert.IsEmpty(game.RetiredPlayers);

            game.Retire(0);
            Assert.AreEqual(FormatGameState(game), FormatGameState(game.Clone()));
            DaifugoGame retiredClone = game.Clone();
            retiredClone.Retire(1);

            CollectionAssert.AreEqual(new[] { 2, 1, 0 }, retiredClone.FinishOrder);
        }

        // CPU 役の 3 人にジョーカーを 2 枚ずつ固定で配る設定（プレイヤー 0 にはなし。交換でも渡せない）
        private static DaifugoRuleSettings CreateFixedJokerSettings(bool isReceiveFirst = false)
        {
            return DaifugoRuleSettings.Default.With(
                deck: Deck.Create(jokerCount: 6).AddCards(Card.Parse("S3"), 3),
                isExchangeReceiveFirstEnabled: isReceiveFirst,
                fixedDealCards: new[] { Cards(""), Cards("JK JK"), Cards("JK JK"), Cards("JK JK") },
                unexchangeableCards: Cards("JK")
            );
        }

        private static int CountJokers(DaifugoGame game, int player)
        {
            return game.GetHand(player).Count(card => card.IsJoker);
        }

        // 必ず配るカードは決まったプレイヤーに配られ、手札の枚数は全員同じ。残りのカードはランダムになる
        [Test]
        public void StartFirstGame_FixedDealCards_AreDealtToPlayers()
        {
            var firstHands = new HashSet<string>();
            for (int seed = 0; seed < 20; seed++)
            {
                DaifugoGame game = DaifugoGame.StartFirstGame(
                    CreateFixedJokerSettings(),
                    new DefaultRandomSource(seed)
                );

                CollectionAssert.AreEqual(
                    new[] { 0, 2, 2, 2 },
                    Enumerable.Range(0, 4).Select(player => CountJokers(game, player))
                );
                Assert.IsTrue(
                    Enumerable.Range(0, 4).All(player => game.GetHand(player).Count == 15)
                );
                firstHands.Add(CardNotation.Format(game.GetHand(0)));
            }

            Assert.Greater(firstHands.Count, 1);
        }

        // 配る枚数を決めた場合・割り切れずに配る場合も、必ず配るカードが配られる
        [TestCase(2, true)]
        [TestCase(0, false)]
        public void StartFirstGame_FixedDealCards_WorksWithOtherDeals(
            int handCardCount,
            bool isEvenDeal
        )
        {
            for (int seed = 0; seed < 20; seed++)
            {
                DaifugoGame game = DaifugoGame.StartFirstGame(
                    DaifugoRuleSettings.Default.With(
                        playerCount: 3,
                        handCardCount: handCardCount,
                        isEvenDealEnabled: isEvenDeal,
                        fixedDealCards: new[] { Cards(""), Cards("S3 H4") }
                    ),
                    new DefaultRandomSource(seed)
                );

                Assert.IsTrue(DaifugoRules.ContainsAll(game.GetHand(1), Cards("S3 H4")));
                Assert.AreEqual(
                    handCardCount == 0 ? 54 : 6,
                    Enumerable.Range(0, 3).Sum(player => game.GetHand(player).Count)
                );
            }
        }

        // 手札の枚数を揃えるために抜くカードに、必ず配るカードは含まれない
        [Test]
        public void StartFirstGame_FixedDealCards_AreNotRemovedByEvenDeal()
        {
            for (int seed = 0; seed < 20; seed++)
            {
                DaifugoGame game = DaifugoGame.StartFirstGame(
                    DaifugoRuleSettings.Default.With(
                        playerCount: 2,
                        deck: Cards("S3 H4 D5 C6 S7"),
                        fixedDealCards: new[] { Cards("S3 H4") }
                    ),
                    new DefaultRandomSource(seed)
                );

                CollectionAssert.AreEquivalent(Cards("S3 H4"), game.GetHand(0));
                Assert.AreEqual(2, game.GetHand(1).Count);
            }
        }

        // 交換で渡せないカードは、大富豪が誰でも移らない（強いカードから渡す側は、飛ばして次に強いカードを渡す）
        [Test]
        public void Exchange_UnexchangeableCards_StayInHand([Values] bool isReceiveFirst)
        {
            var cpu = new DaifugoCpuStrategy();
            for (int seed = 0; seed < 5; seed++)
            {
                DaifugoGame game = DaifugoGame.StartNextGame(
                    new DaifugoGameResult(new[] { 0, 1, 2, 3 }),
                    CreateFixedJokerSettings(isReceiveFirst),
                    new DefaultRandomSource(seed)
                );
                foreach (DaifugoExchangeRequest request in game.PendingExchanges.ToList())
                {
                    game.GiveExchangeCards(
                        request.Giver,
                        cpu.ChooseExchangeCards(
                            DaifugoPlayerView.Create(game, request.Giver),
                            request.CardCount
                        )
                    );
                }

                Assert.AreEqual(DaifugoPhase.Playing, game.Phase);
                Assert.AreEqual(6, game.ExchangeRecords.Sum(record => record.Cards.Count));
                Assert.IsTrue(
                    game.ExchangeRecords.All(record => record.Cards.All(card => !card.IsJoker))
                );
                CollectionAssert.AreEqual(
                    new[] { 0, 2, 2, 2 },
                    Enumerable.Range(0, 4).Select(player => CountJokers(game, player))
                );
            }
        }

        // 渡せないカードを選ぶと例外になり、状態は変わらない
        [Test]
        public void GiveExchangeCards_Throws_WhenUnexchangeable()
        {
            DaifugoGame game = DaifugoGame.StartNextGame(
                new DaifugoGameResult(new[] { 1, 0, 2, 3 }),
                CreateFixedJokerSettings(),
                new DefaultRandomSource(seed: 1)
            );

            Assert.Throws<InvalidOperationException>(() =>
                game.GiveExchangeCards(1, Cards("JK JK"))
            );
            Assert.AreEqual(DaifugoPhase.Exchanging, game.Phase);
        }

        // 渡せるカードが足りない場合は、渡せる枚数だけ交換する
        [Test]
        public void Exchange_UnexchangeableCards_LimitCount()
        {
            DaifugoGame game = DaifugoGame.StartNextGame(
                new DaifugoGameResult(new[] { 0, 1 }),
                DaifugoRuleSettings.Basic.With(
                    playerCount: 2,
                    deck: Cards("S3 H4 D5 JK JK C6"),
                    fixedDealCards: new[] { Cards("S3 H4 D5"), Cards("JK JK C6") },
                    unexchangeableCards: Cards("JK")
                ),
                new DefaultRandomSource(seed: 1)
            );

            Assert.AreEqual(1, game.FindPendingExchange(0).CardCount);
            game.GiveExchangeCards(0, Cards("S3"));
            CollectionAssert.AreEquivalent(Cards("S3 JK JK"), game.GetHand(1));
        }

        private static DaifugoGame CreateTwoFieldGame(int startPlayer, params string[] hands)
        {
            return CreateTwoFieldGame(DaifugoRuleSettings.Basic, startPlayer, hands);
        }

        private static DaifugoGame CreateTwoFieldGame(
            DaifugoRuleSettings settings,
            int startPlayer,
            params string[] hands
        )
        {
            return DaifugoGame.FromHands(
                hands.Select(hand => (IReadOnlyList<Card>)CardNotation.ParseCards(hand)).ToList(),
                startPlayer,
                settings.With(fieldCount: 2)
            );
        }

        // 場が 2 つ: 好きな場に出せて、場のカードは別々に残る。手番は 1 人ずつ回る
        [Test]
        public void TwoFields_PlaysAreIndependent()
        {
            DaifugoGame game = CreateTwoFieldGame(0, "S3 S4", "S5 S6", "H3 S8", "S9 S10");

            Assert.AreEqual(0, game.Play(0, Cards("S4")).Field);
            Assert.IsNull(game.FindPlay(1, Cards("H3")));
            Assert.AreEqual(1, game.Play(1, Cards("S6"), field: 1).Field);

            Assert.AreEqual(2, game.CurrentPlayer);
            CollectionAssert.AreEqual(Cards("S4"), game.Fields[0].Play.Cards);
            Assert.AreEqual(0, game.Fields[0].Player);
            CollectionAssert.AreEqual(Cards("S6"), game.Fields[1].Play.Cards);
            Assert.AreEqual(1, game.Fields[1].Player);
            Assert.AreEqual(1, game.GetLegalPlays(2, 0).Count);
            Assert.Throws<InvalidOperationException>(() => game.Play(2, Cards("H3"), field: 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => game.Play(2, Cards("S8"), field: 2));
        }

        // 場が 2 つ: 出したカードが次の自分の手番まで残っていたら、その場だけが流れる
        [Test]
        public void TwoFields_ClearsOnlyOwnersField_WhenTurnReturns()
        {
            DaifugoGame game = CreateTwoFieldGame(0, "S3 S4 H5", "S5 S6 H6", "S7 S8", "S9 S10");
            game.Play(0, Cards("S3"));
            game.Play(1, Cards("S5"), field: 1);
            game.Pass(2);

            DaifugoActionResult result = game.Pass(3);

            Assert.IsTrue(result.IsFieldCleared);
            CollectionAssert.AreEqual(new[] { 0 }, result.ClearedFields);
            Assert.AreEqual(DaifugoGame.NoField, result.Field);
            Assert.AreEqual(0, game.CurrentPlayer);
            Assert.IsTrue(game.Fields[0].IsEmpty);
            Assert.IsFalse(game.Fields[1].IsEmpty);

            result = game.Play(0, Cards("S4"));
            CollectionAssert.AreEqual(new[] { 1 }, result.ClearedFields);
            Assert.AreEqual(1, game.CurrentPlayer);
        }

        // 場が 2 つ: 誰かが重ねた場は、前に出したプレイヤーの手番になっても流れない
        [Test]
        public void TwoFields_DoesNotClear_WhenOverridden()
        {
            DaifugoGame game = CreateTwoFieldGame(0, "S3 S4", "S5 S6", "S7 S8", "S9 S10");
            game.Play(0, Cards("S3"));
            game.Play(1, Cards("S5"));
            game.Pass(2);

            Assert.IsFalse(game.Pass(3).IsFieldCleared);
            Assert.AreEqual(1, game.Fields[0].Player);
        }

        // 場が 2 つ: パスしたら出せない設定でも、パスした後の手番でまた出せる
        [Test]
        public void TwoFields_CanPlayAfterPass()
        {
            DaifugoGame game = CreateTwoFieldGame(
                DaifugoRuleSettings.Basic.With(isPassLockoutEnabled: true),
                0,
                "S3 S4",
                "S5 S6",
                "S7 S8",
                "S9 S10"
            );
            game.Play(0, Cards("S3"));
            game.Pass(1);
            game.Play(2, Cards("S7"));
            game.Pass(3);
            game.Pass(0);

            Assert.AreEqual(1, game.CurrentPlayer);
            Assert.AreEqual(0, game.PassedPlayers.Count);
        }

        // 場が 2 つ: パスできないのは、両方の場が空の時だけ
        [Test]
        public void TwoFields_CanPass_UnlessAllFieldsAreEmpty()
        {
            DaifugoGame game = CreateTwoFieldGame(0, "S3 S4", "S5 S6", "S7 S8");

            Assert.IsFalse(game.CanPass(0));
            game.Play(0, Cards("S3"), field: 1);
            Assert.IsTrue(game.CanPass(1));
        }

        // 場が 2 つでパス禁止: どちらかの場に出せる手があればパスできない
        [Test]
        public void TwoFields_ForcedPlay_ChecksAllFields()
        {
            DaifugoGame game = CreateTwoFieldGame(
                DaifugoRuleSettings.Basic.With(isForcedPlayEnabled: true),
                0,
                "S2 S4",
                "S5 H5",
                "S3 S6",
                "S3 H3"
            );
            game.Play(0, Cards("S2"));
            Assert.IsFalse(game.CanPass(1));
            game.Play(1, Cards("S5"), field: 1);
            Assert.IsFalse(game.CanPass(2));
            game.Play(2, Cards("S6"), field: 1);
            Assert.IsTrue(game.CanPass(3));
        }

        // 場が 2 つの 8 切り: 出した場だけが流れて続けて出せる。もう一方の場の自分のカードには重ねられず、その場も流れない
        [Test]
        public void TwoFields_EightCut_ClearsOnlyPlayedField()
        {
            DaifugoGame game = CreateTwoFieldGame(
                DaifugoRuleSettings.Basic.With(isEightCutEnabled: true),
                0,
                "S3 S8 S9 S10",
                "S4 S5",
                "S6 S7"
            );
            game.Play(0, Cards("S3"));
            game.Pass(1);
            game.Pass(2);
            game.Play(0, Cards("S9"));
            game.Play(1, Cards("S4"), field: 1);
            game.Play(2, Cards("S6"), field: 1);
            // 場 0 は一周したので流れ、場 0 に 8 を出す
            DaifugoActionResult result = game.Play(0, Cards("S8"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.EightCut));
            CollectionAssert.AreEqual(new[] { 0 }, result.ClearedFields);
            Assert.AreEqual(0, game.CurrentPlayer);
            Assert.AreEqual(2, game.Fields[1].Player);
        }

        // 場が 2 つ: 8 切りで続けて出す時、もう一方の場に残った自分のカードには重ねられない
        [Test]
        public void TwoFields_CannotOverrideOwnField()
        {
            DaifugoGame game = CreateTwoFieldGame(
                DaifugoRuleSettings.Basic.With(isEightCutEnabled: true),
                0,
                "S8 S9 S10",
                "S4 S5",
                "S6 S7"
            );
            game.Play(0, Cards("S9"));
            game.SetCurrentPlayer(0);
            game.Play(0, Cards("S8"), field: 1);

            Assert.AreEqual(0, game.CurrentPlayer);
            Assert.IsFalse(game.Fields[0].IsEmpty);
            Assert.AreEqual(0, game.GetLegalPlays(0, 0).Count);
            Assert.Throws<InvalidOperationException>(() => game.Play(0, Cards("S10")));
            Assert.AreEqual(1, game.GetLegalPlays(0, 1).Count);
        }

        // 場が 2 つ: 縛りと 11 バックは出した場だけ、革命は両方の場に効く
        [Test]
        public void TwoFields_LocksArePerField_RevolutionIsShared()
        {
            DaifugoGame game = CreateTwoFieldGame(
                DaifugoRuleSettings.Basic.With(
                    isSuitLockEnabled: true,
                    isElevenBackEnabled: true,
                    isRevolutionEnabled: true
                ),
                0,
                "S10 D3 D4",
                "SJ D5 D6",
                "S7 H7 D7 C7 D9",
                "H4 H5"
            );
            game.Play(0, Cards("S10"));
            DaifugoActionResult result = game.Play(1, Cards("SJ"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.SuitLockStarted));
            Assert.IsTrue(game.Fields[0].IsElevenBack);
            CollectionAssert.AreEqual(new[] { CardSuit.Spade }, game.Fields[0].LockedSuits);
            Assert.IsFalse(game.Fields[1].IsElevenBack);
            Assert.AreEqual(0, game.Fields[1].LockedSuits.Count);

            game.Play(2, Cards("S7 H7 D7 C7"), field: 1);
            Assert.IsFalse(game.GetPlayContext(0).IsStrengthReversed);
            Assert.IsTrue(game.GetPlayContext(1).IsStrengthReversed);
        }

        // 場が 2 つ: 上がったプレイヤーのカードが残った場は、そのプレイヤーの番を飛ばす時に流れる
        [Test]
        public void TwoFields_ClearsFinishedPlayersField_WhenSeatIsPassed()
        {
            DaifugoGame game = CreateTwoFieldGame(0, "S9", "S4 S5", "S6 S7", "H3 H4");
            game.Play(0, Cards("S9"));
            game.Pass(1);
            game.Pass(2);

            DaifugoActionResult result = game.Pass(3);

            CollectionAssert.AreEqual(new[] { 0 }, result.ClearedFields);
            Assert.AreEqual(1, game.CurrentPlayer);
            Assert.IsFalse(game.CanPass(1));
        }

        // 場が 2 つの 5 スキップ: 全員を飛ばすと自分の手番に戻り、出した場が流れる。同時に起きた縛りは起きなかったことにする
        [Test]
        public void TwoFields_FiveSkip_ClearsField_WhenAllSkipped()
        {
            DaifugoGame game = CreateTwoFieldGame(
                DaifugoRuleSettings.Basic.With(isFiveSkipEnabled: true, isSuitLockEnabled: true),
                0,
                "S3 H3 S9",
                "S5 H5 S6",
                "S7 H7"
            );
            game.Play(0, Cards("S3 H3"));

            DaifugoActionResult result = game.Play(1, Cards("S5 H5"));

            CollectionAssert.AreEqual(new[] { 2, 0 }, result.SkippedPlayers);
            CollectionAssert.AreEqual(new[] { 0 }, result.ClearedFields);
            Assert.IsFalse(result.Has(DaifugoActionEvent.SuitLockStarted));
            Assert.AreEqual(1, game.CurrentPlayer);
        }

        // 場が 2 つの 4 止め: 選ぶのを待っている間も 8 を出した場が分かり、4 止めをしたプレイヤーがその場を流す
        [Test]
        public void TwoFields_FourStop_ClearsPlayedField()
        {
            DaifugoGame game = CreateTwoFieldGame(
                DaifugoRuleSettings.Basic.With(isEightCutEnabled: true, isFourStopEnabled: true),
                0,
                "S3 S9",
                "S8 S10",
                "S4 H4 S6"
            );
            game.Play(0, Cards("S3"));
            game.Play(1, Cards("S8"), field: 1);

            Assert.AreEqual(1, game.PendingChoice.Field);
            Assert.AreEqual(1, DaifugoPlayerView.Create(game, 2).Field);
            DaifugoActionResult result = game.CounterEightCut(2, Cards("S4 H4"));

            Assert.AreEqual(1, result.Field);
            CollectionAssert.AreEqual(new[] { 1 }, result.ClearedFields);
            Assert.AreEqual(2, game.CurrentPlayer);
            Assert.AreEqual(0, game.Fields[0].Player);
        }

        // 場が 2 つ: リタイアしても手番が進み、残りのプレイヤーで続けられる
        [Test]
        public void TwoFields_Retire_AdvancesTurn()
        {
            DaifugoGame game = CreateTwoFieldGame(0, "S3 S4", "S5 S6", "S7 S8");
            game.Play(0, Cards("S3"));
            game.Play(1, Cards("S5"), field: 1);

            DaifugoActionResult result = game.Retire(2);

            CollectionAssert.AreEqual(new[] { 0 }, result.ClearedFields);
            Assert.AreEqual(0, game.CurrentPlayer);
        }

        // 場が 2 つ: CPU だけで最後まで進み、複製も同じ状態になる
        [Test]
        public void TwoFields_CpuGamesFinishAndCloneMatches()
        {
            const int gameCount = 5;
            const int maxActionCount = 1000;
            DaifugoRuleSettings settings = DaifugoRuleSettings.Default.With(
                fieldCount: 2,
                isNumberLockEnabled: true
            );
            var cpu = new DaifugoCpuStrategy();
            for (int seed = 0; seed < gameCount; seed++)
            {
                DaifugoGame game = DaifugoGame.StartFirstGame(
                    settings,
                    new DefaultRandomSource(seed)
                );
                for (
                    int count = 0;
                    count < maxActionCount && game.Phase == DaifugoPhase.Playing;
                    count++
                )
                {
                    int player = game.CurrentPlayer;
                    DaifugoMoveEvaluation move = cpu.ChooseMove(
                        DaifugoPlayerView.CreateForAllFields(game, player)
                    );
                    if (move.IsPass)
                    {
                        game.Pass(player);
                    }
                    else
                    {
                        game.Play(player, move.Play, move.Field);
                    }

                    Assert.AreEqual(FormatGameState(game), FormatGameState(game.Clone()));
                }

                Assert.AreEqual(DaifugoPhase.Finished, game.Phase);
                Assert.AreEqual(PlayerCount, game.FinishOrder.Distinct().Count());
            }
        }

        // 手札の回し渡しを有効にしたゲームを作る（渡すカードは固定のシードで決まる）
        private static DaifugoGame CreateRotationGame(
            DaifugoRuleSettings settings,
            params string[] hands
        )
        {
            return DaifugoGame.FromHands(
                hands.Select(hand => (IReadOnlyList<Card>)Cards(hand)).ToList(),
                0,
                settings.With(isHandRotationEnabled: true),
                random: new DefaultRandomSource(0)
            );
        }

        // 手札の回し渡し: 全員のパスで場が流れると、全員が 1 枚ずつ次のプレイヤーに渡す（1 枚なら、必ずそのカード）。枚数は変わらない
        [Test]
        public void HandRotation_PassesOneCardToNextPlayer_WhenFieldCleared()
        {
            DaifugoGame game = CreateRotationGame(DaifugoRuleSettings.Basic, "S3 S4", "S5", "S6");

            // 場が流れるまでは渡さない
            Assert.IsFalse(game.Play(0, Cards("S3")).Has(DaifugoActionEvent.HandsRotated));
            Assert.IsFalse(game.Pass(1).Has(DaifugoActionEvent.HandsRotated));
            CollectionAssert.AreEqual(Cards("S4"), game.GetHand(0));

            DaifugoActionResult result = game.Pass(2);

            Assert.IsTrue(result.Has(DaifugoActionEvent.HandsRotated));
            CollectionAssert.AreEqual(Cards("S6"), game.GetHand(0));
            CollectionAssert.AreEqual(Cards("S4"), game.GetHand(1));
            CollectionAssert.AreEqual(Cards("S5"), game.GetHand(2));
            CollectionAssert.AreEqual(
                new[] { "0>1:S4", "1>2:S5", "2>0:S6" },
                result.RotatedCards.Select(record =>
                    $"{record.Giver}>{record.Receiver}:{CardNotation.Format(record.Cards)}"
                )
            );
        }

        // 手札の回し渡し: 8 切りで場が流れた時も渡す
        [Test]
        public void HandRotation_OccursOnEightCut()
        {
            DaifugoGame game = CreateRotationGame(
                DaifugoRuleSettings.Basic.With(isEightCutEnabled: true),
                "S8 S4",
                "S5",
                "S6"
            );

            DaifugoActionResult result = game.Play(0, Cards("S8"));

            Assert.AreEqual(0, result.NextPlayer);
            CollectionAssert.AreEqual(Cards("S6"), game.GetHand(0));
        }

        // 手札の回し渡し: 上がったプレイヤーは飛ばして渡し、ゲームが終わった時は渡さない
        [Test]
        public void HandRotation_SkipsFinishedPlayers()
        {
            DaifugoGame game = CreateRotationGame(DaifugoRuleSettings.Basic, "S3", "S5", "S6");

            game.Play(0, Cards("S3"));
            game.Pass(1);
            game.Pass(2);

            CollectionAssert.IsEmpty(game.GetHand(0));
            CollectionAssert.AreEqual(Cards("S6"), game.GetHand(1));
            CollectionAssert.AreEqual(Cards("S5"), game.GetHand(2));
            DaifugoActionResult result = game.Play(1, Cards("S6"));
            Assert.IsTrue(result.IsGameOver);
            CollectionAssert.IsEmpty(result.RotatedCards);
        }

        // 手札の回し渡し: 7 渡しで選ぶのを待っている間は渡さず、選び終わって 8 切りで場が流れる時に渡す
        [Test]
        public void HandRotation_WaitsForPendingChoice()
        {
            DaifugoGame game = CreateRotationGame(
                DaifugoRuleSettings.Basic.With(
                    isSevenPassEnabled: true,
                    isEightCutEnabled: true,
                    eightCutRanks: new[] { CardRank.Seven }
                ),
                "S7 S4 S9",
                "S5",
                "D6"
            );

            Assert.IsFalse(game.Play(0, Cards("S7")).Has(DaifugoActionEvent.HandsRotated));
            CollectionAssert.AreEqual(Cards("S4 S9"), game.GetHand(0));

            DaifugoActionResult result = game.GiveCards(0, Cards("S4"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.HandsRotated));
            Assert.AreEqual(3, result.RotatedCards.Count);
            CollectionAssert.AreEqual(Cards("D6"), game.GetHand(0));
        }

        // 手札の回し渡し: 無効なら渡さず、有効で乱数がなければ始められない
        [Test]
        public void HandRotation_RequiresRandomOnlyWhenEnabled()
        {
            DaifugoGame game = CreateGame(0, "S3 S4", "S5", "S6");
            game.Play(0, Cards("S3"));
            game.Pass(1);
            DaifugoActionResult result = game.Pass(2);
            Assert.IsTrue(result.IsFieldCleared);
            Assert.IsFalse(result.Has(DaifugoActionEvent.HandsRotated));

            Assert.Throws<ArgumentNullException>(() =>
                DaifugoGame.FromHands(
                    new[] { Cards("S3"), Cards("S4") },
                    0,
                    DaifugoRuleSettings.Basic.With(isHandRotationEnabled: true)
                )
            );
        }

        // 手札の回し渡し: CPU だけで最後まで進み、カードが増えたり減ったりしない
        [Test]
        public void HandRotation_CpuGamesFinish()
        {
            const int gameCount = 5;
            const int maxActionCount = 2000;
            var cpu = new DaifugoCpuStrategy();
            for (int seed = 0; seed < gameCount; seed++)
            {
                DaifugoGame game = DaifugoGame.StartFirstGame(
                    DaifugoRuleSettings.Default.With(isHandRotationEnabled: true),
                    new DefaultRandomSource(seed)
                );
                List<Card> dealtCards = Enumerable
                    .Range(0, PlayerCount)
                    .SelectMany(game.GetHand)
                    .ToList();
                for (
                    int count = 0;
                    count < maxActionCount && game.Phase == DaifugoPhase.Playing;
                    count++
                )
                {
                    ApplyCpuAction(game, cpu);
                    CollectionAssert.AreEquivalent(
                        dealtCards,
                        Enumerable
                            .Range(0, PlayerCount)
                            .SelectMany(game.GetHand)
                            .Concat(game.PlayedCards)
                    );
                }

                Assert.AreEqual(DaifugoPhase.Finished, game.Phase);
            }
        }

        // A 回しを有効にしたゲームを作る（渡すカードは固定のシードで決まる）
        private static DaifugoGame CreateAceRotationGame(
            DaifugoRuleSettings settings,
            params string[] hands
        )
        {
            return DaifugoGame.FromHands(
                hands.Select(hand => (IReadOnlyList<Card>)Cards(hand)).ToList(),
                0,
                settings.With(isAceRotationEnabled: true),
                random: new DefaultRandomSource(0)
            );
        }

        // 渡したカードを "渡した人>受け取った人:カード" の形で並べる
        private static string[] FormatRotatedCards(DaifugoActionResult result)
        {
            return result
                .RotatedCards.Select(record =>
                    $"{record.Giver}>{record.Receiver}:{CardNotation.Format(record.Cards)}"
                )
                .ToArray();
        }

        // A 回し: A を出すと、全員が 1 枚ずつ次のプレイヤーに渡す（1 枚なら、必ずそのカード）。枚数は変わらない
        [Test]
        public void AceRotation_PassesOneCardToNextPlayer()
        {
            DaifugoGame game = CreateAceRotationGame(
                DaifugoRuleSettings.Basic,
                "SA S4",
                "S5 S6",
                "S7"
            );

            DaifugoActionResult result = game.Play(0, Cards("SA"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.AceRotation));
            Assert.IsFalse(result.Has(DaifugoActionEvent.HandsRotated));
            Assert.AreEqual(3, result.RotatedCards.Count);
            CollectionAssert.AreEqual(Cards("S7"), game.GetHand(0));
            Assert.AreEqual(2, game.GetHand(1).Count);
            CollectionAssert.Contains(game.GetHand(1), Cards("S4")[0]);
            Assert.AreEqual(1, game.GetHand(2).Count);
            Assert.AreEqual(1, result.NextPlayer);
        }

        // A 回し: 出した A の枚数だけ渡す（ジョーカーで補った A も数える）。手札がそれより少なければ全部渡す
        [Test]
        public void AceRotation_PassesAsManyCardsAsAces()
        {
            DaifugoGame game = CreateAceRotationGame(
                DaifugoRuleSettings.Basic,
                "SA JK S4 S5",
                "S6",
                "S8 S9"
            );

            DaifugoActionResult result = game.Play(0, Cards("SA JK"));

            CollectionAssert.AreEqual(
                new[] { "0>1:S4 S5", "1>2:S6", "2>0:S8 S9" },
                FormatRotatedCards(result).Select(text => SortCardsText(text))
            );
            CollectionAssert.AreEqual(Cards("S8 S9"), game.GetHand(0));
            CollectionAssert.AreEqual(Cards("S4 S5"), game.GetHand(1));
            CollectionAssert.AreEqual(Cards("S6"), game.GetHand(2));
        }

        // "0>1:S5 S4" のカード部分を弱い順に並べ直す（渡したカードはランダムに選んだ順に並ぶため）
        private static string SortCardsText(string text)
        {
            int separator = text.IndexOf(':');
            List<Card> cards = Cards(text.Substring(separator + 1)).ToList();
            cards.Sort(Card.CompareByStrength);
            return $"{text.Substring(0, separator)}:{CardNotation.Format(cards)}";
        }

        // A 回し: A で上がったプレイヤーは渡し合いに入らず、残りのプレイヤーで渡し合う。ゲームが終わる時は渡さない
        [Test]
        public void AceRotation_SkipsFinishedPlayer_AndNotAtGameOver()
        {
            DaifugoGame game = CreateAceRotationGame(DaifugoRuleSettings.Basic, "SA", "S5", "S6");

            DaifugoActionResult result = game.Play(0, Cards("SA"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.PlayerFinished));
            CollectionAssert.AreEqual(new[] { "1>2:S5", "2>1:S6" }, FormatRotatedCards(result));
            CollectionAssert.AreEqual(Cards("S6"), game.GetHand(1));
            CollectionAssert.AreEqual(Cards("S5"), game.GetHand(2));

            DaifugoGame lastGame = CreateAceRotationGame(DaifugoRuleSettings.Basic, "SA", "S5");
            DaifugoActionResult gameOver = lastGame.Play(0, Cards("SA"));
            Assert.IsTrue(gameOver.IsGameOver);
            Assert.IsFalse(gameOver.Has(DaifugoActionEvent.AceRotation));
            CollectionAssert.IsEmpty(gameOver.RotatedCards);
        }

        // A 回し: 渡す向きは手番の回る向きと同じ（9 リバース中は逆回り）
        [Test]
        public void AceRotation_FollowsTurnOrder()
        {
            DaifugoGame game = CreateAceRotationGame(
                DaifugoRuleSettings.Basic.With(isNineReverseEnabled: true),
                "S9 S3",
                "S4",
                "SA S5"
            );
            game.Play(0, Cards("S9"));

            DaifugoActionResult result = game.Play(2, Cards("SA"));

            CollectionAssert.AreEqual(
                new[] { "0>2:S3", "1>0:S4", "2>1:S5" },
                FormatRotatedCards(result)
            );
        }

        // A 回し: 8 切りと同時に起きた場合は、A 回しの後に場が流れる（手札の回し渡しもあれば、A 回しの分が先に並ぶ）
        // （A を 8 切りの数字にもして、A の 1 枚出しで両方を起こす）
        [Test]
        public void AceRotation_OccursBeforeHandRotation()
        {
            DaifugoGame game = CreateAceRotationGame(
                DaifugoRuleSettings.Basic.With(
                    isEightCutEnabled: true,
                    isHandRotationEnabled: true,
                    eightCutRanks: new[] { CardRank.Ace }
                ),
                "SA S3",
                "S4",
                "S5"
            );

            DaifugoActionResult result = game.Play(0, Cards("SA"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.AceRotation));
            Assert.IsTrue(result.Has(DaifugoActionEvent.HandsRotated));
            Assert.IsTrue(result.IsFieldCleared);
            CollectionAssert.AreEqual(
                new[] { "0>1:S3", "1>2:S4", "2>0:S5", "0>1:S5", "1>2:S3", "2>0:S4" },
                FormatRotatedCards(result)
            );
            CollectionAssert.AreEqual(Cards("S4"), game.GetHand(0));
        }

        // A 回し: 7 渡しで選ぶのを待っている間は渡さず、選び終わってから渡す
        [Test]
        public void AceRotation_WaitsForPendingChoice()
        {
            DaifugoGame game = CreateAceRotationGame(
                DaifugoRuleSettings.Basic.With(isSevenPassEnabled: true),
                "S7 S8 S9 S10 SJ SQ SK SA D4 D5",
                "S5",
                "S6"
            );

            DaifugoActionResult play = game.Play(0, Cards("S7 S8 S9 S10 SJ SQ SK SA"));
            Assert.IsFalse(play.Has(DaifugoActionEvent.AceRotation));
            Assert.IsNotNull(game.PendingChoice);

            DaifugoActionResult result = game.GiveCards(0, Cards("D4"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.AceRotation));
            Assert.AreEqual(3, result.RotatedCards.Count);
            CollectionAssert.AreEqual(Cards("S6"), game.GetHand(0));
            Assert.AreEqual(2, game.GetHand(1).Count);
            CollectionAssert.Contains(game.GetHand(1), Cards("D5")[0]);
        }

        // A 回し: 6 バリア中は起きない
        [Test]
        public void AceRotation_SuppressedBySixBarrier()
        {
            DaifugoGame game = CreateAceRotationGame(
                DaifugoRuleSettings.Basic.With(isSixBarrierEnabled: true),
                "S6 S3",
                "SA S4",
                "S5"
            );
            game.Play(0, Cards("S6"));

            DaifugoActionResult result = game.Play(1, Cards("SA"));

            Assert.IsFalse(result.Has(DaifugoActionEvent.AceRotation));
            CollectionAssert.IsEmpty(result.RotatedCards);
            CollectionAssert.AreEqual(Cards("S4"), game.GetHand(1));
        }

        // A 回し: 無効なら渡さず、有効で乱数がなければ始められない。数字を変えると、その数字で起きる
        [Test]
        public void AceRotation_RequiresRandomOnlyWhenEnabled_AndUsesRanks()
        {
            DaifugoGame game = CreateGame(0, "SA S4", "S5", "S6");
            Assert.IsFalse(game.Play(0, Cards("SA")).Has(DaifugoActionEvent.AceRotation));

            Assert.Throws<ArgumentNullException>(() =>
                DaifugoGame.FromHands(
                    new[] { Cards("SA"), Cards("S4") },
                    0,
                    DaifugoRuleSettings.Basic.With(isAceRotationEnabled: true)
                )
            );

            DaifugoRuleSettings kingRotation = DaifugoRuleSettings.Basic.With(
                aceRotationRanks: new[] { CardRank.King }
            );
            DaifugoGame aceGame = CreateAceRotationGame(kingRotation, "SA S3", "S4", "S5");
            Assert.IsFalse(aceGame.Play(0, Cards("SA")).Has(DaifugoActionEvent.AceRotation));
            DaifugoGame kingGame = CreateAceRotationGame(kingRotation, "SK S3", "S4", "S5");
            Assert.IsTrue(kingGame.Play(0, Cards("SK")).Has(DaifugoActionEvent.AceRotation));
        }

        // A 回し: CPU だけで最後まで進み、カードが増えたり減ったりしない
        [Test]
        public void AceRotation_CpuGamesFinish()
        {
            const int gameCount = 5;
            const int maxActionCount = 2000;
            var cpu = new DaifugoCpuStrategy();
            for (int seed = 0; seed < gameCount; seed++)
            {
                DaifugoGame game = DaifugoGame.StartFirstGame(
                    DaifugoRuleSettings.Default.With(
                        isAceRotationEnabled: true,
                        isHandRotationEnabled: true,
                        isSevenPassEnabled: true
                    ),
                    new DefaultRandomSource(seed)
                );
                List<Card> dealtCards = Enumerable
                    .Range(0, PlayerCount)
                    .SelectMany(game.GetHand)
                    .ToList();
                bool isRotated = false;
                for (
                    int count = 0;
                    count < maxActionCount && game.Phase == DaifugoPhase.Playing;
                    count++
                )
                {
                    ApplyCpuAction(game, cpu);
                    isRotated |= game.History[game.History.Count - 1]
                        .Has(DaifugoActionEvent.AceRotation);
                    CollectionAssert.AreEquivalent(
                        dealtCards,
                        Enumerable
                            .Range(0, PlayerCount)
                            .SelectMany(game.GetHand)
                            .Concat(game.PlayedCards)
                    );
                }

                Assert.AreEqual(DaifugoPhase.Finished, game.Phase);
                Assert.IsTrue(isRotated);
            }
        }

        // K 拾いを有効にしたゲームを作る（取るカードは固定のシードで決まる）
        private static DaifugoGame CreateKingPickupGame(
            DaifugoRuleSettings settings,
            params string[] hands
        )
        {
            return DaifugoGame.FromHands(
                hands.Select(hand => (IReadOnlyList<Card>)Cards(hand)).ToList(),
                0,
                settings.With(isKingPickupEnabled: true),
                random: new DefaultRandomSource(0)
            );
        }

        // K 拾い: A を出すと、出したプレイヤー以外が、次のプレイヤーから順に捨て札から 1 枚ずつ取る（今の場のカードは捨て札ではない）
        [Test]
        public void KingPickup_OtherPlayersPickFromDiscards()
        {
            DaifugoGame game = CreateKingPickupGame(
                DaifugoRuleSettings.Basic,
                "S3 SK S9",
                "S4 S8",
                "S5 S7 S6"
            );
            game.Play(0, Cards("S3"));
            game.Play(1, Cards("S4"));
            game.Play(2, Cards("S5"));
            game.Pass(0);
            game.Pass(1);
            // 場が流れて、捨て札は S3 S4 S5。この後に場に出す S7 は取らない
            game.Play(2, Cards("S7"));

            DaifugoActionResult result = game.Play(0, Cards("SK"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.KingPickup));
            Assert.AreEqual(3, result.PickedCards.Count);
            CollectionAssert.IsEmpty(result.PickedCards[0]);
            Assert.AreEqual(1, result.PickedCards[1].Count);
            Assert.AreEqual(1, result.PickedCards[2].Count);
            List<Card> picked = result.PickedCards.SelectMany(cards => cards).ToList();
            CollectionAssert.IsSubsetOf(picked, Cards("S3 S4 S5"));
            Assert.AreEqual(1, game.GetHand(0).Count);
            Assert.AreEqual(2, game.GetHand(1).Count);
            Assert.AreEqual(2, game.GetHand(2).Count);
            Assert.IsTrue(picked.All(card => !game.PlayedCards.Contains(card)));
            Assert.AreEqual(3, game.PlayedCards.Count);
        }

        // K 拾い: 取る枚数は出した K の枚数。捨て札がなくなったら、次のプレイヤーから順に取った所で終わる
        [Test]
        public void KingPickup_PicksAsManyAsKings_UntilDiscardsRunOut()
        {
            DaifugoGame game = CreateKingPickupGame(
                DaifugoRuleSettings.Basic,
                "S3 S9 SK HK D2",
                "S4 S8",
                "S5 S7"
            );
            game.Play(0, Cards("S3"));
            game.Play(1, Cards("S4"));
            game.Pass(2);
            game.Play(0, Cards("S9"));
            game.Pass(1);
            game.Pass(2);
            // 場が流れて、捨て札は S3 S4 S9 の 3 枚。プレイヤー 0 から

            DaifugoActionResult result = game.Play(0, Cards("SK HK"));

            // プレイヤー 1 が 2 枚取り、プレイヤー 2 は残りの 1 枚だけ取る
            Assert.AreEqual(2, result.PickedCards[1].Count);
            Assert.AreEqual(1, result.PickedCards[2].Count);
            CollectionAssert.AreEquivalent(
                Cards("S3 S4 S9"),
                result.PickedCards.SelectMany(cards => cards)
            );
            CollectionAssert.AreEquivalent(Cards("SK HK"), game.PlayedCards);
        }

        // K 拾い: K は捨て札から取らない（効果が何度も続かないように）。ジョーカーは取れる
        [Test]
        public void KingPickup_SkipsKings_ButTakesJokers()
        {
            DaifugoGame game = CreateKingPickupGame(
                DaifugoRuleSettings.Basic,
                "DK S9 SK",
                "JK S8 S6",
                "S5 S7"
            );
            game.Play(0, Cards("DK"));
            game.Play(1, Cards("JK"));
            game.Pass(2);
            game.Pass(0);
            // 場が流れて、捨て札は DK と JK だけ。プレイヤー 1 から
            game.Play(1, Cards("S8"));
            game.Pass(2);

            DaifugoActionResult result = game.Play(0, Cards("SK"));

            // 次のプレイヤー 1 が JK を取り、プレイヤー 2 は取れるカードが残っていない
            Assert.IsTrue(result.Has(DaifugoActionEvent.KingPickup));
            CollectionAssert.AreEqual(Cards("JK"), result.PickedCards[1]);
            CollectionAssert.IsEmpty(result.PickedCards[2]);
            CollectionAssert.AreEquivalent(Cards("DK S8 SK"), game.PlayedCards);
        }

        // K 拾い: 上がったプレイヤーは取らない。K で上がっても、残りのプレイヤーは取る。ゲームが終わる時は取らない
        [Test]
        public void KingPickup_SkipsFinishedPlayers_AndNotAtGameOver()
        {
            DaifugoGame game = CreateKingPickupGame(
                DaifugoRuleSettings.Basic,
                "S3 S9 SK",
                "S4 S8",
                "S5 S7 S6"
            );
            game.Play(0, Cards("S3"));
            game.Play(1, Cards("S4"));
            game.Play(2, Cards("S5"));
            game.Play(0, Cards("S9"));
            game.Pass(1);
            game.Pass(2);

            DaifugoActionResult result = game.Play(0, Cards("SK"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.PlayerFinished));
            Assert.IsTrue(result.Has(DaifugoActionEvent.KingPickup));
            CollectionAssert.IsEmpty(result.PickedCards[0]);
            Assert.AreEqual(1, result.PickedCards[1].Count);
            Assert.AreEqual(1, result.PickedCards[2].Count);

            DaifugoGame lastGame = CreateKingPickupGame(
                DaifugoRuleSettings.Basic,
                "S3 S9 SK",
                "S4 S8"
            );
            lastGame.Play(0, Cards("S3"));
            lastGame.Play(1, Cards("S4"));
            lastGame.Play(0, Cards("S9"));
            lastGame.Pass(1);
            DaifugoActionResult gameOver = lastGame.Play(0, Cards("SK"));
            Assert.IsTrue(gameOver.IsGameOver);
            Assert.IsFalse(gameOver.Has(DaifugoActionEvent.KingPickup));
            CollectionAssert.IsEmpty(gameOver.PickedCards);
        }

        // K 拾い: 他のプレイヤーが取ったカードは、DaifugoPlayerView の履歴では見えない
        [Test]
        public void KingPickup_HidesOthersPickedCardsInView()
        {
            DaifugoGame game = CreateKingPickupGame(
                DaifugoRuleSettings.Basic,
                "S3 S9 SK D2",
                "S4 S8",
                "S5 S7 S6"
            );
            game.Play(0, Cards("S3"));
            game.Play(1, Cards("S4"));
            game.Play(2, Cards("S5"));
            game.Play(0, Cards("S9"));
            game.Pass(1);
            game.Pass(2);
            game.Play(0, Cards("SK"));

            IReadOnlyList<DaifugoActionResult> history = DaifugoPlayerView.Create(game, 1).History;
            DaifugoActionResult viewed = history[history.Count - 1];

            Assert.AreEqual(1, viewed.PickedCards[1].Count);
            CollectionAssert.IsEmpty(viewed.PickedCards[2]);
            Assert.AreEqual(1, game.History[game.History.Count - 1].PickedCards[2].Count);
        }

        // K 拾い: 6 バリア中は起きず、無効なら起きない。有効で乱数がなければ始められない
        [Test]
        public void KingPickup_SuppressedBySixBarrier_AndRequiresRandom()
        {
            DaifugoGame game = CreateKingPickupGame(
                DaifugoRuleSettings.Basic.With(isSixBarrierEnabled: true),
                "S6 S3",
                "SK S4",
                "S5"
            );
            game.Play(0, Cards("S6"));
            Assert.IsFalse(game.Play(1, Cards("SK")).Has(DaifugoActionEvent.KingPickup));

            DaifugoGame disabled = CreateGame(0, "S3 S9", "SK S4", "S5");
            disabled.Play(0, Cards("S3"));
            Assert.IsFalse(disabled.Play(1, Cards("SK")).Has(DaifugoActionEvent.KingPickup));

            Assert.Throws<ArgumentNullException>(() =>
                DaifugoGame.FromHands(
                    new[] { Cards("SK"), Cards("S4") },
                    0,
                    DaifugoRuleSettings.Basic.With(isKingPickupEnabled: true)
                )
            );
        }

        // K 拾い: 場のカード（DaifugoField.Cards）は場が流れるまで溜まり、流れると空になる。複製にも写る
        [Test]
        public void KingPickup_FieldCardsAreTrackedUntilCleared()
        {
            DaifugoGame game = CreateGame(0, "S3 S9", "S4 S8", "S5 S7");
            game.Play(0, Cards("S3"));
            game.Play(1, Cards("S4"));

            CollectionAssert.AreEqual(Cards("S3 S4"), game.Fields[0].Cards);
            CollectionAssert.AreEqual(Cards("S3 S4"), game.Clone().Fields[0].Cards);

            game.Pass(2);
            game.Pass(0);
            CollectionAssert.IsEmpty(game.Fields[0].Cards);
        }

        // K 拾い: CPU だけで最後まで進み（A とジョーカーを取らないので終わる）、カードが増えたり減ったりしない
        [Test]
        public void KingPickup_CpuGamesFinish()
        {
            const int gameCount = 5;
            const int maxActionCount = 3000;
            var cpu = new DaifugoCpuStrategy();
            int pickedGameCount = 0;
            for (int seed = 0; seed < gameCount; seed++)
            {
                DaifugoGame game = DaifugoGame.StartFirstGame(
                    DaifugoRuleSettings.Default.With(
                        isKingPickupEnabled: true,
                        isAceRotationEnabled: true,
                        isTenDiscardEnabled: true,
                        isFourStopEnabled: true
                    ),
                    new DefaultRandomSource(seed)
                );
                List<Card> dealtCards = Enumerable
                    .Range(0, PlayerCount)
                    .SelectMany(game.GetHand)
                    .ToList();
                for (
                    int count = 0;
                    count < maxActionCount && game.Phase == DaifugoPhase.Playing;
                    count++
                )
                {
                    ApplyCpuAction(game, cpu);
                    CollectionAssert.AreEquivalent(
                        dealtCards,
                        Enumerable
                            .Range(0, PlayerCount)
                            .SelectMany(game.GetHand)
                            .Concat(game.PlayedCards)
                    );
                }

                Assert.AreEqual(DaifugoPhase.Finished, game.Phase);
                pickedGameCount += game.History.Any(result =>
                    result.Has(DaifugoActionEvent.KingPickup)
                )
                    ? 1
                    : 0;
            }

            Assert.Greater(pickedGameCount, 0);
        }

        // 勝手に革命を有効にしたゲームを作る
        private static DaifugoGame CreateRandomRevolutionGame(
            int stepPercent,
            DaifugoRuleSettings settings,
            params string[] hands
        )
        {
            return DaifugoGame.FromHands(
                hands.Select(hand => (IReadOnlyList<Card>)Cards(hand)).ToList(),
                0,
                settings.With(randomRevolutionStepPercent: stepPercent),
                random: new DefaultRandomSource(0)
            );
        }

        // 勝手に革命: 最初は 0% で、出す・パスのたびに確率が上がり、100% を超えない。複製しても写る
        [Test]
        public void RandomRevolution_RaisesPercentEveryTurn()
        {
            // 確率が 100% になる前に起きないように、いつも一番大きい数を返す乱数を使う
            DaifugoGame game = DaifugoGame.FromHands(
                new[] { Cards("S3 S7"), Cards("S4 S8"), Cards("S5 S9") },
                0,
                DaifugoRuleSettings.Basic.With(randomRevolutionStepPercent: 40),
                random: new MaxRandomSource()
            );
            Assert.AreEqual(0, game.RandomRevolutionPercent);

            game.Play(0, Cards("S3"));
            Assert.AreEqual(40, game.RandomRevolutionPercent);
            game.Pass(1);
            Assert.AreEqual(80, game.RandomRevolutionPercent);
            Assert.AreEqual(80, game.Clone().RandomRevolutionPercent);
            game.Play(2, Cards("S5"));
            Assert.AreEqual(100, game.RandomRevolutionPercent);
            Assert.IsFalse(game.IsRevolution);
        }

        // いつも一番大きい数を返す乱数
        private sealed class MaxRandomSource : IRandomSource
        {
            public int Next(int exclusiveMax)
            {
                return exclusiveMax - 1;
            }
        }

        // 勝手に革命: 革命のルールがなくても、出したカードに関係なく強さが逆になり、起きたら確率が 0% に戻る。パスでは起きない
        [Test]
        public void RandomRevolution_ReversesStrengthAndResetsPercent()
        {
            DaifugoGame game = CreateRandomRevolutionGame(
                100,
                DaifugoRuleSettings.Basic,
                "S5 S9",
                "S6 S7",
                "S4 S8"
            );

            // 最初は 0% なので起きず、次は 100% なので必ず起きる
            Assert.IsFalse(game.Play(0, Cards("S5")).Has(DaifugoActionEvent.RandomRevolution));
            DaifugoActionResult result = game.Play(1, Cards("S6"));
            Assert.IsTrue(result.Has(DaifugoActionEvent.RandomRevolution));
            Assert.IsFalse(result.Has(DaifugoActionEvent.RevolutionToggled));
            Assert.IsTrue(game.IsRevolution);
            Assert.AreEqual(0, game.RandomRevolutionPercent);

            // 出した後から強さが逆になるので、次は 6 より弱い 4 だけが出せる
            CollectionAssert.AreEqual(
                new[] { "S4" },
                game.GetLegalPlays(2).Select(play => CardNotation.Format(play.Cards))
            );

            Assert.IsFalse(game.Play(2, Cards("S4")).Has(DaifugoActionEvent.RandomRevolution));
            Assert.AreEqual(100, game.RandomRevolutionPercent);
            Assert.IsFalse(game.Pass(0).Has(DaifugoActionEvent.RandomRevolution));
            Assert.IsTrue(game.IsRevolution);
        }

        // 勝手に革命: 革命になる手を出した時に起きると、両方が起きて、出す前の強さに戻る
        [Test]
        public void RandomRevolution_CancelsRevolutionOfSamePlay()
        {
            DaifugoGame game = CreateRandomRevolutionGame(
                100,
                DaifugoRuleSettings.Basic.With(isRevolutionEnabled: true),
                "S3 S4 H4 D4 C4 S6",
                "S5 S7"
            );

            // 1 手目は 0% なので起きず、次に出す時は必ず起きる
            game.Play(0, Cards("S3"));
            game.Pass(1);
            DaifugoActionResult result = game.Play(0, Cards("S4 H4 D4 C4"));

            CollectionAssert.IsSubsetOf(
                new[] { DaifugoActionEvent.RevolutionToggled, DaifugoActionEvent.RandomRevolution },
                result.Events
            );
            Assert.IsFalse(game.IsRevolution);
        }

        // 勝手に革命: 無効（0%）なら起きず、有効で乱数がなければ始められない
        [Test]
        public void RandomRevolution_RequiresRandomOnlyWhenEnabled()
        {
            DaifugoGame game = CreateGame(0, "S3 S4", "S5", "S6");
            Assert.IsFalse(game.Play(0, Cards("S3")).Has(DaifugoActionEvent.RandomRevolution));
            Assert.IsFalse(game.IsRevolution);

            Assert.Throws<ArgumentNullException>(() =>
                DaifugoGame.FromHands(
                    new[] { Cards("S3"), Cards("S4") },
                    0,
                    DaifugoRuleSettings.Basic.With(randomRevolutionStepPercent: 20)
                )
            );
        }

        // 勝手に革命: CPU だけで最後まで進み、途中で勝手に革命が起きる
        [Test]
        public void RandomRevolution_CpuGamesFinish()
        {
            const int gameCount = 20;
            const int maxActionCount = 2000;
            var cpu = new DaifugoCpuStrategy();
            int revolutionCount = 0;
            for (int seed = 0; seed < gameCount; seed++)
            {
                DaifugoGame game = DaifugoGame.StartFirstGame(
                    DaifugoRuleSettings.Default.With(randomRevolutionStepPercent: 2),
                    new DefaultRandomSource(seed)
                );
                for (
                    int count = 0;
                    count < maxActionCount && game.Phase == DaifugoPhase.Playing;
                    count++
                )
                {
                    ApplyCpuAction(game, cpu);
                }

                Assert.AreEqual(DaifugoPhase.Finished, game.Phase);
                revolutionCount += game.History.Count(result =>
                    result.Has(DaifugoActionEvent.RandomRevolution)
                );
            }

            Assert.Greater(revolutionCount, 0);
        }

        private static DaifugoGame CreateParityGame(
            DaifugoRuleSettings settings,
            params string[] hands
        )
        {
            return DaifugoGame.FromHands(
                hands.Select(Cards).ToArray(),
                0,
                settings.With(isParityFieldEnabled: true)
            );
        }

        // 偶奇場: 最初は奇数の場で、場が流れるたびに入れ替わる。出せる手があれば、場が空の時はパスできない
        [Test]
        public void ParityField_Alternates_WhenFieldCleared()
        {
            DaifugoGame game = CreateParityGame(
                DaifugoRuleSettings.Basic.With(isEightCutEnabled: true),
                "S3 S4 S8 S9",
                "S5 S6",
                "H6 H10"
            );

            Assert.AreEqual(DaifugoParity.Odd, game.FieldParity);
            Assert.IsFalse(game.CanPass(0));
            Assert.IsNull(game.FindPlay(0, Cards("S4")));
            game.Play(0, Cards("S3"));
            Assert.IsNull(game.FindPlay(1, Cards("S6")));
            game.Pass(1);
            Assert.IsTrue(game.Pass(2).IsFieldCleared);

            Assert.AreEqual(DaifugoParity.Even, game.FieldParity);
            Assert.AreEqual(DaifugoParity.Even, DaifugoPlayerView.Create(game, 0).FieldParity);
            Assert.IsNull(game.FindPlay(0, Cards("S9")));

            // 8 切りで流れた時も入れ替わる
            game.Play(0, Cards("S8"));
            Assert.AreEqual(DaifugoParity.Odd, game.FieldParity);
        }

        // 偶奇場: 場が空の時に出せる手がなければパスでき、次のプレイヤーが代わりに出す
        [TestCase(true)]
        [TestCase(false)]
        public void ParityField_PassesLead_WhenLeaderHasNoLegalPlay(bool isPassLockoutEnabled)
        {
            DaifugoGame game = CreateParityGame(
                DaifugoRuleSettings.Basic.With(isPassLockoutEnabled: isPassLockoutEnabled),
                "S4 S6",
                "S5 S9",
                "S7 SJ"
            );

            Assert.IsTrue(game.CanPass(0));
            DaifugoActionResult result = game.Pass(0);
            Assert.IsFalse(result.IsFieldCleared);
            Assert.AreEqual(1, result.NextPlayer);
            Assert.IsFalse(game.CanPass(1));

            game.Play(1, Cards("S5"));
            result = game.Play(2, Cards("S7"));

            // パスしたら出せないルールでは、代わりに出してもらったプレイヤーにも、場が流れるまで手番が回らない
            Assert.AreEqual(isPassLockoutEnabled ? 1 : 0, result.NextPlayer);
        }

        // 偶奇場: 全員が出せなければ、場が流れた扱いで入れ替わり、最初に出せなかったプレイヤーから再開する
        [TestCase(true)]
        [TestCase(false)]
        public void ParityField_Flips_WhenNobodyCanLead(bool isPassLockoutEnabled)
        {
            DaifugoGame game = CreateParityGame(
                DaifugoRuleSettings.Basic.With(isPassLockoutEnabled: isPassLockoutEnabled),
                "S4 S6",
                "S8 S10",
                "SQ S2"
            );

            game.Pass(0);
            game.Pass(1);
            DaifugoActionResult result = game.Pass(2);

            Assert.IsTrue(result.IsFieldCleared);
            Assert.AreEqual(0, result.NextPlayer);
            Assert.AreEqual(DaifugoParity.Even, game.FieldParity);
            CollectionAssert.IsEmpty(game.PassedPlayers);
            Assert.IsNotNull(game.FindPlay(0, Cards("S4")));
        }

        // 偶奇場: 場が空の時に、パスしていない最後のプレイヤーがリタイアしても、残りの全員が出せなければ入れ替わる
        [Test]
        public void ParityField_Flips_WhenLastCandidateRetires()
        {
            DaifugoGame game = CreateParityGame(
                DaifugoRuleSettings.Basic,
                "S4 S6",
                "S8 S10",
                "S3 S5"
            );
            game.Pass(0);
            game.Pass(1);

            DaifugoActionResult result = game.Retire(2);

            Assert.AreEqual(0, result.NextPlayer);
            Assert.AreEqual(DaifugoParity.Even, game.FieldParity);
        }

        // 偶奇場: 複製したゲームを進めても、元のゲームの場は変わらない。ゲームが終わると null になる
        [Test]
        public void ParityField_IsCopiedByClone_AndClearedAtGameOver()
        {
            DaifugoGame game = CreateParityGame(DaifugoRuleSettings.Basic, "S4 S3", "S6");
            game.Play(0, Cards("S3"));
            DaifugoGame clone = game.Clone();
            clone.Pass(1);

            Assert.AreEqual(DaifugoParity.Odd, game.FieldParity);
            Assert.AreEqual(DaifugoParity.Even, clone.FieldParity);
            Assert.IsTrue(clone.Play(0, Cards("S4")).IsGameOver);
            Assert.IsNull(clone.FieldParity);
        }

        // 偶奇場: CPU だけで、他の特殊ルールと組み合わせても最後まで進む
        [TestCase(true)]
        [TestCase(false)]
        public void ParityField_CpuGamesFinish(bool isPassLockoutEnabled)
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Default.With(
                isParityFieldEnabled: true,
                isPassLockoutEnabled: isPassLockoutEnabled,
                isStepNumberLockEnabled: true,
                isFiveSkipEnabled: true,
                isSevenPassEnabled: true,
                isHandRotationEnabled: true
            );
            const int maxActionCount = 2000;
            for (int seed = 0; seed < 20; seed++)
            {
                var random = new DefaultRandomSource(seed);
                DaifugoGame game = DaifugoGame.StartFirstGame(settings, random);
                var strategy = new DaifugoCpuStrategy();
                int actionCount = 0;
                while (game.Phase == DaifugoPhase.Playing && actionCount < maxActionCount)
                {
                    actionCount++;
                    if (game.PendingChoice != null)
                    {
                        int chooser = game.PendingChoice.Player;
                        game.ResolveChoice(
                            chooser,
                            strategy.ChoosePendingChoice(DaifugoPlayerView.Create(game, chooser))
                        );
                        continue;
                    }

                    int player = game.CurrentPlayer;
                    CardPlay play = strategy.ChoosePlay(DaifugoPlayerView.Create(game, player));
                    if (play == null)
                    {
                        game.Pass(player);
                    }
                    else
                    {
                        game.Play(player, play);
                    }
                }

                Assert.AreEqual(DaifugoPhase.Finished, game.Phase, $"seed={seed}");
            }
        }

        private static readonly DaifugoRuleSettings FourBlast = DaifugoRuleSettings.Basic.With(
            isFourBlastEnabled: true
        );

        // 4 爆破: 4 を出して全員がパスして場が流れると、出したプレイヤーが次に出す前に、捨てるカードを選ぶ
        [Test]
        public void FourBlast_FieldClearedByPasses_DiscardsChosenCards()
        {
            DaifugoGame game = CreateGameWithSettings(FourBlast, 0, "S4 S5 S6", "H3 H5", "D3 D6");
            DaifugoActionResult playResult = game.Play(0, Cards("S4"));
            Assert.IsFalse(playResult.Has(DaifugoActionEvent.FourBlast));
            game.Pass(1);

            DaifugoActionResult passResult = game.Pass(2);

            Assert.IsTrue(passResult.IsFieldCleared);
            Assert.IsTrue(passResult.Has(DaifugoActionEvent.FourBlast));
            Assert.AreEqual(DaifugoChoiceKind.BlastCards, passResult.PendingChoice.Kind);
            Assert.AreEqual(0, passResult.PendingChoice.Player);
            Assert.AreEqual(1, passResult.PendingChoice.Count);
            Assert.AreEqual(0, passResult.NextPlayer);
            Assert.Throws<InvalidOperationException>(() => game.Play(0, Cards("S5")));

            DaifugoActionResult result = game.BlastCards(0, Cards("S5"));

            Assert.IsNull(result.PendingChoice);
            Assert.AreEqual(DaifugoChoiceKind.BlastCards, result.ResolvedChoice.Kind);
            CollectionAssert.AreEqual(Cards("S6"), game.GetHand(0));
            CollectionAssert.Contains(game.PlayedCards, Card.Parse("S5"));
            Assert.AreEqual(0, result.NextPlayer);
            Assert.AreEqual(0, game.CurrentPlayer);
        }

        // 4 爆破: 4 が返されて、別の手で場が流れた時は起きない
        [Test]
        public void FourBlast_NotTriggered_WhenFourIsBeaten()
        {
            DaifugoGame game = CreateGameWithSettings(FourBlast, 0, "S4 S6", "H3 H5", "D3 D6");
            game.Play(0, Cards("S4"));
            game.Play(1, Cards("H5"));
            game.Pass(2);

            DaifugoActionResult result = game.Pass(0);

            Assert.IsTrue(result.IsFieldCleared);
            Assert.IsFalse(result.Has(DaifugoActionEvent.FourBlast));
            Assert.IsNull(game.PendingChoice);
            Assert.AreEqual(1, game.CurrentPlayer);
        }

        // 4 爆破: 捨てる枚数は、場を取った手の中の 4 の枚数
        [Test]
        public void FourBlast_CountIsNumberOfFours()
        {
            DaifugoGame game = CreateGameWithSettings(
                FourBlast,
                0,
                "S4 H4 S5 S6 S7",
                "H3 H5",
                "D3 D6"
            );
            game.Play(0, Cards("S4 H4"));
            game.Pass(1);

            DaifugoActionResult result = game.Pass(2);

            Assert.AreEqual(2, result.PendingChoice.Count);
        }

        // 4 爆破: 8 切りなど、出してすぐ場が流れた時も起きる（4 を 8 切りの数字にした 4 切り）
        [Test]
        public void FourBlast_TriggeredByEightCut()
        {
            DaifugoGame game = CreateGameWithSettings(
                FourBlast.With(isEightCutEnabled: true, eightCutRanks: new[] { CardRank.Four }),
                0,
                "S4 H3 H9",
                "H5 H6",
                "D3 D6"
            );

            DaifugoActionResult result = game.Play(0, Cards("S4"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.EightCut));
            Assert.IsTrue(result.IsFieldCleared);
            Assert.IsTrue(result.Has(DaifugoActionEvent.FourBlast));
            Assert.AreEqual(0, result.PendingChoice.Player);
            Assert.AreEqual(1, result.PendingChoice.Count);
        }

        // 4 爆破: 4 止めで場が流れた時は、4 止めをしたプレイヤーが捨てる
        [Test]
        public void FourBlast_TriggeredByFourStop()
        {
            DaifugoGame game = CreateGameWithSettings(
                FourBlast.With(isEightCutEnabled: true, isFourStopEnabled: true),
                0,
                "S3 S9",
                "S8 S10",
                "S4 H4 S6 S7 S9"
            );
            game.Play(0, Cards("S3"));
            game.Play(1, Cards("S8"));

            DaifugoActionResult result = game.CounterEightCut(2, Cards("S4 H4"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.FourStop));
            Assert.IsTrue(result.Has(DaifugoActionEvent.FourBlast));
            Assert.AreEqual(2, result.PendingChoice.Player);
            Assert.AreEqual(2, result.PendingChoice.Count);
        }

        // 4 爆破: 4 を出して上がったプレイヤーは捨てない
        [Test]
        public void FourBlast_NotTriggered_WhenPlayerFinished()
        {
            DaifugoGame game = CreateGameWithSettings(FourBlast, 0, "S4", "H3 H5", "D3 D6");
            game.Play(0, Cards("S4"));
            game.Pass(1);

            DaifugoActionResult result = game.Pass(2);

            Assert.IsTrue(result.IsFieldCleared);
            Assert.IsFalse(result.Has(DaifugoActionEvent.FourBlast));
            Assert.IsNull(game.PendingChoice);
        }

        // 4 爆破: 捨てる枚数は手札の枚数まで。全て捨てたら上がり、次のプレイヤーが出す
        [Test]
        public void FourBlast_FinishesPlayer_WhenAllCardsDiscarded()
        {
            DaifugoGame game = CreateGameWithSettings(FourBlast, 0, "S4 H4 S5", "H3 H5", "D3 D6");
            game.Play(0, Cards("S4 H4"));
            game.Pass(1);
            DaifugoActionResult passResult = game.Pass(2);
            Assert.AreEqual(1, passResult.PendingChoice.Count);

            DaifugoActionResult result = game.BlastCards(0, Cards("S5"));

            Assert.IsTrue(result.IsPlayerFinished);
            CollectionAssert.AreEqual(new[] { 0 }, game.FinishOrder);
            Assert.AreEqual(1, result.NextPlayer);
            Assert.AreEqual(1, game.CurrentPlayer);
        }

        // 4 爆破: 6 バリア中に出した 4 では起きない（数字は FourBlastRanks で変えられる）
        [Test]
        public void FourBlast_NotTriggered_WhenSixBarrier()
        {
            DaifugoGame game = CreateGameWithSettings(
                FourBlast.With(isSixBarrierEnabled: true, fourBlastRanks: new[] { CardRank.Seven }),
                0,
                "S6 S3",
                "S7 S5",
                "D3 D4"
            );
            game.Play(0, Cards("S6"));
            game.Play(1, Cards("S7"));
            game.Pass(2);

            DaifugoActionResult result = game.Pass(0);

            Assert.IsTrue(result.IsFieldCleared);
            Assert.IsFalse(result.Has(DaifugoActionEvent.FourBlast));
            Assert.IsNull(game.PendingChoice);
        }

        // 4 爆破: 捨てるのを待っている間にリタイアしたら、捨てずに次のプレイヤーが出す
        [Test]
        public void FourBlast_Retire_PassesLeadToNextPlayer()
        {
            DaifugoGame game = CreateGameWithSettings(FourBlast, 0, "S4 S5 S6", "H3 H5", "D3 D6");
            game.Play(0, Cards("S4"));
            game.Pass(1);
            game.Pass(2);

            DaifugoActionResult result = game.Retire(0);

            Assert.IsNull(game.PendingChoice);
            Assert.AreEqual(1, game.CurrentPlayer);
            Assert.AreEqual(1, result.NextPlayer);
            CollectionAssert.AreEqual(Cards("S5 S6"), game.GetHand(0));
        }

        // 4 爆破: 捨てるのを待っている状態も複製される
        [Test]
        public void FourBlast_Clone_KeepsPendingChoice()
        {
            DaifugoGame game = CreateGameWithSettings(FourBlast, 0, "S4 S5 S6", "H3 H5", "D3 D6");
            game.Play(0, Cards("S4"));
            game.Pass(1);
            game.Pass(2);

            DaifugoGame clone = game.Clone();
            clone.BlastCards(0, Cards("S6"));

            Assert.AreEqual(DaifugoChoiceKind.BlastCards, game.PendingChoice.Kind);
            CollectionAssert.AreEqual(Cards("S5"), clone.GetHand(0));
            CollectionAssert.AreEqual(Cards("S5 S6"), game.GetHand(0));
        }

        // 4 爆破: 場が 2 つの時も、場を取ったプレイヤーに手番が戻って場が流れた時に起きる
        [Test]
        public void TwoFields_FourBlast_TriggeredWhenTurnReturns()
        {
            DaifugoGame game = CreateTwoFieldGame(FourBlast, 0, "S4 S5 S6", "H3 H5", "D3 D6");
            game.Play(0, Cards("S4"));
            game.Pass(1);

            DaifugoActionResult result = game.Pass(2);

            CollectionAssert.AreEqual(new[] { 0 }, result.ClearedFields);
            Assert.IsTrue(result.Has(DaifugoActionEvent.FourBlast));
            Assert.AreEqual(0, result.PendingChoice.Player);
            Assert.AreEqual(0, result.PendingChoice.Field);
        }

        private static readonly DaifugoRuleSettings ColorLock = DaifugoRuleSettings.Basic.With(
            isColorLockEnabled: true
        );

        // 色縛り: 続けて同じ色が出ると縛りになり、場が流れるまでその色しか出せない
        [Test]
        public void Play_ColorLock_RestrictsColorsUntilFieldCleared()
        {
            DaifugoGame game = CreateGameWithSettings(
                ColorLock,
                0,
                "S3 H9",
                "C4 D5",
                "H6 SQ",
                "CK DA"
            );
            DaifugoActionResult firstResult = game.Play(0, Cards("S3"));

            Assert.IsFalse(firstResult.Has(DaifugoActionEvent.ColorLockStarted));
            Assert.IsFalse(game.IsColorLocked);

            DaifugoActionResult result = game.Play(1, Cards("C4"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.ColorLockStarted));
            Assert.IsFalse(result.Has(DaifugoActionEvent.SuitLockStarted));
            CollectionAssert.AreEqual(new[] { CardColor.Black }, game.LockedColors);
            Assert.IsNull(game.FindPlay(2, Cards("H6")));
            Assert.IsNotNull(game.FindPlay(2, Cards("SQ")));
            CollectionAssert.AreEqual(
                new[] { CardColor.Black },
                DaifugoPlayerView.Create(game, 2).LockedColors
            );

            game.Play(2, Cards("SQ"));
            Assert.IsNull(game.FindPlay(3, Cards("DA")));
            Assert.IsNotNull(game.FindPlay(3, Cards("CK")));

            game.Pass(3);
            game.Pass(0);
            Assert.IsTrue(game.Pass(1).IsFieldCleared);
            Assert.IsFalse(game.IsColorLocked);
            CollectionAssert.IsEmpty(game.LockedColors);
        }

        // 色縛り: 2 枚以上の手は、色の組み合わせが同じ時に縛りになる（黒赤に黒赤）
        [Test]
        public void Play_ColorLock_LocksColorCombination()
        {
            DaifugoGame game = CreateGameWithSettings(
                ColorLock,
                0,
                "S3 H3 S9",
                "C4 D4 S10",
                "S6 C6 H7 D7 S8 H8"
            );
            game.Play(0, Cards("S3 H3"));

            DaifugoActionResult result = game.Play(1, Cards("C4 D4"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.ColorLockStarted));
            CollectionAssert.AreEqual(new[] { CardColor.Black, CardColor.Red }, game.LockedColors);
            Assert.IsNull(game.FindPlay(2, Cards("S6 C6")));
            Assert.IsNull(game.FindPlay(2, Cards("H7 D7")));
            Assert.IsNotNull(game.FindPlay(2, Cards("S8 H8")));
        }

        // 色縛りが無効な場合は、同じ色が続いても縛りにならない
        [Test]
        public void Play_SameColors_DoesNotLock_WhenDisabled()
        {
            DaifugoGame game = CreateGame(0, "S3 H9", "C4 D5", "H6 SQ", "CK D8");
            game.Play(0, Cards("S3"));

            DaifugoActionResult result = game.Play(1, Cards("C4"));

            Assert.IsFalse(result.Has(DaifugoActionEvent.ColorLockStarted));
            Assert.IsFalse(game.IsColorLocked);
            Assert.IsNotNull(game.FindPlay(2, Cards("H6")));
        }

        // 縛りと色縛りの両方が有効な場合、同じスートが続いた時はスートの縛りだけになる
        // 色縛りの後に同じスートが続くと、スートの縛りになる
        [Test]
        public void Play_ColorLock_WithSuitLock()
        {
            DaifugoGame game = CreateGameWithSettings(
                ColorLock.With(isSuitLockEnabled: true),
                0,
                "S3 S9",
                "C4 S10",
                "C5 SJ",
                "S6 H8"
            );
            game.Play(0, Cards("S3"));

            DaifugoActionResult colorResult = game.Play(1, Cards("C4"));

            Assert.IsTrue(colorResult.Has(DaifugoActionEvent.ColorLockStarted));
            Assert.IsFalse(game.IsSuitLocked);

            DaifugoActionResult suitResult = game.Play(2, Cards("C5"));

            Assert.IsTrue(suitResult.Has(DaifugoActionEvent.SuitLockStarted));
            Assert.IsFalse(suitResult.Has(DaifugoActionEvent.ColorLockStarted));
            CollectionAssert.AreEqual(new[] { CardSuit.Club }, game.LockedSuits);
            Assert.IsNull(game.FindPlay(3, Cards("S6")));

            DaifugoGame sameSuitGame = CreateGameWithSettings(
                ColorLock.With(isSuitLockEnabled: true),
                0,
                "S3 S9",
                "S4 S10",
                "C5 H6"
            );
            sameSuitGame.Play(0, Cards("S3"));

            DaifugoActionResult sameSuitResult = sameSuitGame.Play(1, Cards("S4"));

            Assert.IsTrue(sameSuitResult.Has(DaifugoActionEvent.SuitLockStarted));
            Assert.IsFalse(sameSuitResult.Has(DaifugoActionEvent.ColorLockStarted));
            Assert.IsFalse(sameSuitGame.IsColorLocked);
        }

        // Q 解き: 色縛り中に Q を出すと、出した後は色縛りもなくなる
        [Test]
        public void Play_QueenUnlock_ReleasesColorLock()
        {
            DaifugoGame game = CreateGameWithSettings(
                ColorLock.With(isQueenUnlockEnabled: true),
                0,
                "S5 SQ S3",
                "C7 HK",
                "D4 D6"
            );
            game.Play(0, Cards("S5"));
            Assert.IsTrue(game.Play(1, Cards("C7")).Has(DaifugoActionEvent.ColorLockStarted));
            game.Pass(2);

            DaifugoActionResult result = game.Play(0, Cards("SQ"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.QueenUnlock));
            Assert.IsFalse(game.IsColorLocked);
            Assert.IsNotNull(game.FindPlay(1, Cards("HK")));
        }

        // 色縛り: 縛りになった手で場が流れる場合（8 切り）は、縛りにならない
        [Test]
        public void Play_EightCut_CancelsColorLock()
        {
            DaifugoGame game = CreateGameWithSettings(
                ColorLock.With(isEightCutEnabled: true),
                0,
                "S3 S9",
                "C8 S10",
                "H6 SQ",
                "CK D8"
            );
            game.Play(0, Cards("S3"));

            DaifugoActionResult result = game.Play(1, Cards("C8"));

            Assert.IsFalse(result.Has(DaifugoActionEvent.ColorLockStarted));
            Assert.IsFalse(game.IsColorLocked);
        }

        private static readonly DaifugoRuleSettings JokerClaim = DaifugoRuleSettings.Basic.With(
            isJokerClaimEnabled: true
        );

        // ジョーカー請求: 4 を出すと、次のプレイヤーは持っているジョーカーを出したプレイヤーに渡す
        [Test]
        public void Play_JokerClaim_NextPlayerGivesJoker()
        {
            DaifugoGame game = CreateGameWithSettings(JokerClaim, 0, "S4 S9", "JK H5 H6", "D7 D8");

            DaifugoActionResult result = game.Play(0, Cards("S4"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.JokerClaim));
            Assert.AreEqual(1, result.JokerClaimRecord.Giver);
            Assert.AreEqual(0, result.JokerClaimRecord.Receiver);
            CollectionAssert.AreEqual(Cards("JK"), result.JokerClaimRecord.Cards);
            CollectionAssert.AreEquivalent(Cards("S9 JK"), game.GetHand(0));
            CollectionAssert.AreEquivalent(Cards("H5 H6"), game.GetHand(1));
            Assert.AreEqual(1, game.CurrentPlayer);
        }

        // ジョーカー請求: 次のプレイヤーがジョーカーを持っていなければ、何も渡さない（起きたことは分かる）
        // 次の次のプレイヤーが持っていても、渡さない
        [Test]
        public void Play_JokerClaim_NothingGiven_WhenNextPlayerHasNoJoker()
        {
            DaifugoGame game = CreateGameWithSettings(JokerClaim, 0, "S4 S9", "H5 H6", "JK D8");

            DaifugoActionResult result = game.Play(0, Cards("S4"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.JokerClaim));
            Assert.AreEqual(1, result.JokerClaimRecord.Giver);
            CollectionAssert.IsEmpty(result.JokerClaimRecord.Cards);
            CollectionAssert.AreEquivalent(Cards("S9"), game.GetHand(0));
            CollectionAssert.AreEquivalent(Cards("JK D8"), game.GetHand(2));
        }

        // ジョーカー請求: 請求するのは 4 の枚数まで（ジョーカーで補った 4 も数える）
        [Test]
        public void Play_JokerClaim_ClaimsAsManyAsFours()
        {
            DaifugoGame single = CreateGameWithSettings(
                JokerClaim,
                0,
                "S4 S9",
                "JK JK H5",
                "D7 D8"
            );
            DaifugoGame pair = CreateGameWithSettings(
                JokerClaim,
                0,
                "S4 H4 S9",
                "JK JK H5",
                "D7 D8"
            );

            single.Play(0, Cards("S4"));
            pair.Play(0, Cards("S4 H4"));

            CollectionAssert.AreEquivalent(Cards("JK H5"), single.GetHand(1));
            CollectionAssert.AreEquivalent(Cards("H5"), pair.GetHand(1));
            CollectionAssert.AreEquivalent(Cards("S9 JK JK"), pair.GetHand(0));
        }

        // ジョーカー請求: 次のプレイヤーは、上がったプレイヤーを飛ばして決める
        [Test]
        public void Play_JokerClaim_SkipsFinishedPlayers()
        {
            DaifugoGame game = CreateGameWithSettings(JokerClaim, 1, "S4 S9", "H3", "JK D5 D6");
            game.Play(1, Cards("H3"));
            game.Pass(2);

            DaifugoActionResult result = game.Play(0, Cards("S4"));

            Assert.AreEqual(2, result.JokerClaimRecord.Giver);
            CollectionAssert.AreEqual(Cards("JK"), result.JokerClaimRecord.Cards);
            CollectionAssert.AreEquivalent(Cards("D5 D6"), game.GetHand(2));
        }

        // ジョーカー請求: ジョーカーを渡して手札がなくなったプレイヤーは上がる（9 もらいで渡した相手と同じ）
        [Test]
        public void Play_JokerClaim_GiverFinishes_WhenHandBecomesEmpty()
        {
            DaifugoGame game = CreateGameWithSettings(JokerClaim, 0, "S4 S9", "JK", "D7 D8");

            DaifugoActionResult result = game.Play(0, Cards("S4"));

            CollectionAssert.IsEmpty(game.GetHand(1));
            Assert.IsTrue(game.IsFinished(1));
            CollectionAssert.AreEqual(new[] { 1 }, game.FinishOrder);
            CollectionAssert.AreEqual(new[] { 1 }, result.FinishedPlayers);
            Assert.IsFalse(result.IsPlayerFinished);
            Assert.AreEqual(2, game.CurrentPlayer);
        }

        // ジョーカー請求: ジョーカーを渡して上がり、残りが 1 人になったらゲームが終わる
        [Test]
        public void Play_JokerClaim_GameEnds_WhenGiverFinishesAndOnePlayerLeft()
        {
            DaifugoGame game = CreateGameWithSettings(JokerClaim, 0, "S4 S9", "JK");

            DaifugoActionResult result = game.Play(0, Cards("S4"));

            Assert.IsTrue(result.Has(DaifugoActionEvent.GameOver));
            Assert.AreEqual(DaifugoPhase.Finished, game.Phase);
            CollectionAssert.AreEqual(new[] { 1, 0 }, game.FinishOrder);
        }

        // ジョーカー請求: 4 で上がった場合は起きない
        [Test]
        public void Play_JokerClaim_NotWhenFinished()
        {
            DaifugoGame game = CreateGameWithSettings(JokerClaim, 0, "S4", "JK H5", "D7 D8");

            DaifugoActionResult result = game.Play(0, Cards("S4"));

            Assert.IsFalse(result.Has(DaifugoActionEvent.JokerClaim));
            Assert.IsNull(result.JokerClaimRecord);
            CollectionAssert.AreEquivalent(Cards("JK H5"), game.GetHand(1));
        }

        // ジョーカー請求は、ルールが無効な時・6 バリア中は起きない。数字は変えられる（JokerClaimRanks）
        [Test]
        public void Play_JokerClaim_DisabledOrSixBarrierOrOtherRanks()
        {
            DaifugoGame disabledGame = CreateGameWithSettings(
                JokerClaim.With(isJokerClaimEnabled: false),
                0,
                "S4 S9",
                "JK H5",
                "D7 D8"
            );
            DaifugoGame barrierGame = CreateGameWithSettings(
                JokerClaim.With(
                    isSixBarrierEnabled: true,
                    jokerClaimRanks: new[] { CardRank.King }
                ),
                0,
                "S3 SK S9",
                "H6 JK H5",
                "D7 D8"
            );
            DaifugoGame kingGame = CreateGameWithSettings(
                JokerClaim.With(jokerClaimRanks: new[] { CardRank.King }),
                0,
                "SK S9",
                "JK H5",
                "D7 D8"
            );

            DaifugoActionResult disabledResult = disabledGame.Play(0, Cards("S4"));
            barrierGame.Play(0, Cards("S3"));
            barrierGame.Play(1, Cards("H6"));
            barrierGame.Pass(2);
            DaifugoActionResult barrierResult = barrierGame.Play(0, Cards("SK"));
            DaifugoActionResult kingResult = kingGame.Play(0, Cards("SK"));

            Assert.IsFalse(disabledResult.Has(DaifugoActionEvent.JokerClaim));
            Assert.IsFalse(barrierResult.Has(DaifugoActionEvent.JokerClaim));
            CollectionAssert.Contains(barrierGame.GetHand(1), Card.Joker);
            Assert.IsTrue(kingResult.Has(DaifugoActionEvent.JokerClaim));
            CollectionAssert.AreEqual(Cards("JK"), kingResult.JokerClaimRecord.Cards);
        }

        // ジョーカー請求で渡したジョーカーは、他のプレイヤーの履歴にも残る（誰が渡したかは全員に見える）
        [Test]
        public void Play_JokerClaim_VisibleToOtherPlayers()
        {
            DaifugoGame game = CreateGameWithSettings(JokerClaim, 0, "S4 S9", "JK H5 H6", "D7 D8");
            game.Play(0, Cards("S4"));

            DaifugoActionResult viewed = DaifugoPlayerView.Create(game, 2).History.Last();

            CollectionAssert.AreEqual(Cards("JK"), viewed.JokerClaimRecord.Cards);
        }
    }
}
