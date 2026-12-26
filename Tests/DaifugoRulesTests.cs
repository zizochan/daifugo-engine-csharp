using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Zizo.Daifugo.Tests
{
    public class DaifugoRulesTests
    {
        private static readonly DaifugoRuleSettings NoStairs = DaifugoRuleSettings.Basic.With(
            isStairsEnabled: false
        );

        private static readonly DaifugoRuleSettings PartialSuitLock =
            DaifugoRuleSettings.Basic.With(isSuitLockEnabled: true, isPartialSuitLockEnabled: true);

        private static readonly DaifugoRuleSettings SpadeThreeReturn =
            DaifugoRuleSettings.Basic.With(isSpadeThreeReturnEnabled: true);

        // 解釈が複数ある場合は最初のもの（Group、なければ一番強い階段）
        private static CardPlay PlayOf(string cards)
        {
            return PlayAnalyzer.Analyze(CardNotation.ParseCards(cards)).First();
        }

        // 場の状況を作る。settings を省略すると、階段あり・特殊ルールなし（Basic）
        // field は場に出ている手（null なら場が空）、lockedSuits は縛られたスート（"SH" のような文字）
        private static DaifugoPlayContext ContextOf(
            string field = null,
            bool isReversed = false,
            string lockedSuits = "",
            DaifugoRuleSettings settings = null
        )
        {
            return new DaifugoPlayContext(
                settings ?? DaifugoRuleSettings.Basic,
                field == null ? null : PlayOf(field),
                isReversed,
                SuitsOf(lockedSuits)
            );
        }

        // 強さは、強さが逆なら逆になる。ジョーカーだけの手は、逆でも最強のまま
        [Test]
        public void GetStrength_ReversesNumbers_ButKeepsJokerOnlyStrongest()
        {
            CardPlay three = PlayOf("S3");
            CardPlay two = PlayOf("S2");
            CardPlay joker = PlayOf("JK");

            Assert.Greater(
                DaifugoRules.GetStrength(two, false),
                DaifugoRules.GetStrength(three, false)
            );
            Assert.Greater(
                DaifugoRules.GetStrength(three, true),
                DaifugoRules.GetStrength(two, true)
            );
            Assert.Greater(
                DaifugoRules.GetStrength(joker, false),
                DaifugoRules.GetStrength(two, false)
            );
            Assert.Greater(
                DaifugoRules.GetStrength(joker, true),
                DaifugoRules.GetStrength(three, true)
            );
        }

        // 場が空なら何でも出せる
        [Test]
        public void CanBeat_ReturnsTrue_WhenFieldIsEmpty()
        {
            Assert.IsTrue(DaifugoRules.CanBeat(PlayOf("S3"), ContextOf()));
        }

        // 階段なしの場合、場が空でも階段は出せない
        [Test]
        public void CanBeat_ReturnsFalse_ForStairs_WhenStairsDisabled()
        {
            Assert.IsFalse(DaifugoRules.CanBeat(PlayOf("S3 S4 S5"), ContextOf(settings: NoStairs)));
            Assert.IsTrue(DaifugoRules.CanBeat(PlayOf("S3 S4 S5"), ContextOf()));
        }

        // 同じ形・同じ枚数で、より強い場合だけ出せる
        [TestCase("S5", "S6", true)]
        [TestCase("S5", "H5", false)] // 同じ強さは出せない
        [TestCase("S6", "S5", false)]
        [TestCase("S2", "JK", true)]
        [TestCase("JK", "S2", false)]
        [TestCase("S5 H5", "S6", false)] // 枚数が違う
        [TestCase("S5 H5", "D6 C6", true)]
        [TestCase("S5 H5", "D6 JK", true)]
        [TestCase("S5 H5 D5", "S6 S7 S8", false)] // 形が違う
        [TestCase("S5 S6 S7", "H6 H7 H8", true)]
        [TestCase("S5 S6 S7", "H5 H6 H7", false)]
        [TestCase("S5 S6 S7", "H6 H7 H8 H9", false)] // 枚数が違う階段
        public void CanBeat_ComparesTypeCountAndStrength(string field, string play, bool expected)
        {
            Assert.AreEqual(expected, DaifugoRules.CanBeat(PlayOf(play), ContextOf(field)));
        }

        // 場が空の時は、手札から作れる全ての出し方を返す
        [Test]
        public void GetLegalPlays_ReturnsAllPlays_WhenFieldIsEmpty()
        {
            List<Card> hand = CardNotation.ParseCards("S3 H3 S4 S5");

            List<string> plays = DaifugoRules
                .GetLegalPlays(hand, ContextOf())
                .Select(play => CardNotation.Format(play.Cards))
                .ToList();

            CollectionAssert.AreEquivalent(
                new[] { "S3", "H3", "S3 H3", "S4", "S5", "S3 S4 S5" },
                plays
            );
        }

        // 場に出ている形・枚数で、より強い手だけを返す
        [Test]
        public void GetLegalPlays_ReturnsOnlyStrongerSameShape()
        {
            List<Card> hand = CardNotation.ParseCards("S3 H3 S8 H8 D8 SK");

            List<string> plays = DaifugoRules
                .GetLegalPlays(hand, ContextOf("C5 D5"))
                .Select(play => CardNotation.Format(play.Cards))
                .ToList();

            CollectionAssert.AreEquivalent(new[] { "S8 H8", "S8 D8", "H8 D8" }, plays);
        }

        // ジョーカーを使った出し方も返す
        [Test]
        public void GetLegalPlays_IncludesJokerPlays()
        {
            List<Card> hand = CardNotation.ParseCards("S7 S9 JK");

            List<string> plays = DaifugoRules
                .GetLegalPlays(hand, ContextOf("H4 H5 H6"))
                .Select(play => CardNotation.Format(play.Cards))
                .ToList();

            CollectionAssert.AreEquivalent(new[] { "S7 S9 JK" }, plays);
        }

        // 1 枚出しの場に、ジョーカー単体を出せる
        [Test]
        public void GetLegalPlays_IncludesSingleJoker()
        {
            List<Card> hand = CardNotation.ParseCards("S3 JK");

            IReadOnlyList<CardPlay> plays = DaifugoRules.GetLegalPlays(hand, ContextOf("S2"));

            Assert.AreEqual(1, plays.Count);
            Assert.IsTrue(plays[0].IsJokerOnly);
        }

        // 返す手は弱い順
        [Test]
        public void GetLegalPlays_IsSortedByStrength()
        {
            List<Card> hand = CardNotation.ParseCards("SK S3 JK S9");

            List<int> strengths = DaifugoRules
                .GetLegalPlays(hand, ContextOf("H3"))
                .Select(play => play.Strength)
                .ToList();

            CollectionAssert.IsOrdered(strengths);
        }

        // 強い順に指定枚数を返す
        [Test]
        public void GetStrongestCards_ReturnsStrongestCards()
        {
            List<Card> hand = CardNotation.ParseCards("S3 JK HA S2 D7");

            CollectionAssert.AreEqual(
                CardNotation.ParseCards("JK S2"),
                DaifugoRules.GetStrongestCards(hand, 2)
            );
        }

        // 8 の 1 枚出し・複数枚出しは 8 切りになる（ジョーカーで補った 8 も含む。ジョーカーだけの手は含まない）
        // 8 を含む階段は 8 切りにならない（公式ルールと同じ）
        [TestCase("S8", true)]
        [TestCase("S8 H8", true)]
        [TestCase("S8 JK", true)]
        [TestCase("S7 S8 S9", false)]
        [TestCase("S6 S7 JK", false)] // ジョーカーが 8 の代わり
        [TestCase("S7 JK S9", false)] // ジョーカーが 8 の代わり
        [TestCase("S9", false)]
        [TestCase("S7 H7", false)]
        [TestCase("S9 S10 SJ", false)]
        [TestCase("JK", false)]
        public void CausesEightCut_ReturnsTrue_WhenPlayContainsEight(string cards, bool expected)
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Basic.With(isEightCutEnabled: true);

            Assert.AreEqual(expected, DaifugoRules.CausesEightCut(PlayOf(cards), settings));
        }

        // 8 切りの数字を変えると、その数字で 8 切りになり、8 ではならない（例: 4 切り）
        [TestCase("S4", true)]
        [TestCase("S4 JK", true)] // ジョーカーが 4 の代わり
        [TestCase("S8", false)]
        public void CausesEightCut_UsesEightCutRanks(string cards, bool expected)
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Basic.With(
                isEightCutEnabled: true,
                eightCutRanks: new[] { CardRank.Four }
            );

            Assert.AreEqual(expected, DaifugoRules.CausesEightCut(PlayOf(cards), settings));
        }

        // 8 切りが無効な設定では、8 を出しても 8 切りにならない
        [Test]
        public void CausesEightCut_ReturnsFalse_WhenDisabled()
        {
            var enabled = DaifugoRuleSettings.Basic.With(playerCount: 4, isEightCutEnabled: true);
            var disabled = DaifugoRuleSettings.Basic.With(playerCount: 4, isEightCutEnabled: false);

            Assert.IsTrue(DaifugoRules.CausesEightCut(PlayOf("S8"), enabled));
            Assert.IsFalse(DaifugoRules.CausesEightCut(PlayOf("S8"), disabled));
        }

        // 革命中は強さが逆になる（ジョーカーだけの手は最強のまま）
        [TestCase("S5", "S4", true)]
        [TestCase("S5", "S6", false)]
        [TestCase("S5", "H5", false)] // 同じ強さは出せない
        [TestCase("S3", "S2", false)]
        [TestCase("S2", "JK", true)]
        [TestCase("JK", "S3", false)]
        [TestCase("S5 H5", "D4 JK", true)]
        [TestCase("S5 S6 S7", "H4 H5 H6", true)]
        [TestCase("S5 S6 S7", "H6 H7 H8", false)]
        public void CanBeat_ReversesStrength_WhenRevolution(
            string field,
            string play,
            bool expected
        )
        {
            Assert.AreEqual(
                expected,
                DaifugoRules.CanBeat(PlayOf(play), ContextOf(field, isReversed: true))
            );
        }

        // 革命中は、出せる手を革命中の強さで判定し、弱い順（数字の大きい順）に並べる
        [Test]
        public void GetLegalPlays_UsesReversedStrength_WhenRevolution()
        {
            IReadOnlyList<CardPlay> plays = DaifugoRules.GetLegalPlays(
                CardNotation.ParseCards("S3 S9 D2 JK"),
                ContextOf("SK", isReversed: true)
            );

            CollectionAssert.AreEqual(
                new[] { "S9", "S3", "JK" },
                plays.Select(play => CardNotation.Format(play.Cards))
            );
        }

        // 同じ数字の 4 枚以上の複数枚出しは革命になる（ジョーカーを含めてよい）
        [TestCase("S5 H5 D5 C5", true)]
        [TestCase("S5 H5 D5 JK", true)]
        [TestCase("S5 H5 D5 C5 JK", true)]
        [TestCase("S5 H5 D5", false)]
        [TestCase("S3 S4 S5 S6", false)] // 階段は革命にならない
        public void IsRevolutionPlay_ReturnsTrue_WhenGroupOfFourOrMore(string cards, bool expected)
        {
            Assert.AreEqual(expected, DaifugoRules.IsRevolutionPlay(PlayOf(cards)));
        }

        // 革命が無効な設定では、4 枚出しても革命にならない
        [Test]
        public void CausesRevolution_ReturnsFalse_WhenDisabled()
        {
            var enabled = DaifugoRuleSettings.Basic.With(playerCount: 4, isRevolutionEnabled: true);
            var disabled = DaifugoRuleSettings.Basic.With(
                playerCount: 4,
                isRevolutionEnabled: false
            );

            Assert.IsTrue(DaifugoRules.CausesRevolution(PlayOf("S5 H5 D5 C5"), enabled));
            Assert.IsFalse(DaifugoRules.CausesRevolution(PlayOf("S5 H5 D5 C5"), disabled));
        }

        // スートを "SH" のような文字で表す（S: スペード, H: ハート, D: ダイヤ, C: クラブ）
        private static List<CardSuit> SuitsOf(string suits)
        {
            return suits
                .Select(letter => CardNotation.ParseCards($"{letter}3").Single().Suit)
                .ToList();
        }

        private static string FormatSuits(IEnumerable<CardSuit> suits)
        {
            return string.Concat(suits.Select(suit => suit.ToString()[0]));
        }

        // 縛りになるのは、同じスートの階段どうしか、ジョーカーを含まない複数枚出しどうしでスートが同じ場合
        [TestCase("S5", "S6", "S")]
        [TestCase("S5", "H6", "")]
        [TestCase("S5 H5", "S6 H6", "SH")]
        [TestCase("S5 H5", "S6 D6", "")]
        [TestCase("S5 JK", "S6 H6", "")] // ジョーカーを含む手では縛りにならない
        [TestCase("S5 H5", "S6 JK", "")]
        [TestCase("S3 S4 S5", "S6 S7 S8", "S")]
        [TestCase("S3 S4 S5", "S6 JK S8", "S")] // 階段はジョーカーを含んでもスートが決まる
        [TestCase("S3 S4 S5", "H6 H7 H8", "")]
        public void GetNewSuitLock_ReturnsSuits_WhenSameSuits(
            string field,
            string play,
            string expected
        )
        {
            Assert.AreEqual(
                expected,
                FormatSuits(DaifugoRules.GetNewSuitLock(PlayOf(play), ContextOf(field)))
            );
        }

        // 片縛り: スートの一部だけが同じでも、同じスートで縛りになる（ジョーカーを含む複数枚出しでは縛りにならない）
        [TestCase("S5", "S6", "S")]
        [TestCase("S5", "H6", "")]
        [TestCase("S5 H5", "S6 D6", "S")]
        [TestCase("S5 H5", "S6 H6", "SH")]
        [TestCase("S5 H5", "C6 D6", "")]
        [TestCase("S5 H5 D5", "S6 H6 C6", "SH")]
        [TestCase("S5 H5", "S6 JK", "")]
        [TestCase("S3 S4 S5", "S6 S7 S8", "S")]
        public void GetNewSuitLock_ReturnsCommonSuits_WhenPartialSuitLockEnabled(
            string field,
            string play,
            string expected
        )
        {
            Assert.AreEqual(
                expected,
                FormatSuits(
                    DaifugoRules.GetNewSuitLock(
                        PlayOf(play),
                        ContextOf(field, settings: PartialSuitLock)
                    )
                )
            );
        }

        // 片縛り中は、縛られたスートを全て含む手しか出せない（残りのスートは何でもよい。足りないスートはジョーカーで補える）
        [TestCase("S5 D5", "S", "S6 H6", true)]
        [TestCase("S5 D5", "S", "H6 C6", false)]
        [TestCase("S5 D5", "S", "H6 JK", true)]
        [TestCase("S5 H5", "SH", "S6 H6", true)]
        [TestCase("S5 H5", "SH", "S6 JK", true)]
        [TestCase("S5 H5", "SH", "S6 D6", false)]
        [TestCase("S5", "S", "S6", true)]
        [TestCase("S5", "S", "H6", false)]
        [TestCase("S3 S4 S5", "S", "H6 H7 JK", false)] // 階段のスートはジョーカーで変えられない
        public void CanBeat_RequiresLockedSuitsIncluded_WhenPartialSuitLock(
            string field,
            string lockedSuits,
            string play,
            bool expected
        )
        {
            Assert.AreEqual(
                expected,
                DaifugoRules.CanBeat(
                    PlayOf(play),
                    ContextOf(field, lockedSuits: lockedSuits, settings: PartialSuitLock)
                )
            );
        }

        // 片縛りなし（全縛り）の縛り中は、縛られたスート以外のカードを含む手は出せない
        [Test]
        public void CanBeat_RejectsOtherSuits_WhenFullSuitLock()
        {
            Assert.IsFalse(
                DaifugoRules.CanBeat(PlayOf("S6 H6"), ContextOf("S5 D5", lockedSuits: "S"))
            );
        }

        // 縛り中は、縛られたスートの手しか出せない（ジョーカーはどのスートの代わりにもなる）
        [TestCase("S5", "S", "S6", true)]
        [TestCase("S5", "S", "H6", false)]
        [TestCase("S5", "S", "JK", true)]
        [TestCase("S5 H5", "SH", "S6 H6", true)]
        [TestCase("S5 H5", "SH", "S6 JK", true)]
        [TestCase("S5 H5", "SH", "D6 JK", false)]
        [TestCase("S5 H5", "SH", "S6 D6", false)]
        [TestCase("S3 S4 S5", "S", "S6 S7 S8", true)]
        [TestCase("S3 S4 S5", "S", "H6 H7 H8", false)]
        public void CanBeat_RequiresLockedSuits(
            string field,
            string lockedSuits,
            string play,
            bool expected
        )
        {
            Assert.AreEqual(
                expected,
                DaifugoRules.CanBeat(PlayOf(play), ContextOf(field, lockedSuits: lockedSuits))
            );
        }

        // 縛り中は、縛られたスートの手だけを出せる手として返す
        [Test]
        public void GetLegalPlays_ReturnsOnlyLockedSuits_WhenLocked()
        {
            IReadOnlyList<CardPlay> plays = DaifugoRules.GetLegalPlays(
                CardNotation.ParseCards("H6 S7 D9 SK JK"),
                ContextOf("S5", lockedSuits: "S")
            );

            CollectionAssert.AreEqual(
                new[] { "S7", "SK", "JK" },
                plays.Select(play => CardNotation.Format(play.Cards))
            );
        }

        // J を含む手は 11 バックになる（ジョーカーで補った J も含む。ジョーカーだけの手は含まない）
        [TestCase("SJ", true)]
        [TestCase("SJ HJ", true)]
        [TestCase("SJ JK", true)]
        [TestCase("S10 SJ SQ", true)]
        [TestCase("S10 JK SQ", true)] // ジョーカーが J の代わり
        [TestCase("S9 S10 JK", true)] // 端のジョーカーは J になる
        [TestCase("SQ", false)]
        [TestCase("S8 S9 S10", false)]
        [TestCase("JK", false)]
        public void CausesElevenBack_ReturnsTrue_WhenPlayContainsJack(string cards, bool expected)
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Basic.With(
                isElevenBackEnabled: true
            );

            Assert.AreEqual(expected, DaifugoRules.CausesElevenBack(PlayOf(cards), settings));
        }

        // 11 バックの数字を複数にすると、どれを含む手でも 11 バックになる（例: 4・7・J）
        [TestCase("S4", true)]
        [TestCase("S7 H7", true)]
        [TestCase("SJ", true)]
        [TestCase("S5 S6 JK", true)] // 端のジョーカーが 7 になる
        [TestCase("S8 S9 S10", false)]
        [TestCase("JK", false)]
        public void CausesElevenBack_UsesElevenBackRanks(string cards, bool expected)
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Basic.With(
                isElevenBackEnabled: true,
                elevenBackRanks: new[] { CardRank.Four, CardRank.Seven, CardRank.Jack }
            );

            Assert.AreEqual(expected, DaifugoRules.CausesElevenBack(PlayOf(cards), settings));
        }

        // 11 バックが無効な設定では、J を出しても 11 バックにならない
        [Test]
        public void CausesElevenBack_ReturnsFalse_WhenDisabled()
        {
            var enabled = DaifugoRuleSettings.Basic.With(playerCount: 4, isElevenBackEnabled: true);
            var disabled = DaifugoRuleSettings.Basic.With(
                playerCount: 4,
                isElevenBackEnabled: false
            );

            Assert.IsTrue(DaifugoRules.CausesElevenBack(PlayOf("SJ"), enabled));
            Assert.IsFalse(DaifugoRules.CausesElevenBack(PlayOf("SJ"), disabled));
        }

        // 階段なしの場合、出せる手に階段を含めない
        [Test]
        public void GetLegalPlays_ExcludesStairs_WhenStairsDisabled()
        {
            List<Card> hand = CardNotation.ParseCards("S3 S4 S5 H5");

            IReadOnlyList<CardPlay> plays = DaifugoRules.GetLegalPlays(
                hand,
                ContextOf(settings: NoStairs)
            );

            Assert.IsFalse(plays.Any(play => play.Type == PlayType.Stairs));
            Assert.IsTrue(
                DaifugoRules
                    .GetLegalPlays(hand, ContextOf())
                    .Any(play => play.Type == PlayType.Stairs)
            );
        }

        // 階段なしの場合、選んだカードを階段としては出せない
        [Test]
        public void FindPlay_ReturnsNull_ForStairs_WhenStairsDisabled()
        {
            List<Card> cards = CardNotation.ParseCards("S3 S4 S5");

            Assert.IsNull(DaifugoRules.FindPlay(cards, ContextOf(settings: NoStairs)));
            Assert.IsNotNull(DaifugoRules.FindPlay(cards, ContextOf()));
        }

        // ジョーカーが複数枚で、複数枚出しにも階段にもなる場合、階段なしなら複数枚出しとして出す
        [Test]
        public void FindPlay_ChoosesGroup_WhenStairsDisabled()
        {
            CardPlay play = DaifugoRules.FindPlay(
                CardNotation.ParseCards("JK JK JK"),
                ContextOf(settings: NoStairs)
            );

            Assert.AreEqual(PlayType.Group, play.Type);
        }

        // スペ 3 返しになるのは、場がジョーカーだけの手の時に、♠3 だけを同じ枚数出す場合だけ
        [TestCase("JK", "S3", true)]
        [TestCase("JK", "H3", false)]
        [TestCase("JK", "S4", false)]
        [TestCase("S2", "S3", false)]
        [TestCase("JK JK", "S3 S3", true)] // ♠3 が 2 枚あれば、ジョーカー 2 枚に返せる
        [TestCase("JK JK JK", "S3 S3 S3", true)]
        [TestCase("JK JK", "S3 H3", false)] // ♠3 以外が混ざると返せない
        [TestCase("JK JK", "S3 JK", false)] // ジョーカーは♠3 の代わりにならない
        [TestCase("JK JK", "S3", false)] // 枚数が違うと返せない
        [TestCase("JK", "S3 S3", false)]
        [TestCase("S5 JK", "S3 S3", false)] // ジョーカーだけの手でなければ返せない
        public void CausesSpadeThreeReturn_ReturnsTrue_OnlyForSpadeThreesOnJokers(
            string field,
            string play,
            bool expected
        )
        {
            Assert.AreEqual(
                expected,
                DaifugoRules.CausesSpadeThreeReturn(PlayOf(play), PlayOf(field), SpadeThreeReturn)
            );
        }

        // スペ 3 返しのカードを変えると、そのカードで返す（♥5・♦7 にすると♠3 では返せない）
        [TestCase("H5", true)]
        [TestCase("D7", true)]
        [TestCase("S3", false)]
        public void CausesSpadeThreeReturn_UsesSpadeThreeReturnCards(string play, bool expected)
        {
            DaifugoRuleSettings settings = SpadeThreeReturn.With(
                spadeThreeReturnCards: CardNotation.ParseCards("H5 D7")
            );

            Assert.AreEqual(
                expected,
                DaifugoRules.CausesSpadeThreeReturn(PlayOf(play), PlayOf("JK"), settings)
            );
            Assert.AreEqual(
                expected,
                DaifugoRules.CanBeat(PlayOf(play), new DaifugoPlayContext(settings, PlayOf("JK")))
            );
        }

        // スペ 3 返しのカードに同じ数字のカードを複数指定すると、それらを混ぜてジョーカー 2 枚に返せる
        [TestCase("S3 C3", true)]
        [TestCase("S3 H3", false)]
        public void CausesSpadeThreeReturn_AllowsMixedReturnCards_OnJokerPair(
            string play,
            bool expected
        )
        {
            DaifugoRuleSettings settings = SpadeThreeReturn.With(
                spadeThreeReturnCards: CardNotation.ParseCards("S3 C3")
            );

            Assert.AreEqual(
                expected,
                DaifugoRules.CausesSpadeThreeReturn(PlayOf(play), PlayOf("JK JK"), settings)
            );
        }

        // スペ 3 返しが無効なら、♠3 でも返せない
        [Test]
        public void CausesSpadeThreeReturn_ReturnsFalse_WhenDisabled()
        {
            Assert.IsFalse(
                DaifugoRules.CausesSpadeThreeReturn(
                    PlayOf("S3"),
                    PlayOf("JK"),
                    DaifugoRuleSettings.Basic
                )
            );
        }

        // スペ 3 返しが有効なら、ジョーカー 1 枚の上に♠3 を出せる（強さが逆でも同じ。縛り中は♠縛りの時だけ）
        [Test]
        public void CanBeat_AllowsSpadeThreeOnJoker_WhenEnabled()
        {
            CardPlay spadeThree = PlayOf("S3");

            Assert.IsTrue(
                DaifugoRules.CanBeat(spadeThree, ContextOf("JK", settings: SpadeThreeReturn))
            );
            Assert.IsFalse(DaifugoRules.CanBeat(spadeThree, ContextOf("JK")));
            Assert.IsTrue(
                DaifugoRules.CanBeat(
                    spadeThree,
                    ContextOf("JK", isReversed: true, settings: SpadeThreeReturn)
                )
            );
            Assert.IsTrue(
                DaifugoRules.CanBeat(
                    spadeThree,
                    ContextOf("JK", lockedSuits: "S", settings: SpadeThreeReturn)
                )
            );
            Assert.IsFalse(
                DaifugoRules.CanBeat(
                    spadeThree,
                    ContextOf("JK", lockedSuits: "H", settings: SpadeThreeReturn)
                )
            );
        }

        // スペ 3 返しが有効なら、ジョーカー 2 枚の上に♠3 を 2 枚出せる（2 のペアなど、他の手は出せない）
        [Test]
        public void GetLegalPlays_ReturnsSpadeThreePair_OnJokerPair()
        {
            IReadOnlyList<CardPlay> plays = DaifugoRules.GetLegalPlays(
                CardNotation.ParseCards("S3 S3 H3 S2 H2"),
                ContextOf("JK JK", settings: SpadeThreeReturn)
            );

            CollectionAssert.AreEqual(
                new[] { "S3 S3" },
                plays.Select(play => CardNotation.Format(play.Cards))
            );
        }

        // スペ 3 返しが有効なら、ジョーカー 1 枚の場に出せる手は♠3 だけ
        [Test]
        public void GetLegalPlays_ReturnsSpadeThree_OnSingleJoker()
        {
            IReadOnlyList<CardPlay> plays = DaifugoRules.GetLegalPlays(
                CardNotation.ParseCards("S3 H3 D9 S2"),
                ContextOf("JK", settings: SpadeThreeReturn)
            );

            CollectionAssert.AreEqual(
                new[] { "S3" },
                plays.Select(play => CardNotation.Format(play.Cards))
            );
        }

        // 禁止上がりのカードは、ジョーカー・一番強い数字（強さが逆なら 3）・8 切りが有効な時の 8
        [TestCase("JK", false, true, true)]
        [TestCase("S2", false, true, true)]
        [TestCase("S2", true, true, false)] // 強さが逆なら 2 は禁止でない
        [TestCase("S3", true, true, true)] // 強さが逆なら 3 が禁止
        [TestCase("S3", false, true, false)]
        [TestCase("S8", false, true, true)]
        [TestCase("S8", false, false, false)] // 8 切りがなければ 8 は禁止でない
        [TestCase("SA", false, true, false)]
        public void IsForbiddenFinishCard_ReturnsTrue_ForSpecialCards(
            string card,
            bool isReversed,
            bool isEightCutEnabled,
            bool expected
        )
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Basic.With(
                isEightCutEnabled: isEightCutEnabled,
                isForbiddenFinishEnabled: true
            );

            Assert.AreEqual(
                expected,
                DaifugoRules.IsForbiddenFinishCard(Card.Parse(card), isReversed, settings)
            );
        }

        // 8 切りの数字を変えると、禁止上がりのカードもその数字になる（例: 4 切りなら 4 が禁止で、8 は禁止でない）
        [TestCase("S4", true)]
        [TestCase("S8", false)]
        public void IsForbiddenFinishCard_UsesEightCutRanks(string card, bool expected)
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Basic.With(
                isEightCutEnabled: true,
                isForbiddenFinishEnabled: true,
                eightCutRanks: new[] { CardRank.Four }
            );

            Assert.AreEqual(
                expected,
                DaifugoRules.IsForbiddenFinishCard(Card.Parse(card), false, settings)
            );
        }

        // 禁止のカードを含む手は上がりに使えない。スペ 3 返しの♠3 も禁止（スペ 3 返しでなければ♠3 は使える）
        [TestCase("S5 JK", null, true)]
        [TestCase("SK SA S2", null, true)]
        [TestCase("S5 S6 S7", null, false)]
        [TestCase("S3", "JK", true)]
        [TestCase("S3", null, false)]
        public void IsForbiddenFinishPlay_ReturnsTrue_WhenPlayContainsForbiddenCards(
            string play,
            string field,
            bool expected
        )
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Basic.With(
                isSpadeThreeReturnEnabled: true,
                isForbiddenFinishEnabled: true
            );

            Assert.AreEqual(
                expected,
                DaifugoRules.IsForbiddenFinishPlay(
                    PlayOf(play),
                    ContextOf(field, settings: settings)
                )
            );
        }

        // 禁止上がりが無効なら、どの手も上がりに使える
        [Test]
        public void IsForbiddenFinishPlay_ReturnsFalse_WhenDisabled()
        {
            Assert.IsFalse(DaifugoRules.IsForbiddenFinishPlay(PlayOf("JK"), ContextOf()));
        }

        // 階段の端のジョーカーは、今の強さの向きで一番強くなる補い方で出す（普段は上側、強さが逆なら下側）
        [TestCase(null, false, CardRank.Six)]
        [TestCase(null, true, CardRank.Five)]
        [TestCase("H5 H6 H7", false, CardRank.Six)]
        [TestCase("H6 H7 H8", true, CardRank.Five)]
        public void FindPlay_ChoosesStrongestJokerPlacement(
            string field,
            bool isReversed,
            CardRank expectedLowest
        )
        {
            CardPlay play = DaifugoRules.FindPlay(
                CardNotation.ParseCards("S6 S7 JK"),
                ContextOf(field, isReversed)
            );

            Assert.AreEqual(expectedLowest, play.LowestRank);
        }

        // どの補い方でも場に出せなければ null
        [Test]
        public void FindPlay_ReturnsNull_WhenNoJokerPlacementBeatsField()
        {
            Assert.IsNull(
                DaifugoRules.FindPlay(CardNotation.ParseCards("S6 S7 JK"), ContextOf("H6 H7 H8"))
            );
        }

        // 出せる手には、ジョーカーの補い方が違う階段を別の手として含める
        [Test]
        public void GetLegalPlays_IncludesEachJokerPlacement()
        {
            IReadOnlyList<CardPlay> plays = DaifugoRules.GetLegalPlays(
                CardNotation.ParseCards("S6 S7 JK"),
                ContextOf()
            );

            CollectionAssert.AreEquivalent(
                new[] { CardRank.Five, CardRank.Six },
                plays.Where(play => play.Type == PlayType.Stairs).Select(play => play.LowestRank)
            );
        }

        // ジョーカーが 2 枚でも、補い方ごとに別の手として出せる手に含める（抜けを埋める分と端の分を組み合わせる）
        [TestCase("S6 JK JK", new[] { CardRank.Four, CardRank.Five, CardRank.Six })]
        [TestCase("S5 S7 JK JK", new[] { CardRank.Four, CardRank.Five })]
        [TestCase("SA JK JK", new[] { CardRank.Queen, CardRank.King })]
        public void GetLegalPlays_IncludesEachPlacement_WithTwoJokers(
            string hand,
            CardRank[] expectedLowestRanks
        )
        {
            IReadOnlyList<CardPlay> plays = DaifugoRules.GetLegalPlays(
                CardNotation.ParseCards(hand),
                ContextOf("H3 H4 H5" + (hand.Split(' ').Length == 4 ? " H6" : ""))
            );

            CollectionAssert.AreEquivalent(
                expectedLowestRanks,
                plays.Select(play => play.LowestRank)
            );
        }

        // ジョーカーが 2 枚でも、場に出す時は今の強さの向きで一番強い補い方を選ぶ
        [TestCase(false, CardRank.Six)]
        [TestCase(true, CardRank.Four)]
        public void FindPlay_ChoosesStrongestPlacement_WithTwoJokers(
            bool isReversed,
            CardRank expectedLowest
        )
        {
            // 場が階段なので、複数枚出し（6 の 3 枚）にはならない
            string field = isReversed ? "H7 H8 H9" : "H3 H4 H5";

            CardPlay play = DaifugoRules.FindPlay(
                CardNotation.ParseCards("S6 JK JK"),
                ContextOf(field, isReversed)
            );

            Assert.AreEqual(PlayType.Stairs, play.Type);
            Assert.AreEqual(expectedLowest, play.LowestRank);
        }

        private static readonly DaifugoRuleSettings NumberLock = DaifugoRuleSettings.Basic.With(
            isNumberLockEnabled: true
        );

        // 数字縛りになるのは、ジョーカーだけでない複数枚出しどうしで、場の手より今の強さの向きで 1 つ強い数字の場合
        [TestCase("S5", "S6", false, CardRank.Six)]
        [TestCase("S5", "S7", false, CardRank.None)]
        [TestCase("S5 H5", "S6 H6", false, CardRank.Six)]
        [TestCase("S5 H5", "S6 JK", false, CardRank.Six)]
        [TestCase("S5", "JK", false, CardRank.None)]
        [TestCase("S6", "S5", true, CardRank.Five)]
        [TestCase("S6", "S7", true, CardRank.None)]
        [TestCase("S3 S4 S5", "S6 S7 S8", false, CardRank.None)] // 階段は数字縛りにならない
        public void GetNewNumberLock_ReturnsRank_WhenNextRank(
            string field,
            string play,
            bool isReversed,
            CardRank expected
        )
        {
            CardRank? lockedRank = DaifugoRules.GetNewNumberLock(
                PlayOf(play),
                ContextOf(field, isReversed, settings: NumberLock),
                DaifugoRules.NumberLockStep
            );

            Assert.AreEqual(expected, lockedRank ?? CardRank.None);
        }

        // 差の数字縛りになるのは、場の手より今の強さの向きでちょうど差の分だけ強い数字の場合
        [TestCase("S9", "SJ", false, 2, CardRank.Jack)]
        [TestCase("S9", "S10", false, 2, CardRank.None)]
        [TestCase("S9", "SQ", false, 2, CardRank.None)]
        [TestCase("S9", "SQ", false, 3, CardRank.Queen)]
        [TestCase("S9 H9", "SJ JK", false, 2, CardRank.Jack)]
        [TestCase("S9", "JK", false, 2, CardRank.None)]
        [TestCase("S9", "S7", true, 2, CardRank.Seven)]
        [TestCase("S3 S4 S5", "S5 S6 S7", false, 2, CardRank.None)] // 階段は縛りにならない
        public void GetNewNumberLock_ReturnsRank_WhenStepMatches(
            string field,
            string play,
            bool isReversed,
            int step,
            CardRank expected
        )
        {
            CardRank? lockedRank = DaifugoRules.GetNewNumberLock(
                PlayOf(play),
                ContextOf(field, isReversed),
                step
            );

            Assert.AreEqual(expected, lockedRank ?? CardRank.None);
        }

        // 差の数字縛り中は、縛られた数字より差の分だけ強い数字の手（ジョーカーだけの手を含む）しか出せない
        [TestCase(CardRank.Jack, false, "SK", true)]
        [TestCase(CardRank.Jack, false, "SQ", false)]
        [TestCase(CardRank.Jack, false, "SA", false)]
        [TestCase(CardRank.Jack, false, "JK", true)]
        [TestCase(CardRank.Jack, true, "S9", true)]
        [TestCase(CardRank.Jack, true, "S10", false)]
        [TestCase(CardRank.Ace, false, "S2", false)] // A の 2 つ上はないので、何も出せない
        [TestCase(CardRank.Ace, false, "JK", true)] // 2 つ上がなくても、ジョーカーは出せる
        public void CanBeat_RequiresStepRank_WhenStepNumberLocked(
            CardRank lockedRank,
            bool isReversed,
            string play,
            bool expected
        )
        {
            var context = new DaifugoPlayContext(
                DaifugoRuleSettings.Basic,
                PlayOf(lockedRank == CardRank.Ace ? "SA" : "SJ"),
                isReversed,
                lockedRank: lockedRank,
                lockedRankStep: 2
            );

            Assert.AreEqual(expected, DaifugoRules.CanBeat(PlayOf(play), context));
        }

        // 数字縛り中は、縛られた数字より 1 つ強い数字の手（ジョーカーだけの手を含む）しか出せない
        [TestCase("S6", CardRank.Six, false, "S7", true)]
        [TestCase("S6", CardRank.Six, false, "S8", false)]
        [TestCase("S6", CardRank.Six, false, "JK", true)]
        [TestCase("S6", CardRank.Six, true, "S5", true)]
        [TestCase("S6", CardRank.Six, true, "S7", false)]
        [TestCase("JK", CardRank.Six, false, "S7", true)] // 場がジョーカーでも、縛られた数字の次なら出せる
        [TestCase("S2", CardRank.Two, false, "JK", true)] // 2 より強い数字はないが、ジョーカーは出せる
        [TestCase("S3", CardRank.Three, true, "JK", true)] // 強さが逆で 3 に縛られていても、ジョーカーは出せる
        [TestCase("S2", CardRank.Two, false, "S3", false)]
        public void CanBeat_RequiresNextRank_WhenNumberLocked(
            string field,
            CardRank lockedRank,
            bool isReversed,
            string play,
            bool expected
        )
        {
            var context = new DaifugoPlayContext(
                NumberLock,
                PlayOf(field),
                isReversed,
                lockedRank: lockedRank
            );

            Assert.AreEqual(expected, DaifugoRules.CanBeat(PlayOf(play), context));
        }

        // 差の分だけ強い数字（強さが逆なら弱い数字。端を超えるならなし）
        [TestCase(CardRank.Five, false, 1, CardRank.Six)]
        [TestCase(CardRank.Two, false, 1, CardRank.None)]
        [TestCase(CardRank.Five, true, 1, CardRank.Four)]
        [TestCase(CardRank.Three, true, 1, CardRank.None)]
        [TestCase(CardRank.King, false, 2, CardRank.Two)]
        [TestCase(CardRank.Ace, false, 2, CardRank.None)]
        [TestCase(CardRank.Four, true, 2, CardRank.None)]
        public void GetNextRank_ReturnsRankByStep(
            CardRank rank,
            bool isReversed,
            int step,
            CardRank expected
        )
        {
            Assert.AreEqual(
                expected,
                DaifugoRules.GetNextRank(rank, isReversed, step) ?? CardRank.None
            );
        }

        // 手の中で、その数字として出したカードの枚数（複数枚出しは枚数、階段は 1 枚、ジョーカーだけの手は 0）
        [TestCase("S5", CardRank.Five, 1)]
        [TestCase("S5 H5 JK", CardRank.Five, 3)]
        [TestCase("S4 S5 S6", CardRank.Five, 1)]
        [TestCase("S4 JK S6", CardRank.Five, 1)]
        [TestCase("S6", CardRank.Five, 0)]
        [TestCase("JK", CardRank.Five, 0)]
        public void GetRankCount_CountsCardsOfRank(string play, CardRank rank, int expected)
        {
            Assert.AreEqual(expected, DaifugoRules.GetRankCount(PlayOf(play), rank));
        }

        // 階段革命が有効なら、4 枚以上の階段は革命になる（革命が無効でも起きる。同じ数字の 4 枚は革命が有効な時だけ）
        [TestCase("S4 S5 S6 S7", true, true, true)]
        [TestCase("S4 S5 S6 S7 S8", true, true, true)]
        [TestCase("S4 S5 JK S7", true, true, true)]
        [TestCase("S4 S5 S6", true, true, false)]
        [TestCase("S4 S5 S6 S7", false, true, false)] // 階段革命なし
        [TestCase("S4 S5 S6 S7", true, false, true)] // 階段革命だけ
        [TestCase("S5 H5 D5 C5", true, false, false)] // 階段革命だけなら、同じ数字の 4 枚では起きない
        public void CausesRevolution_StairsRevolution(
            string cards,
            bool isStairsRevolutionEnabled,
            bool isRevolutionEnabled,
            bool expected
        )
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Basic.With(
                isRevolutionEnabled: isRevolutionEnabled,
                isStairsRevolutionEnabled: isStairsRevolutionEnabled
            );

            Assert.AreEqual(expected, DaifugoRules.CausesRevolution(PlayOf(cards), settings));
        }

        // 階段革命が有効でも、同じ数字の 4 枚出しは今までどおり革命になる
        [Test]
        public void CausesRevolution_GroupStillCausesRevolution_WhenStairsRevolutionEnabled()
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Basic.With(
                isRevolutionEnabled: true,
                isStairsRevolutionEnabled: true
            );

            Assert.IsTrue(DaifugoRules.CausesRevolution(PlayOf("S5 H5 D5 C5"), settings));
        }

        // 一揆: 大貧民が同じ数字の 3 枚以上を出すと一揆になる（ジョーカーで補ってもよい。革命が無効なら 4 枚以上でも一揆）
        [TestCase("S5 H5 D5", false, true)]
        [TestCase("S5 H5 JK", false, true)]
        [TestCase("S5 H5 D5 C5", false, true)]
        [TestCase("S5 H5 D5 C5", true, false)] // 革命になる手は、一揆ではなく革命
        [TestCase("S5 H5", false, false)]
        [TestCase("S4 S5 S6", false, false)] // 階段はならない
        [TestCase("S4 S5 S6 S7", false, false)]
        public void CausesUprising_ReturnsTrue_WhenDaihinminPlaysThreeOrMoreOfARank(
            string cards,
            bool isRevolutionEnabled,
            bool expected
        )
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Basic.With(
                isRevolutionEnabled: isRevolutionEnabled,
                isUprisingEnabled: true
            );

            Assert.AreEqual(
                expected,
                DaifugoRules.CausesUprising(PlayOf(cards), settings, DaifugoTitle.Daihinmin)
            );
        }

        // 一揆は、大貧民以外・身分がない時（1 ゲーム目など）・一揆が無効な時には起きない
        [Test]
        public void CausesUprising_ReturnsFalse_WhenNotDaihinminOrDisabled()
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Basic.With(isUprisingEnabled: true);
            CardPlay play = PlayOf("S5 H5 D5");

            Assert.IsFalse(DaifugoRules.CausesUprising(play, settings, DaifugoTitle.Hinmin));
            Assert.IsFalse(DaifugoRules.CausesUprising(play, settings, DaifugoTitle.Daifugo));
            Assert.IsFalse(DaifugoRules.CausesUprising(play, settings, null));
            Assert.IsFalse(
                DaifugoRules.CausesUprising(play, DaifugoRuleSettings.Basic, DaifugoTitle.Daihinmin)
            );
        }

        // 6 戻し: 6 を含む手（ジョーカーで補った 6 も含む。ジョーカーだけの手は含まない）
        [TestCase("S6", true)]
        [TestCase("S6 H6", true)]
        [TestCase("S5 JK S7", true)]
        [TestCase("S7", false)]
        [TestCase("JK", false)]
        public void CausesSixReturn_ReturnsTrue_WhenPlayContainsSix(string cards, bool expected)
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Basic.With(isSixReturnEnabled: true);

            Assert.AreEqual(expected, DaifugoRules.CausesSixReturn(PlayOf(cards), settings));
        }

        // 6 戻しの数字を変えると、その数字で 6 戻しになり、6 ではならない
        [TestCase("SK", true)]
        [TestCase("S6", false)]
        public void CausesSixReturn_UsesSixReturnRanks(string cards, bool expected)
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Basic.With(
                isSixReturnEnabled: true,
                sixReturnRanks: new[] { CardRank.King }
            );

            Assert.AreEqual(expected, DaifugoRules.CausesSixReturn(PlayOf(cards), settings));
        }

        // 複数の数字の枚数は、数字ごとの枚数の合計（階段は数字ごとに 1 枚、複数枚出しはその枚数。同じ数字を重ねて渡しても 1 回だけ数える）
        [TestCase("S4 S5 S6 S7", 2)]
        [TestCase("S7 H7", 2)]
        [TestCase("S4 JK", 2)]
        [TestCase("S5", 0)]
        [TestCase("JK", 0)]
        public void GetRankCount_WithRanks_SumsCountsOfEachRank(string cards, int expected)
        {
            CardRank[] ranks = { CardRank.Four, CardRank.Seven, CardRank.Seven };

            Assert.AreEqual(expected, DaifugoRules.GetRankCount(PlayOf(cards), ranks));
        }

        // 6 戻しは、ルールが有効な時だけ起きる
        [Test]
        public void CausesSixReturn_ReturnsFalse_WhenDisabled()
        {
            Assert.IsTrue(
                DaifugoRules.CausesSixReturn(
                    PlayOf("S6"),
                    DaifugoRuleSettings.Basic.With(isSixReturnEnabled: true)
                )
            );
            Assert.IsFalse(DaifugoRules.CausesSixReturn(PlayOf("S6"), DaifugoRuleSettings.Basic));
        }

        private static readonly DaifugoRuleSettings TenSeal = DaifugoRuleSettings.Basic.With(
            isTenSealEnabled: true
        );

        // 10 封じ: 10 を含む手（ジョーカーで補った 10 も含む。ジョーカーだけの手は含まない）
        [TestCase("S10", true)]
        [TestCase("S10 H10", true)]
        [TestCase("S9 JK SJ", true)]
        [TestCase("S9", false)]
        [TestCase("JK", false)]
        public void CausesTenSeal_ReturnsTrue_WhenPlayContainsTen(string cards, bool expected)
        {
            Assert.AreEqual(expected, DaifugoRules.CausesTenSeal(PlayOf(cards), TenSeal));
        }

        // 10 封じは、ルールが有効な時だけ起きる。数字を変えると、その数字で 10 封じになり、10 ではならない
        [Test]
        public void CausesTenSeal_UsesTenSealRanks_AndReturnsFalse_WhenDisabled()
        {
            DaifugoRuleSettings kingSeal = TenSeal.With(tenSealRanks: new[] { CardRank.King });

            Assert.IsFalse(DaifugoRules.CausesTenSeal(PlayOf("S10"), DaifugoRuleSettings.Basic));
            Assert.IsTrue(DaifugoRules.CausesTenSeal(PlayOf("SK"), kingSeal));
            Assert.IsFalse(DaifugoRules.CausesTenSeal(PlayOf("S10"), kingSeal));
        }

        // 10 封じ中は、一番強い数字（2）とジョーカーを含む手を出せない（それより弱い数字なら出せる）
        [TestCase("S10", "S2", false)]
        [TestCase("S10", "JK", false)]
        [TestCase("S10", "SA", true)]
        [TestCase("S10 H10", "S2 H2", false)]
        [TestCase("S10 H10", "SA JK", false)]
        [TestCase("S10 H10", "SA HA", true)]
        [TestCase("S10 SJ SQ", "SK SA S2", false)]
        [TestCase("S9 S10 SJ", "HJ HQ HK", true)]
        public void CanBeat_TenSealed_RejectsStrongestRankAndJoker(
            string field,
            string play,
            bool expected
        )
        {
            var context = new DaifugoPlayContext(TenSeal, PlayOf(field), isTenSealed: true);

            Assert.AreEqual(expected, DaifugoRules.CanBeat(PlayOf(play), context));
        }

        // 10 封じ中でなければ、2 もジョーカーも出せる
        [Test]
        public void CanBeat_AllowsStrongestRankAndJoker_WhenNotTenSealed()
        {
            var context = new DaifugoPlayContext(TenSeal, PlayOf("S10"));

            Assert.IsTrue(DaifugoRules.CanBeat(PlayOf("S2"), context));
            Assert.IsTrue(DaifugoRules.CanBeat(PlayOf("JK"), context));
        }

        // 強さが逆の時は、一番弱い数字（3）とジョーカーが封じられ、2 は封じられない
        [TestCase("S3", false)]
        [TestCase("JK", false)]
        [TestCase("S9", true)]
        public void CanBeat_TenSealed_RejectsWeakestRank_WhenReversed(string play, bool expected)
        {
            var context = new DaifugoPlayContext(
                TenSeal,
                PlayOf("S10"),
                isStrengthReversed: true,
                isTenSealed: true
            );

            Assert.AreEqual(expected, DaifugoRules.CanBeat(PlayOf(play), context));
            Assert.IsFalse(DaifugoRules.IsTenSealedCard(CardNotation.ParseCards("S2")[0], context));
        }

        // 封じられる数字は、あり得るカードの中で一番強い数字（2 を抜いた山札なら A）
        [Test]
        public void IsTenSealedCard_UsesStrongestRankOfPossibleCards()
        {
            DaifugoRuleSettings settings = TenSeal.With(
                deck: Deck.Create().Where(card => card.Rank != CardRank.Two)
            );
            var context = new DaifugoPlayContext(settings, PlayOf("S10"), isTenSealed: true);

            Assert.IsTrue(DaifugoRules.IsTenSealedCard(CardNotation.ParseCards("SA")[0], context));
            Assert.IsFalse(DaifugoRules.IsTenSealedCard(CardNotation.ParseCards("SK")[0], context));
            Assert.IsTrue(DaifugoRules.IsTenSealedCard(Card.Joker, context));
        }

        private static readonly DaifugoRuleSettings Assassination = DaifugoRuleSettings.Basic.With(
            isAssassinationEnabled: true
        );

        // 暗殺: 2 の上に 3 を出せる（同じ枚数なら組でもよい。ジョーカーで補ってよい）
        [Test]
        public void CanBeat_Assassination_WeakestBeatsStrongest()
        {
            Assert.IsTrue(
                DaifugoRules.CanBeat(
                    PlayOf("S3"),
                    new DaifugoPlayContext(Assassination, PlayOf("S2"))
                )
            );
            Assert.IsTrue(
                DaifugoRules.CanBeat(
                    PlayOf("S3 JK"),
                    new DaifugoPlayContext(Assassination, PlayOf("S2 H2"))
                )
            );
            Assert.IsTrue(
                DaifugoRules.CausesAssassination(
                    PlayOf("S3"),
                    new DaifugoPlayContext(Assassination, PlayOf("S2"))
                )
            );
        }

        // 暗殺は、枚数が違う時・2 以外の上・3 以外の手・ジョーカーだけの手・ルールが無効な時は起きない
        [Test]
        public void CanBeat_DoesNotAssassinate_OtherPlays()
        {
            Assert.IsFalse(
                DaifugoRules.CanBeat(
                    PlayOf("S3"),
                    new DaifugoPlayContext(Assassination, PlayOf("S2 H2"))
                )
            );
            Assert.IsFalse(
                DaifugoRules.CanBeat(
                    PlayOf("S3"),
                    new DaifugoPlayContext(Assassination, PlayOf("SA"))
                )
            );
            Assert.IsFalse(
                DaifugoRules.CanBeat(
                    PlayOf("S4"),
                    new DaifugoPlayContext(Assassination, PlayOf("S2"))
                )
            );
            Assert.IsFalse(
                DaifugoRules.CanBeat(
                    PlayOf("S3"),
                    new DaifugoPlayContext(Assassination, PlayOf("JK"))
                )
            );
            Assert.IsFalse(
                DaifugoRules.CanBeat(
                    PlayOf("S3"),
                    new DaifugoPlayContext(DaifugoRuleSettings.Basic, PlayOf("S2"))
                )
            );
        }

        // 暗殺: 強さが逆の時（革命・11 バック）は、3 の上に 2 を出せる（2 の上の 3 は普通に強いだけで、暗殺ではない）
        [Test]
        public void CanBeat_Assassination_IsReversed_WhenStrengthReversed()
        {
            Assert.IsTrue(
                DaifugoRules.CanBeat(
                    PlayOf("S2"),
                    new DaifugoPlayContext(Assassination, PlayOf("S3"), isStrengthReversed: true)
                )
            );
            Assert.IsFalse(
                DaifugoRules.CausesAssassination(
                    PlayOf("S3"),
                    new DaifugoPlayContext(Assassination, PlayOf("S2"), isStrengthReversed: true)
                )
            );
        }

        // 暗殺でも縛りは守る。数字縛り中と 6 バリア中は暗殺できない
        [Test]
        public void CanBeat_Assassination_FollowsLocksAndSixBarrier()
        {
            Assert.IsFalse(
                DaifugoRules.CanBeat(
                    PlayOf("H3"),
                    new DaifugoPlayContext(
                        Assassination,
                        PlayOf("S2"),
                        lockedSuits: new[] { CardSuit.Spade }
                    )
                )
            );
            Assert.IsFalse(
                DaifugoRules.CanBeat(
                    PlayOf("S3"),
                    new DaifugoPlayContext(Assassination, PlayOf("S2"), lockedRank: CardRank.Two)
                )
            );
            Assert.IsFalse(
                DaifugoRules.CanBeat(
                    PlayOf("S3"),
                    new DaifugoPlayContext(Assassination, PlayOf("S2"), isSixBarrier: true)
                )
            );
        }

        // 暗殺の数字は、山札の一番強い・一番弱い数字で決まる（2 がない山札なら、A に 3 を出せる）
        [Test]
        public void CanBeat_Assassination_UsesStrongestRankOfDeck()
        {
            DaifugoRuleSettings settings = Assassination.With(
                deck: Deck.Create(0).Where(card => card.Rank != CardRank.Two)
            );

            Assert.IsTrue(
                DaifugoRules.CanBeat(PlayOf("S3"), new DaifugoPlayContext(settings, PlayOf("SA")))
            );
        }

        private static readonly DaifugoRuleSettings SixBarrier = DaifugoRuleSettings.Basic.With(
            isSixBarrierEnabled: true
        );

        // 6 バリア: 6 を含む手（ジョーカーで補った 6 も含む。ジョーカーだけの手は含まない）。ルールが有効な時だけ
        [TestCase("S6", true)]
        [TestCase("S6 H6", true)]
        [TestCase("S5 JK S7", true)]
        [TestCase("S7", false)]
        [TestCase("JK", false)]
        public void CausesSixBarrier_ReturnsTrue_WhenPlayContainsSix(string cards, bool expected)
        {
            Assert.AreEqual(expected, DaifugoRules.CausesSixBarrier(PlayOf(cards), SixBarrier));
            Assert.IsFalse(DaifugoRules.CausesSixBarrier(PlayOf(cards), DaifugoRuleSettings.Basic));
        }

        // A 回し: 渡す枚数は手の中の A の枚数（ジョーカーで補った A も含む。ジョーカーだけの手は含まない）。ルールが有効な時だけ
        [TestCase("SA", 1)]
        [TestCase("SA HA", 2)]
        [TestCase("SQ SK JK", 1)]
        [TestCase("SK", 0)]
        [TestCase("JK", 0)]
        public void GetAceRotationCardCount_CountsAces(string cards, int expected)
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Basic.With(
                isAceRotationEnabled: true
            );

            Assert.AreEqual(
                expected,
                DaifugoRules.GetAceRotationCardCount(PlayOf(cards), settings)
            );
            Assert.AreEqual(
                0,
                DaifugoRules.GetAceRotationCardCount(PlayOf(cards), DaifugoRuleSettings.Basic)
            );
        }

        // K 拾い: 取る枚数は手の中の K の枚数（ジョーカーで補った K も含む。ジョーカーだけの手は含まない）。ルールが有効な時だけ
        [TestCase("SK", 1)]
        [TestCase("SK HK", 2)]
        [TestCase("SJ SQ JK", 1)]
        [TestCase("SQ", 0)]
        [TestCase("JK", 0)]
        public void GetKingPickupCardCount_CountsKings(string cards, int expected)
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Basic.With(
                isKingPickupEnabled: true
            );

            Assert.AreEqual(expected, DaifugoRules.GetKingPickupCardCount(PlayOf(cards), settings));
            Assert.AreEqual(
                0,
                DaifugoRules.GetKingPickupCardCount(PlayOf(cards), DaifugoRuleSettings.Basic)
            );
        }

        // 4 爆破: 捨てる枚数は手の中の 4 の枚数（ジョーカーで補った 4 も含む。ジョーカーだけの手は含まない）。ルールが有効な時だけ
        [TestCase("S4", 1)]
        [TestCase("S4 H4", 2)]
        [TestCase("S3 S4 S5", 1)]
        [TestCase("S3 JK S5", 1)]
        [TestCase("S5", 0)]
        [TestCase("JK", 0)]
        public void GetFourBlastCardCount_CountsFours(string cards, int expected)
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Basic.With(isFourBlastEnabled: true);

            Assert.AreEqual(expected, DaifugoRules.GetFourBlastCardCount(PlayOf(cards), settings));
            Assert.AreEqual(
                0,
                DaifugoRules.GetFourBlastCardCount(PlayOf(cards), DaifugoRuleSettings.Basic)
            );
        }

        // 6 バリア中は、スペ 3 返し・砂嵐の効果がないので、強さに関係なくは出せない
        [Test]
        public void CanBeat_IgnoresSpadeThreeReturnAndSandstorm_WhenSixBarrier()
        {
            DaifugoRuleSettings settings = SixBarrier.With(
                isSpadeThreeReturnEnabled: true,
                isSandstormEnabled: true
            );

            Assert.IsTrue(
                DaifugoRules.CanBeat(PlayOf("S3"), new DaifugoPlayContext(settings, PlayOf("JK")))
            );
            Assert.IsFalse(
                DaifugoRules.CanBeat(
                    PlayOf("S3"),
                    new DaifugoPlayContext(settings, PlayOf("JK"), isSixBarrier: true)
                )
            );
            Assert.IsTrue(
                DaifugoRules.CanBeat(
                    PlayOf("S3 H3 D3"),
                    new DaifugoPlayContext(settings, PlayOf("SK HK DK"))
                )
            );
            Assert.IsFalse(
                DaifugoRules.CanBeat(
                    PlayOf("S3 H3 D3"),
                    new DaifugoPlayContext(settings, PlayOf("SK HK DK"), isSixBarrier: true)
                )
            );
        }

        // 6 バリア中は、どのカードで上がっても反則にならない（8 切りの数字・一番強い数字・ジョーカーも）
        [TestCase("S8")]
        [TestCase("S2")]
        [TestCase("JK")]
        public void IsForbiddenFinishPlay_ReturnsFalse_WhenSixBarrier(string play)
        {
            DaifugoRuleSettings settings = SixBarrier.With(
                isEightCutEnabled: true,
                isForbiddenFinishEnabled: true
            );
            var context = new DaifugoPlayContext(settings, PlayOf("S7"), isSixBarrier: true);

            Assert.IsFalse(DaifugoRules.IsForbiddenFinishPlay(PlayOf(play), context));
            Assert.IsTrue(
                DaifugoRules.IsForbiddenFinishPlay(
                    PlayOf(play),
                    new DaifugoPlayContext(settings, PlayOf("S7"))
                )
            );
        }

        private static readonly DaifugoRuleSettings Sandstorm = DaifugoRuleSettings.Basic.With(
            isSandstormEnabled: true
        );

        // 砂嵐: 3 の 3 枚出し（ジョーカーで補ってよい）
        [TestCase("S3 H3 D3", true)]
        [TestCase("S3 H3 JK", true)]
        [TestCase("S3 H3", false)]
        [TestCase("S3 H3 D3 C3", false)]
        [TestCase("S4 H4 D4", false)]
        [TestCase("JK JK JK", false)]
        public void CausesSandstorm_ReturnsTrue_ForThreeThrees(string cards, bool expected)
        {
            Assert.AreEqual(expected, DaifugoRules.CausesSandstorm(PlayOf(cards), Sandstorm));
        }

        // 砂嵐の数字を変えると、その数字の 3 枚出しで砂嵐になる（4・K にすると 3 では起きない）
        [TestCase("S4 H4 D4", true)]
        [TestCase("SK HK JK", true)]
        [TestCase("S3 H3 D3", false)]
        public void CausesSandstorm_UsesSandstormRanks(string cards, bool expected)
        {
            DaifugoRuleSettings settings = Sandstorm.With(
                sandstormRanks: new[] { CardRank.Four, CardRank.King }
            );

            Assert.AreEqual(expected, DaifugoRules.CausesSandstorm(PlayOf(cards), settings));
        }

        // 砂嵐の数字を変えると、場の 3 枚出しには、その数字の 3 枚出しを強さに関係なく出せる
        [Test]
        public void CanBeat_AllowsChangedSandstormRanks_OnAnyThreeCardGroup()
        {
            DaifugoRuleSettings settings = Sandstorm.With(sandstormRanks: new[] { CardRank.Four });

            Assert.IsTrue(
                DaifugoRules.CanBeat(
                    PlayOf("S4 H4 D4"),
                    new DaifugoPlayContext(settings, PlayOf("SA HA DA"))
                )
            );
            Assert.IsFalse(
                DaifugoRules.CanBeat(
                    PlayOf("S3 H3 D3"),
                    new DaifugoPlayContext(settings, PlayOf("SA HA DA"))
                )
            );
        }

        // 砂嵐: 3 枚出しの上には、強さに関係なく出せる（強さが逆の時に、同じ強さの 3 の 3 枚出しの上にも出せる）
        [TestCase(false)]
        [TestCase(true)]
        public void CanBeat_Sandstorm_BeatsAnyGroupOfThree(bool isReversed)
        {
            string field = isReversed ? "C3 JK JK" : "S2 H2 D2";

            Assert.IsTrue(
                DaifugoRules.CanBeat(
                    PlayOf("S3 H3 D3"),
                    ContextOf(field, isReversed, settings: Sandstorm)
                )
            );
            Assert.IsFalse(DaifugoRules.CanBeat(PlayOf("S3 H3 D3"), ContextOf(field, isReversed)));
        }

        // 砂嵐: 3 枚出し以外（枚数違い・階段）の上には出せない。縛りには従う
        [Test]
        public void CanBeat_Sandstorm_FollowsCountTypeAndSuitLock()
        {
            Assert.IsFalse(
                DaifugoRules.CanBeat(PlayOf("S3 H3 D3"), ContextOf("S2 H2", settings: Sandstorm))
            );
            Assert.IsFalse(
                DaifugoRules.CanBeat(PlayOf("S3 H3 D3"), ContextOf("C4 C5 C6", settings: Sandstorm))
            );
            Assert.IsFalse(
                DaifugoRules.CanBeat(
                    PlayOf("S3 H3 D3"),
                    ContextOf("S2 H2 C2", lockedSuits: "SHC", settings: Sandstorm)
                )
            );
            Assert.IsTrue(
                DaifugoRules.CanBeat(
                    PlayOf("S3 H3 C3"),
                    ContextOf("S2 H2 C2", lockedSuits: "SHC", settings: Sandstorm)
                )
            );
        }

        // 砂嵐: 出せる手の列挙にも含まれる
        [Test]
        public void GetLegalPlays_IncludesSandstorm()
        {
            IReadOnlyList<CardPlay> plays = DaifugoRules.GetLegalPlays(
                CardNotation.ParseCards("S3 H3 D3 S4"),
                ContextOf("S2 H2 D2", settings: Sandstorm)
            );

            Assert.AreEqual(1, plays.Count);
            CollectionAssert.AreEqual(CardNotation.ParseCards("S3 H3 D3"), plays[0].Cards);
        }

        // 救急車: 9 の 2 枚出し（ジョーカーで補ってよい）
        [TestCase("S9 H9", true)]
        [TestCase("S9 JK", true)]
        [TestCase("S9", false)]
        [TestCase("S9 H9 D9", false)]
        [TestCase("S8 H8", false)]
        public void CausesAmbulance_ReturnsTrue_ForTwoNines(string cards, bool expected)
        {
            Assert.AreEqual(
                expected,
                DaifugoRules.CausesAmbulance(
                    PlayOf(cards),
                    DaifugoRuleSettings.Basic.With(isAmbulanceEnabled: true)
                )
            );
        }

        // 救急車の数字を変えると、その数字の 2 枚出しで救急車になる（7 にすると 9 では起きない）
        [TestCase("S7 H7", true)]
        [TestCase("S7 JK", true)]
        [TestCase("S9 H9", false)]
        public void CausesAmbulance_UsesAmbulanceRanks(string cards, bool expected)
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Basic.With(
                isAmbulanceEnabled: true,
                ambulanceRanks: new[] { CardRank.Seven }
            );

            Assert.AreEqual(expected, DaifugoRules.CausesAmbulance(PlayOf(cards), settings));
        }

        // 救急車は強さを無視しない（場の 10 の 2 枚出しには出せない）
        [Test]
        public void CanBeat_Ambulance_FollowsStrength()
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Basic.With(isAmbulanceEnabled: true);

            Assert.IsTrue(
                DaifugoRules.CanBeat(PlayOf("S9 H9"), ContextOf("S5 H5", settings: settings))
            );
            Assert.IsFalse(
                DaifugoRules.CanBeat(PlayOf("S9 H9"), ContextOf("S10 H10", settings: settings))
            );
        }

        // 場が流れる手: 8 切り・スペ 3 返し・砂嵐・救急車（それぞれルールが有効な時だけ）
        [Test]
        public void CausesFieldClear_ReturnsTrue_ForFieldClearingPlays()
        {
            DaifugoRuleSettings all = DaifugoRuleSettings.Basic.With(
                isEightCutEnabled: true,
                isSpadeThreeReturnEnabled: true,
                isSandstormEnabled: true,
                isAmbulanceEnabled: true
            );
            DaifugoRuleSettings none = DaifugoRuleSettings.Basic;
            CardPlay joker = PlayOf("JK");

            Assert.IsTrue(DaifugoRules.CausesFieldClear(PlayOf("S8"), null, all));
            Assert.IsTrue(DaifugoRules.CausesFieldClear(PlayOf("S3"), joker, all));
            Assert.IsTrue(DaifugoRules.CausesFieldClear(PlayOf("S3 H3 D3"), null, all));
            Assert.IsTrue(DaifugoRules.CausesFieldClear(PlayOf("S9 H9"), null, all));
            Assert.IsFalse(DaifugoRules.CausesFieldClear(PlayOf("S7"), null, all));
            Assert.IsFalse(DaifugoRules.CausesFieldClear(PlayOf("S8"), null, none));
            Assert.IsFalse(DaifugoRules.CausesFieldClear(PlayOf("S3"), joker, none));
            Assert.IsFalse(DaifugoRules.CausesFieldClear(PlayOf("S3 H3 D3"), null, none));
            Assert.IsFalse(DaifugoRules.CausesFieldClear(PlayOf("S9 H9"), null, none));
        }

        private static readonly DaifugoRuleSettings Emperor = DaifugoRuleSettings.Basic.With(
            isEmperorEnabled: true
        );

        // エンペラー: ルールが有効な時だけ出せる。エンペラーには、より強いエンペラーでだけ返せる
        [Test]
        public void CanBeat_Emperor()
        {
            Assert.IsTrue(
                DaifugoRules.CanBeat(PlayOf("C6 H7 D8 S9"), ContextOf(settings: Emperor))
            );
            Assert.IsFalse(DaifugoRules.CanBeat(PlayOf("C6 H7 D8 S9"), ContextOf()));
            Assert.IsTrue(
                DaifugoRules.CanBeat(
                    PlayOf("C6 H7 D8 S9"),
                    ContextOf("S3 H4 D5 C6", settings: Emperor)
                )
            );
            Assert.IsFalse(
                DaifugoRules.CanBeat(
                    PlayOf("S3 H4 D5 C6"),
                    ContextOf("C6 H7 D8 S9", settings: Emperor)
                )
            );
            Assert.IsTrue(
                DaifugoRules.CanBeat(
                    PlayOf("S3 H4 D5 C6"),
                    ContextOf("C6 H7 D8 S9", isReversed: true, settings: Emperor)
                )
            );
            // 4 枚の階段・4 枚出しには出せない
            Assert.IsFalse(
                DaifugoRules.CanBeat(
                    PlayOf("C6 H7 D8 S9"),
                    ContextOf("S3 S4 S5 S6", settings: Emperor)
                )
            );
            Assert.IsFalse(
                DaifugoRules.CanBeat(
                    PlayOf("C6 H7 D8 S9"),
                    ContextOf("S4 H4 D4 C4", settings: Emperor)
                )
            );
        }

        // エンペラー: 出せる手の列挙に含まれる（ルールが有効な時だけ）
        [Test]
        public void GetLegalPlays_IncludesEmperor_WhenEnabled()
        {
            List<Card> hand = CardNotation.ParseCards("C6 H7 D8 S9 S10");

            IReadOnlyList<CardPlay> emperors = DaifugoRules
                .GetLegalPlays(hand, ContextOf("S3 H4 D5 C6", settings: Emperor))
                .ToList();
            Assert.AreEqual(1, emperors.Count);
            CollectionAssert.AreEqual(CardNotation.ParseCards("C6 H7 D8 S9"), emperors[0].Cards);

            Assert.IsTrue(
                DaifugoRules
                    .GetLegalPlays(hand, ContextOf(settings: Emperor))
                    .Any(play => play.Type == PlayType.Emperor)
            );
            Assert.IsFalse(
                DaifugoRules
                    .GetLegalPlays(hand, ContextOf())
                    .Any(play => play.Type == PlayType.Emperor)
            );
        }

        // エンペラー: ジョーカーで抜けている数字を補った手も、出せる手の列挙に含まれる（補い方ごとに別の手）
        [Test]
        public void GetLegalPlays_IncludesEmperorWithJoker()
        {
            IReadOnlyList<CardPlay> plays = DaifugoRules
                .GetLegalPlays(CardNotation.ParseCards("C6 H7 D8 JK"), ContextOf(settings: Emperor))
                .Where(play => play.Type == PlayType.Emperor)
                .ToList();

            CollectionAssert.AreEquivalent(
                new[] { CardRank.Five, CardRank.Six },
                plays.Select(play => play.LowestRank)
            );
        }

        // エンペラーは縛りにならない
        [Test]
        public void GetNewSuitLock_ReturnsEmpty_ForEmperor()
        {
            DaifugoRuleSettings settings = Emperor.With(isSuitLockEnabled: true);

            Assert.AreEqual(
                0,
                DaifugoRules
                    .GetNewSuitLock(
                        PlayOf("C6 H7 D8 S9"),
                        ContextOf("S3 H4 D5 C6", settings: settings)
                    )
                    .Count
            );
        }

        // エンペラーも、階段と同じく 8 を含んでも 8 切りにならない
        [Test]
        public void CausesEightCut_ReturnsFalse_ForEmperorContainingEight()
        {
            DaifugoRuleSettings settings = Emperor.With(isEightCutEnabled: true);

            Assert.IsFalse(DaifugoRules.CausesEightCut(PlayOf("C6 H7 D8 S9"), settings));
        }

        // 選んだカードの出し方を全て返す（ジョーカーの補い方ごと。今の強さの向きで強い順）
        [Test]
        public void FindPlays_ReturnsAllInterpretations()
        {
            List<Card> cards = CardNotation.ParseCards("S6 S7 JK");

            CollectionAssert.AreEqual(
                new[] { CardRank.Six, CardRank.Five },
                DaifugoRules.FindPlays(cards, ContextOf()).Select(play => play.LowestRank)
            );
            CollectionAssert.AreEqual(
                new[] { CardRank.Five, CardRank.Six },
                DaifugoRules
                    .FindPlays(cards, ContextOf(isReversed: true))
                    .Select(play => play.LowestRank)
            );
            Assert.AreEqual(CardRank.Six, DaifugoRules.FindPlay(cards, ContextOf()).LowestRank);
        }

        // 場に出せない解釈は返さない
        [Test]
        public void FindPlays_ExcludesPlaysThatCannotBeat()
        {
            IReadOnlyList<CardPlay> plays = DaifugoRules.FindPlays(
                CardNotation.ParseCards("S6 S7 JK"),
                ContextOf("H5 H6 H7")
            );

            Assert.AreEqual(1, plays.Count);
            Assert.AreEqual(CardRank.Six, plays[0].LowestRank);
            Assert.AreEqual(
                0,
                DaifugoRules
                    .FindPlays(CardNotation.ParseCards("S6 S7 JK"), ContextOf("H6 H7 H8"))
                    .Count
            );
        }

        // 天変地異になる手札: 10 以下の数字だけ（ジョーカーなし）
        [TestCase("S3 H5 D10", true)]
        [TestCase("S3 H5 DJ", false)]
        [TestCase("S3 H5 JK", false)]
        [TestCase("", false)]
        public void CausesCataclysm_ReturnsTrue_WhenAllCardsAreTenOrLower(
            string hand,
            bool expected
        )
        {
            Assert.AreEqual(
                expected,
                DaifugoRules.CausesCataclysm(
                    CardNotation.ParseCards(hand),
                    DaifugoRuleSettings.Basic.With(isCataclysmEnabled: true)
                )
            );
        }

        // 天変地異の数字を変えると、その数字だけの手札で天変地異になる（3〜5 にすると 10 を含む手札では起きない）
        [TestCase("S3 H4 D5", true)]
        [TestCase("S3 H5 D10", false)]
        public void CausesCataclysm_UsesCataclysmRanks(string hand, bool expected)
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Basic.With(
                isCataclysmEnabled: true,
                cataclysmRanks: new[] { CardRank.Three, CardRank.Four, CardRank.Five }
            );

            Assert.AreEqual(
                expected,
                DaifugoRules.CausesCataclysm(CardNotation.ParseCards(hand), settings)
            );
        }

        // 天変地異が無効なら、10 以下の数字だけの手札でも起きない
        [Test]
        public void CausesCataclysm_ReturnsFalse_WhenDisabled()
        {
            Assert.IsFalse(
                DaifugoRules.CausesCataclysm(
                    CardNotation.ParseCards("S3 H5 D10"),
                    DaifugoRuleSettings.Basic
                )
            );
        }

        // 同じカードが複数ある山札でも、全縛りでは縛られたスートを全て含む必要がある（♠♥ 縛りに♠♠ は出せない）
        [TestCase("S6 S6", false)]
        [TestCase("S6 H6", true)]
        [TestCase("S6 JK", true)]
        public void CanBeat_RequiresAllLockedSuits_WithDuplicateCards(string play, bool expected)
        {
            Assert.AreEqual(
                expected,
                DaifugoRules.CanBeat(PlayOf(play), ContextOf("S5 H5", lockedSuits: "SH"))
            );
        }

        // 同じカードが複数ある山札でも、同じスートの 2 枚出しどうしは縛りになる
        [Test]
        public void GetNewSuitLock_LocksDuplicateSuits()
        {
            CollectionAssert.AreEqual(
                new[] { CardSuit.Spade },
                DaifugoRules.GetNewSuitLock(PlayOf("S6 S6"), ContextOf("S5 S5"))
            );
        }

        // 禁止上がりの一番強い数字は、あり得るカードの中で一番強い数字（強さが逆なら一番弱い数字）
        [TestCase("S7", false, true)]
        [TestCase("S2", false, false)] // 山札にない 2 は関係ない
        [TestCase("S4", true, true)]
        [TestCase("S3", true, false)]
        public void IsForbiddenFinishCard_UsesStrongestRankInDeck(
            string card,
            bool isReversed,
            bool expected
        )
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Basic.With(
                isForbiddenFinishEnabled: true,
                deck: CardNotation.ParseCards("S4 H4 S5 S6 S7 H7")
            );

            Assert.AreEqual(
                expected,
                DaifugoRules.IsForbiddenFinishCard(Card.Parse(card), isReversed, settings)
            );
        }

        // 同じカードが複数ある場合、同じ数字の組は同じカードを区別せず、同じ組み合わせは 1 回だけ返す
        // （♠5 2 枚と♥5 1 枚なら、♠5 / ♠5 ♠5 / ♥5 / ♠5 ♥5 / ♠5 ♠5 ♥5 の 5 通り）
        [Test]
        public void GetLegalPlays_ReturnsEachGroupOnce_WithDuplicateCards()
        {
            IReadOnlyList<CardPlay> plays = DaifugoRules.GetLegalPlays(
                CardNotation.ParseCards("S5 S5 H5"),
                new DaifugoPlayContext(DaifugoRuleSettings.Basic)
            );

            Assert.AreEqual(5, plays.Count);
            Assert.AreEqual(
                plays.Count,
                plays.Select(play => CardNotation.Format(play.Cards)).Distinct().Count()
            );
        }

        // 同じ数字のカードがとても多い手札でも、組み合わせを列挙できる
        // （♠3 ♥3 ♦3 ♣3 を 4 枚ずつ、計 16 枚。カードごとに 0〜4 枚を選ぶので 5^4 - 1 = 624 通り。
        // 1 枚ずつ区別すると 2^16 - 1 = 65535 通りになる。テストの時間を抑えるため、枚数は少なめにしている）
        [Test]
        public void GetLegalPlays_HandlesManySameRankCards()
        {
            List<Card> hand = CardNotation.ParseCards("S3 H3 D3 C3").Repeat(4);

            IReadOnlyList<CardPlay> plays = DaifugoRules.GetLegalPlays(
                hand,
                new DaifugoPlayContext(DaifugoRuleSettings.Basic)
            );

            Assert.AreEqual(624, plays.Count);
        }

        private static readonly DaifugoRuleSettings EightCutCounters =
            DaifugoRuleSettings.Basic.With(
                isEightCutEnabled: true,
                isFourStopEnabled: true,
                isSevenCounterEnabled: true
            );

        // 4 止めで出す枚数は、出た 8 の枚数の 2 倍（8 切りでない手（8 を含む階段など）は 0）
        [TestCase("S8", 2)]
        [TestCase("S8 H8", 4)]
        [TestCase("S8 JK", 4)]
        [TestCase("S7 S8 S9", 0)]
        [TestCase("S9", 0)]
        public void GetFourStopCardCount_IsTwiceTheEights(string eightCut, int expected)
        {
            Assert.AreEqual(
                expected,
                DaifugoRules.GetFourStopCardCount(PlayOf(eightCut), EightCutCounters)
            );
        }

        // 効果を起こすのに要る最小の枚数: 砂嵐は 3 枚、救急車は 2 枚、4 止めは 2 枚（8 が 1 枚の時）、それ以外は 1 枚
        [TestCase(DaifugoActionEvent.Sandstorm, 3)]
        [TestCase(DaifugoActionEvent.Ambulance, 2)]
        [TestCase(DaifugoActionEvent.FourStop, 2)]
        [TestCase(DaifugoActionEvent.EightCut, 1)]
        [TestCase(DaifugoActionEvent.NineReverse, 1)]
        [TestCase(DaifugoActionEvent.SpadeThreeReturn, 1)]
        public void GetRequiredCardCount_IsMinimumCardCountForEffect(
            DaifugoActionEvent effect,
            int expected
        )
        {
            Assert.AreEqual(expected, DaifugoRules.GetRequiredCardCount(effect));
        }

        // 最小の枚数は、実際の判定と同じ（ジョーカーで補った手でも起き、1 枚少ないと起きない）
        [Test]
        public void GetRequiredCardCount_MatchesEffectChecks()
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Basic.With(
                isSandstormEnabled: true,
                isAmbulanceEnabled: true
            );
            Assert.AreEqual(2, DaifugoRules.GetRequiredCardCount(DaifugoActionEvent.Ambulance));
            Assert.IsTrue(DaifugoRules.CausesAmbulance(PlayOf("S9 JK"), settings));
            Assert.IsFalse(DaifugoRules.CausesAmbulance(PlayOf("S9"), settings));
            Assert.IsTrue(DaifugoRules.CausesSandstorm(PlayOf("S3 H3 JK"), settings));
            Assert.IsFalse(DaifugoRules.CausesSandstorm(PlayOf("S3 H3"), settings));
            Assert.AreEqual(
                DaifugoRules.GetRequiredCardCount(DaifugoActionEvent.FourStop),
                DaifugoRules.GetFourStopCardCount(PlayOf("S8"), EightCutCounters)
            );
        }

        // 4 止め: 8 の枚数の 2 倍の 4（ジョーカーで補ってよい）。枚数が違う・4 以外・ジョーカーだけは 4 止めにならない
        [TestCase("S8", "S4 H4", true)]
        [TestCase("S8", "S4 JK", true)]
        [TestCase("S8", "S4", false)]
        [TestCase("S8", "S4 H4 D4", false)]
        [TestCase("S8", "S5 H5", false)]
        [TestCase("S8", "JK JK", false)]
        [TestCase("S8 H8", "S4 H4 D4 C4", true)]
        [TestCase("S8 H8", "S4 H4", false)]
        [TestCase("S9", "S4 H4", false)]
        public void IsFourStop_RequiresTwiceTheEightsOfFours(
            string eightCut,
            string counter,
            bool expected
        )
        {
            Assert.AreEqual(
                expected,
                DaifugoRules.IsFourStop(PlayOf(counter), PlayOf(eightCut), EightCutCounters)
            );
        }

        // 4 止めの数字を変えると、その数字で 4 止めになる。4 止め・8 切りが無効なら 4 止めにならない
        [Test]
        public void IsFourStop_UsesFourStopRanks_AndRequiresRules()
        {
            DaifugoRuleSettings fiveStop = EightCutCounters.With(
                fourStopRanks: new[] { CardRank.Five }
            );
            Assert.IsTrue(DaifugoRules.IsFourStop(PlayOf("S5 H5"), PlayOf("S8"), fiveStop));
            Assert.IsFalse(DaifugoRules.IsFourStop(PlayOf("S4 H4"), PlayOf("S8"), fiveStop));
            Assert.IsFalse(
                DaifugoRules.IsFourStop(
                    PlayOf("S4 H4"),
                    PlayOf("S8"),
                    EightCutCounters.With(isFourStopEnabled: false)
                )
            );
            Assert.IsFalse(
                DaifugoRules.IsFourStop(
                    PlayOf("S4 H4"),
                    PlayOf("S8"),
                    EightCutCounters.With(isEightCutEnabled: false)
                )
            );
        }

        // 7 カウンター: ♦7 を 1 枚（8 の枚数に関係ない）。他の 7 は 7 カウンターにならない。カードは SevenCounterCards で変えられる
        [TestCase("S8", "D7", true)]
        [TestCase("S8 H8", "D7", true)]
        [TestCase("S8", "H7", false)]
        [TestCase("S8", "D7 H7", false)]
        [TestCase("S9", "D7", false)]
        public void IsSevenCounter_RequiresDiamondSeven(
            string eightCut,
            string counter,
            bool expected
        )
        {
            Assert.AreEqual(
                expected,
                DaifugoRules.IsSevenCounter(PlayOf(counter), PlayOf(eightCut), EightCutCounters)
            );
        }

        [Test]
        public void IsSevenCounter_UsesSevenCounterCards_AndRequiresRule()
        {
            DaifugoRuleSettings heartFive = EightCutCounters.With(
                sevenCounterCards: CardNotation.ParseCards("H5")
            );
            Assert.IsTrue(DaifugoRules.IsSevenCounter(PlayOf("H5"), PlayOf("S8"), heartFive));
            Assert.IsFalse(DaifugoRules.IsSevenCounter(PlayOf("D7"), PlayOf("S8"), heartFive));
            Assert.IsFalse(
                DaifugoRules.IsSevenCounter(
                    PlayOf("D7"),
                    PlayOf("S8"),
                    EightCutCounters.With(isSevenCounterEnabled: false)
                )
            );
        }

        // 返せる手: 4 止め（ジョーカーはなるべく使わない）、7 カウンターの順。返せなければ空
        [TestCase("S4 H4 D4 D7 SK", "S8", "S4 H4|D7")]
        [TestCase("S4 JK D7", "S8", "S4 JK|D7")]
        [TestCase("S4 H4", "S8 H8", "")]
        [TestCase("JK JK H7", "S8", "")]
        [TestCase("S4 H4 D7", "S9", "")]
        public void GetEightCutCounters_ListsFourStopsThenSevenCounters(
            string hand,
            string eightCut,
            string expected
        )
        {
            IReadOnlyList<CardPlay> counters = DaifugoRules.GetEightCutCounters(
                CardNotation.ParseCards(hand),
                PlayOf(eightCut),
                EightCutCounters
            );

            Assert.AreEqual(
                expected,
                string.Join("|", counters.Select(counter => CardNotation.Format(counter.Cards)))
            );
        }

        // 選んだカードが 4 止め・7 カウンターになる場合は、その出し方を返す
        [Test]
        public void FindEightCutCounter_ReturnsCounterPlay()
        {
            Assert.AreEqual(
                PlayType.Group,
                DaifugoRules
                    .FindEightCutCounter(
                        CardNotation.ParseCards("H4 JK"),
                        PlayOf("S8"),
                        EightCutCounters
                    )
                    .Type
            );
            Assert.IsNotNull(
                DaifugoRules.FindEightCutCounter(
                    CardNotation.ParseCards("D7"),
                    PlayOf("S8"),
                    EightCutCounters
                )
            );
            Assert.IsNull(
                DaifugoRules.FindEightCutCounter(
                    CardNotation.ParseCards("S4 H5"),
                    PlayOf("S8"),
                    EightCutCounters
                )
            );
        }

        private static readonly DaifugoRuleSettings TenReturnSettings =
            DaifugoRuleSettings.Basic.With(isEightCutEnabled: true, isTenReturnEnabled: true);

        // 10 返し: 出た 8 と同じスートの 10 を同じ枚数。ジョーカーで補ってよく、8 の代わりのジョーカーの分はどのスートでもよい
        [TestCase("S10", "S8", true)]
        [TestCase("H10", "S8", false)]
        [TestCase("JK", "S8", false)]
        [TestCase("S10 H10", "S8", false)]
        [TestCase("S10 H10", "H8 S8", true)]
        [TestCase("S10 D10", "S8 H8", false)]
        [TestCase("S10 JK", "S8 H8", true)]
        [TestCase("D10 H10", "S8 JK", false)]
        [TestCase("S10 D10", "S8 JK", true)]
        [TestCase("S10", "S7 S8 S9", false)] // 8 を含む階段は 8 切りにならない
        [TestCase("S10", "S9", false)]
        public void IsTenReturn_RequiresTensOfSameSuits(
            string counter,
            string eightCut,
            bool expected
        )
        {
            Assert.AreEqual(
                expected,
                DaifugoRules.IsTenReturn(PlayOf(counter), PlayOf(eightCut), TenReturnSettings)
            );
        }

        // 10 返しの数字は TenReturnRanks で変えられる。ルールがなしなら返せない
        [Test]
        public void IsTenReturn_UsesTenReturnRanks_AndRequiresRule()
        {
            DaifugoRuleSettings jackReturn = TenReturnSettings.With(
                tenReturnRanks: new[] { CardRank.Jack }
            );

            Assert.IsTrue(DaifugoRules.IsTenReturn(PlayOf("SJ"), PlayOf("S8"), jackReturn));
            Assert.IsFalse(DaifugoRules.IsTenReturn(PlayOf("S10"), PlayOf("S8"), jackReturn));
            Assert.IsFalse(
                DaifugoRules.IsTenReturn(
                    PlayOf("S10"),
                    PlayOf("S8"),
                    TenReturnSettings.With(isTenReturnEnabled: false)
                )
            );
        }

        // 10 返しの返せる手: 同じスートの 10 を使い、足りない分だけジョーカーで補う（ジョーカーだけでは返せない）。返せなければ空
        [TestCase("H10 S10 D10", "S8", "S10")]
        [TestCase("H10 JK", "S8", "")]
        [TestCase("H10 S10 C10", "S8 H8", "S10 H10")]
        [TestCase("S10 JK", "S8 H8", "S10 JK")]
        [TestCase("D10 C10 S10", "S8 JK", "S10 D10")]
        [TestCase("H10 D10", "S8 H8", "")]
        [TestCase("S10", "S9", "")]
        public void GetEightCutCounters_ListsTenReturns(
            string hand,
            string eightCut,
            string expected
        )
        {
            IReadOnlyList<CardPlay> counters = DaifugoRules.GetEightCutCounters(
                CardNotation.ParseCards(hand),
                PlayOf(eightCut),
                TenReturnSettings
            );

            Assert.AreEqual(
                expected,
                string.Join("|", counters.Select(counter => CardNotation.Format(counter.Cards)))
            );
        }

        // 選んだカードが 10 返しになる場合は、その出し方を返す
        [Test]
        public void FindEightCutCounter_ReturnsTenReturn()
        {
            Assert.IsNotNull(
                DaifugoRules.FindEightCutCounter(
                    CardNotation.ParseCards("S10"),
                    PlayOf("S8"),
                    TenReturnSettings
                )
            );
            Assert.IsNull(
                DaifugoRules.FindEightCutCounter(
                    CardNotation.ParseCards("H10"),
                    PlayOf("S8"),
                    TenReturnSettings
                )
            );
        }

        // 偶奇: A = 1、2 = 2、J = 11、Q = 12、K = 13 として数える
        [TestCase(CardRank.Ace, DaifugoParity.Odd)]
        [TestCase(CardRank.Two, DaifugoParity.Even)]
        [TestCase(CardRank.Three, DaifugoParity.Odd)]
        [TestCase(CardRank.Ten, DaifugoParity.Even)]
        [TestCase(CardRank.Jack, DaifugoParity.Odd)]
        [TestCase(CardRank.Queen, DaifugoParity.Even)]
        [TestCase(CardRank.King, DaifugoParity.Odd)]
        public void GetParity_ReturnsParityOfNumber(CardRank rank, DaifugoParity expected)
        {
            Assert.AreEqual(expected, DaifugoRules.GetParity(rank));
        }

        // 偶奇場: 場が空の時は、場に合う数字の組とジョーカーだけの手を出せる。階段は出せない
        [TestCase("S3", DaifugoParity.Odd, true)]
        [TestCase("S3", DaifugoParity.Even, false)]
        [TestCase("S4 H4", DaifugoParity.Even, true)]
        [TestCase("S4 JK", DaifugoParity.Even, true)]
        [TestCase("S4 JK", DaifugoParity.Odd, false)]
        [TestCase("JK", DaifugoParity.Odd, true)]
        [TestCase("JK JK", DaifugoParity.Even, true)]
        [TestCase("S3 S4 S5", DaifugoParity.Odd, false)]
        public void FindPlay_FollowsFieldParity(string cards, DaifugoParity parity, bool expected)
        {
            var context = new DaifugoPlayContext(
                DaifugoRuleSettings.Default.With(isParityFieldEnabled: true),
                fieldParity: parity
            );

            Assert.AreEqual(
                expected,
                DaifugoRules.FindPlay(CardNotation.ParseCards(cards), context) != null
            );
        }

        // 偶奇場: 偶数の場でも、スペ 3 返しはできる。場に合わない強いカードは出せない
        [Test]
        public void CanBeat_AllowsSpadeThreeReturn_OnEvenField()
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Default.With(
                isParityFieldEnabled: true
            );
            CardPlay joker = PlayAnalyzer.Analyze(CardNotation.ParseCards("JK"))[0];
            CardPlay six = PlayAnalyzer.Analyze(CardNotation.ParseCards("S6"))[0];
            var jokerContext = new DaifugoPlayContext(
                settings,
                joker,
                fieldParity: DaifugoParity.Even
            );
            var sixContext = new DaifugoPlayContext(settings, six, fieldParity: DaifugoParity.Even);

            Assert.IsNotNull(DaifugoRules.FindPlay(CardNotation.ParseCards("S3"), jokerContext));
            Assert.IsNull(DaifugoRules.FindPlay(CardNotation.ParseCards("SA"), sixContext));
            Assert.IsNotNull(DaifugoRules.FindPlay(CardNotation.ParseCards("S2"), sixContext));
        }

        private static readonly DaifugoRuleSettings ColorLock = DaifugoRuleSettings.Basic.With(
            isColorLockEnabled: true
        );

        // 色縛りの状況を作る（lockedColors は "BR" のような文字。B = 黒、R = 赤）
        private static DaifugoPlayContext ColorLockContextOf(string field, string lockedColors)
        {
            return new DaifugoPlayContext(
                ColorLock,
                PlayOf(field),
                lockedColors: lockedColors
                    .Select(letter => letter == 'B' ? CardColor.Black : CardColor.Red)
                    .ToList()
            );
        }

        private static string FormatColors(IEnumerable<CardColor> colors)
        {
            return string.Concat(colors.Select(color => color.ToString()[0]));
        }

        // スートの色は、♠♣ が黒、♥♦ が赤。ジョーカーには色がない
        [Test]
        public void GetColor_ReturnsBlackOrRed()
        {
            Assert.AreEqual(CardColor.Black, DaifugoRules.GetColor(CardSuit.Spade));
            Assert.AreEqual(CardColor.Black, DaifugoRules.GetColor(CardSuit.Club));
            Assert.AreEqual(CardColor.Red, DaifugoRules.GetColor(CardSuit.Heart));
            Assert.AreEqual(CardColor.Red, DaifugoRules.GetColor(CardSuit.Diamond));
            Assert.Throws<System.ArgumentException>(() => DaifugoRules.GetColor(CardSuit.Joker));
        }

        // 色縛りになるのは、同じ色の階段どうしか、ジョーカーを含まない複数枚出しどうしで色の組み合わせが同じ場合
        [TestCase("S5", "C6", "B")]
        [TestCase("H5", "D6", "R")]
        [TestCase("S5", "H6", "")]
        [TestCase("S5 H5", "C6 D6", "BR")]
        [TestCase("H5 S5", "D6 C6", "BR")]
        [TestCase("S5 C5", "S6 H6", "")]
        [TestCase("H5 D5", "H6 D6", "RR")]
        [TestCase("S5 H5", "C6 JK", "")] // ジョーカーを含む手では縛りにならない
        [TestCase("S5 JK", "C6 D6", "")]
        [TestCase("S3 S4 S5", "C6 C7 C8", "B")]
        [TestCase("S3 S4 S5", "C6 JK C8", "B")] // 階段はジョーカーを含んでも色が決まる
        [TestCase("S3 S4 S5", "H6 H7 H8", "")]
        [TestCase("S3 H4 D5 C6", "S7 H8 D9 C10", "")] // エンペラーは縛りにならない
        public void GetNewColorLock_ReturnsColors_WhenSameColors(
            string field,
            string play,
            string expected
        )
        {
            DaifugoPlayContext context = new DaifugoPlayContext(
                ColorLock.With(isEmperorEnabled: true),
                PlayAnalyzer.Analyze(CardNotation.ParseCards(field)).Last()
            );

            Assert.AreEqual(
                expected,
                FormatColors(
                    DaifugoRules.GetNewColorLock(
                        PlayAnalyzer.Analyze(CardNotation.ParseCards(play)).Last(),
                        context
                    )
                )
            );
        }

        // 色縛り中は、縛られた色の組み合わせと同じ手しか出せない（足りない色はジョーカーで補える。階段は補えない）
        [TestCase("C5", "B", "S6", true)]
        [TestCase("C5", "B", "H6", false)]
        [TestCase("C5", "B", "JK", true)]
        [TestCase("S5 H5", "BR", "C6 D6", true)]
        [TestCase("S5 H5", "BR", "S6 C6", false)]
        [TestCase("S5 H5", "BR", "H6 D6", false)]
        [TestCase("S5 H5", "BR", "D6 JK", true)]
        [TestCase("H5 D5", "RR", "H6 JK", true)]
        [TestCase("H5 D5", "RR", "S6 JK", false)]
        [TestCase("S3 S4 S5", "B", "C6 C7 C8", true)]
        [TestCase("S3 S4 S5", "B", "H6 H7 H8", false)]
        public void CanBeat_RequiresLockedColors(
            string field,
            string lockedColors,
            string play,
            bool expected
        )
        {
            Assert.AreEqual(
                expected,
                DaifugoRules.CanBeat(PlayOf(play), ColorLockContextOf(field, lockedColors))
            );
        }

        // 新しく縛りが始まるか: スートで縛られている時は始まらない。色縛りだけ有効なら、色が同じ時に始まる
        [Test]
        public void StartsLock_ChecksSuitAndColorLock()
        {
            DaifugoPlayContext colorContext = new DaifugoPlayContext(ColorLock, PlayOf("S5"));
            DaifugoPlayContext suitLocked = new DaifugoPlayContext(
                ColorLock.With(isSuitLockEnabled: true),
                PlayOf("S5"),
                lockedSuits: new[] { CardSuit.Spade }
            );

            Assert.IsTrue(DaifugoRules.StartsLock(PlayOf("C6"), colorContext));
            Assert.IsFalse(DaifugoRules.StartsLock(PlayOf("H6"), colorContext));
            Assert.IsFalse(
                DaifugoRules.StartsLock(
                    PlayOf("C6"),
                    new DaifugoPlayContext(DaifugoRuleSettings.Basic, PlayOf("S5"))
                )
            );
            Assert.IsFalse(DaifugoRules.StartsLock(PlayOf("S6"), suitLocked));
        }

        // ジョーカー請求で請求する枚数は、4 の枚数（ジョーカーで補った 4 も数える。無効なら 0）
        [TestCase("S4", 1)]
        [TestCase("S4 H4", 2)]
        [TestCase("S4 JK", 2)]
        [TestCase("S5", 0)]
        [TestCase("S3 S4 S5", 1)]
        public void GetJokerClaimCardCount_CountsFours(string play, int expected)
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Basic.With(
                isJokerClaimEnabled: true
            );

            Assert.AreEqual(expected, DaifugoRules.GetJokerClaimCardCount(PlayOf(play), settings));
            Assert.AreEqual(
                0,
                DaifugoRules.GetJokerClaimCardCount(PlayOf(play), DaifugoRuleSettings.Basic)
            );
        }
    }
}
