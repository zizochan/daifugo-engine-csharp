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

        // 1 ゲーム目は全員に配り、♦3 を持っているプレイヤーから始める
        [Test]
        public void StartFirstGame_DealsAllCardsAndStartsFromDiamondThreeHolder()
        {
            DaifugoGame game = DaifugoGame.StartFirstGame(
                PlayerCount,
                new DefaultRandomSource(seed: 1)
            );

            List<int> handCounts = Enumerable
                .Range(0, PlayerCount)
                .Select(player => game.GetHand(player).Count)
                .ToList();
            Assert.AreEqual(53, handCounts.Sum());
            Assert.LessOrEqual(handCounts.Max() - handCounts.Min(), 1);
            Assert.AreEqual(DaifugoPhase.Playing, game.Phase);
            CollectionAssert.Contains(game.GetHand(game.CurrentPlayer), DiamondThree);
        }

        // 2 ゲーム目以降は、大貧民・貧民が強いカードを渡し、大富豪・富豪が選んで返す。その後、大貧民から始める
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
            // 大貧民の手札には、大富豪に渡したカードより強いカードが残っていない
            DaifugoExchangeRecord fromDaihinmin = game.ExchangeRecords.Single(record =>
                record.Giver == 1
            );
            int weakestGiven = fromDaihinmin.Cards.Min(card => card.Strength);
            Assert.IsTrue(game.GetHand(1).All(card => card.Strength <= weakestGiven));

            DaifugoExchangeRequest daifugoRequest = game.FindPendingExchange(2);
            Assert.AreEqual(1, daifugoRequest.Receiver);
            Assert.AreEqual(
                DaifugoRuleSettings.DefaultDaifugoExchangeCardCount,
                daifugoRequest.CardCount
            );
            game.GiveExchangeCards(2, game.GetHand(2).Take(2).ToList());
            Assert.AreEqual(DaifugoPhase.Exchanging, game.Phase);

            game.GiveExchangeCards(0, game.GetHand(0).Take(1).ToList());

            Assert.AreEqual(DaifugoPhase.Playing, game.Phase);
            Assert.AreEqual(1, game.CurrentPlayer);
            Assert.AreEqual(4, game.ExchangeRecords.Count);
        }

        // ルール設定の人数・ジョーカーの枚数で配る
        [TestCase(3, 0)]
        [TestCase(5, 2)]
        [TestCase(6, 1)]
        public void StartFirstGame_DealsBySettings(int playerCount, int jokerCount)
        {
            var settings = DaifugoRuleSettings.Basic.With(
                playerCount: playerCount,
                deck: Deck.Create(jokerCount)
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

        // 人数だけを指定した場合は、ジョーカーは既定の 1 枚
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
            Assert.AreEqual(
                3,
                game.ExchangeRecords.Single(record => record.Giver == 3).Cards.Count
            );
            Assert.AreEqual(
                2,
                game.ExchangeRecords.Single(record => record.Giver == 2).Cards.Count
            );

            game.GiveExchangeCards(0, game.GetHand(0).Take(3).ToList());
            game.GiveExchangeCards(1, game.GetHand(1).Take(2).ToList());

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
            Assert.AreEqual(0, game.GetHand(ManyPlayerCount - 1).Count);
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
            Assert.AreEqual(exchangeGame.GetHand(0).Count - 2, exchangeClone.GetHand(0).Count);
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
                isNumberLockEnabled: true
            );
            var random = new DefaultRandomSource(seed: 1);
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

        // 8 切り: 8 を含む階段でも場が流れる
        [Test]
        public void Play_EightCut_WithStairs()
        {
            DaifugoGame game = CreateEightCutGame(0, "H3 H4 H5 S3", "S6 S7 S8 S9", "S4", "S5");
            game.Play(0, Cards("H3 H4 H5"));

            DaifugoActionResult result = game.Play(1, Cards("S6 S7 S8"));

            Assert.IsTrue(result.IsFieldCleared);
            Assert.AreEqual(1, game.CurrentPlayer);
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

        // 11 バックと 8 切りが同時に起きた場合は、場が流れるので 11 バックにならない
        [Test]
        public void Play_EightCut_CancelsElevenBack()
        {
            DaifugoGame game = CreateGameWithSettings(
                DaifugoRuleSettings.Basic.With(
                    playerCount: PlayerCount,
                    deck: Deck.Create(0),
                    isEightCutEnabled: true,
                    isElevenBackEnabled: true
                ),
                0,
                "S8 S9 S10 SJ H3",
                "H4",
                "D5",
                "C6"
            );

            DaifugoActionResult result = game.Play(0, Cards("S8 S9 S10 SJ"));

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
            DaifugoRuleSettings settings = DaifugoRuleSettings.Basic.With(isCataclysmEnabled: true);
            DaifugoGame noCataclysmGame = DaifugoGame.StartNextGame(
                CataclysmPreviousResult,
                DaifugoRuleSettings.Basic,
                new DefaultRandomSource(seed: 2279)
            );
            List<Card> dealtDaihinminHand = noCataclysmGame
                .ExchangeRecords.Where(record => record.Giver == 3)
                .SelectMany(record => record.Cards)
                .Concat(noCataclysmGame.GetHand(3))
                .ToList();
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

        // 山札を指定した場合は、その山札を全て配る（同じカードが複数あってもよい）
        [Test]
        public void StartFirstGame_DealsCustomDeck()
        {
            List<Card> deck = Deck.Create(jokerCount: 1)
                .Concat(Deck.Create(jokerCount: 1))
                .ToList();
            DaifugoGame game = DaifugoGame.StartFirstGame(
                DaifugoRuleSettings.Default.With(deck: deck),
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
            CollectionAssert.IsNotEmpty(game.ExchangeRecords);
            ReadOnlyAssert.IsReadOnly(game.PendingExchanges);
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
    }
}
