using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Zizo.Daifugo.Tests
{
    public class DaifugoRuleSettingsTests
    {
        // 既定の設定は 4 人、ジョーカー 1 枚
        [Test]
        public void Default_IsFourPlayersAndOneJoker()
        {
            Assert.AreEqual(4, DaifugoRuleSettings.Default.PlayerCount);
            Assert.AreEqual(1, DaifugoRuleSettings.Default.DeckCards.Count(card => card.IsJoker));
            Assert.AreEqual(53, DaifugoRuleSettings.Default.DeckCards.Count);
        }

        // 人数は 2 人（MinPlayerCount）以上
        [Test]
        public void Constructor_Throws_WhenPlayerCountIsTooSmall()
        {
            Assert.AreEqual(2, DaifugoRuleSettings.MinPlayerCount);
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                DaifugoRuleSettings.Default.With(playerCount: 1)
            );
            Assert.DoesNotThrow(() => DaifugoRuleSettings.Default.With(playerCount: 2));
        }

        // 人数は山札の枚数まで（全員に 1 枚以上配れる）
        [Test]
        public void Constructor_Throws_WhenPlayerCountExceedsDeckCardCount()
        {
            Assert.DoesNotThrow(() => DaifugoRuleSettings.Default.With(playerCount: 53));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                DaifugoRuleSettings.Default.With(playerCount: 54)
            );
        }

        // With() は指定した項目だけを変えた設定を作り、元の設定は変わらない
        [Test]
        public void With_ChangesOnlySpecifiedValues()
        {
            DaifugoRuleSettings original = DaifugoRuleSettings.Default.With(playerCount: 4);

            DaifugoRuleSettings changedPlayerCount = original.With(playerCount: 5);
            DaifugoRuleSettings changedJokerCount = original.With(deck: Deck.Create(2));

            Assert.AreEqual(5, changedPlayerCount.PlayerCount);
            Assert.AreEqual(1, changedPlayerCount.DeckCards.Count(card => card.IsJoker));
            Assert.AreEqual(4, changedJokerCount.PlayerCount);
            Assert.AreEqual(2, changedJokerCount.DeckCards.Count(card => card.IsJoker));
            Assert.AreEqual(4, original.PlayerCount);
            Assert.AreEqual(1, original.DeckCards.Count(card => card.IsJoker));
        }

        // 既定の設定では、階段・特殊ルールは全てあり（片縛りだけなし）、パスしたら場が流れるまで出せない、
        // 1 ゲーム目は♦3、2 ゲーム目以降は大貧民から。コンストラクタ（人数とジョーカーの枚数だけ）で作った場合も同じ
        [Test]
        public void Default_EnablesAllRules()
        {
            foreach (
                DaifugoRuleSettings settings in new[]
                {
                    DaifugoRuleSettings.Default,
                    DaifugoRuleSettings.Default.With(playerCount: 5, deck: Deck.Create(2)),
                }
            )
            {
                Assert.IsTrue(settings.IsStairsEnabled);
                Assert.IsTrue(settings.IsEightCutEnabled);
                Assert.IsTrue(settings.IsRevolutionEnabled);
                Assert.IsTrue(settings.IsSuitLockEnabled);
                Assert.IsTrue(settings.IsElevenBackEnabled);
                Assert.IsTrue(settings.IsSpadeThreeReturnEnabled);
                Assert.IsTrue(settings.IsDaifugoFallEnabled);
                Assert.IsTrue(settings.IsForbiddenFinishEnabled);
                Assert.IsFalse(settings.IsPartialSuitLockEnabled);
                Assert.IsTrue(settings.IsPassLockoutEnabled);
                Assert.AreEqual(DaifugoFirstGameStart.StartCardHolder, settings.FirstGameStart);
                Assert.AreEqual(Card.Parse("D3"), settings.StartCard);
                Assert.AreEqual(DaifugoNextGameStart.Daihinmin, settings.NextGameStart);
            }
        }

        // 基本ルールだけの設定は、階段ありで特殊ルールは全てなし、パスしても次の手番で出せる。最初の手番の決め方は既定と同じ
        [Test]
        public void Basic_DisablesSpecialRules()
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Basic;

            Assert.AreEqual(4, settings.PlayerCount);
            Assert.AreEqual(1, settings.DeckCards.Count(card => card.IsJoker));
            Assert.IsTrue(settings.IsStairsEnabled);
            Assert.IsFalse(settings.IsEightCutEnabled);
            Assert.IsFalse(settings.IsRevolutionEnabled);
            Assert.IsFalse(settings.IsSuitLockEnabled);
            Assert.IsFalse(settings.IsElevenBackEnabled);
            Assert.IsFalse(settings.IsSpadeThreeReturnEnabled);
            Assert.IsFalse(settings.IsDaifugoFallEnabled);
            Assert.IsFalse(settings.IsForbiddenFinishEnabled);
            Assert.IsFalse(settings.IsPartialSuitLockEnabled);
            Assert.IsFalse(settings.IsPassLockoutEnabled);
            Assert.AreEqual(DaifugoFirstGameStart.StartCardHolder, settings.FirstGameStart);
            Assert.AreEqual(Card.Parse("D3"), settings.StartCard);
            Assert.AreEqual(DaifugoNextGameStart.Daihinmin, settings.NextGameStart);
        }

        // With() で片縛り・パスしたら出せないルール・最初の手番の決め方を、それぞれ変えられる（他の項目は変わらない）
        [Test]
        public void With_ChangesPassLockoutPartialSuitLockAndStartRules()
        {
            DaifugoRuleSettings original = DaifugoRuleSettings.Default;

            DaifugoRuleSettings partial = original.With(isPartialSuitLockEnabled: true);
            DaifugoRuleSettings noLockout = original.With(isPassLockoutEnabled: false);
            DaifugoRuleSettings clubThree = original.With(startCard: Card.Parse("C3"));
            DaifugoRuleSettings random = original.With(
                firstGameStart: DaifugoFirstGameStart.Random
            );
            DaifugoRuleSettings daifugoStart = original.With(
                nextGameStart: DaifugoNextGameStart.Daifugo
            );

            Assert.IsTrue(partial.IsPartialSuitLockEnabled);
            Assert.IsTrue(partial.IsPassLockoutEnabled);
            Assert.IsFalse(noLockout.IsPassLockoutEnabled);
            Assert.IsFalse(noLockout.IsPartialSuitLockEnabled);
            Assert.AreEqual(Card.Parse("C3"), clubThree.StartCard);
            Assert.AreEqual(DaifugoFirstGameStart.StartCardHolder, clubThree.FirstGameStart);
            Assert.AreEqual(DaifugoFirstGameStart.Random, random.FirstGameStart);
            Assert.AreEqual(Card.Parse("D3"), random.StartCard);
            Assert.AreEqual(DaifugoNextGameStart.Daihinmin, clubThree.NextGameStart);
            Assert.AreEqual(DaifugoNextGameStart.Daifugo, daifugoStart.NextGameStart);
            Assert.AreEqual(DaifugoFirstGameStart.StartCardHolder, daifugoStart.FirstGameStart);
            Assert.IsFalse(original.IsPartialSuitLockEnabled);
            Assert.IsTrue(original.IsPassLockoutEnabled);
        }

        // With() で 8 切りの有無だけを変えられる
        [Test]
        public void With_ChangesEightCut()
        {
            DaifugoRuleSettings original = DaifugoRuleSettings.Basic.With(
                playerCount: 5,
                deck: Deck.Create(2)
            );

            DaifugoRuleSettings changed = original.With(isEightCutEnabled: true);

            Assert.IsTrue(changed.IsEightCutEnabled);
            Assert.AreEqual(5, changed.PlayerCount);
            Assert.AreEqual(2, changed.DeckCards.Count(card => card.IsJoker));
            Assert.IsFalse(original.IsEightCutEnabled);
            Assert.IsTrue(changed.With(playerCount: 4).IsEightCutEnabled);
        }

        // 既定の設定では革命はあり。With() で革命の有無だけを変えられる
        [Test]
        public void With_ChangesRevolution()
        {
            DaifugoRuleSettings original = DaifugoRuleSettings.Basic.With(
                playerCount: 5,
                deck: Deck.Create(2),
                isEightCutEnabled: true
            );

            DaifugoRuleSettings changed = original.With(isRevolutionEnabled: true);

            Assert.IsTrue(DaifugoRuleSettings.Default.IsRevolutionEnabled);
            Assert.IsTrue(changed.IsRevolutionEnabled);
            Assert.IsTrue(changed.IsEightCutEnabled);
            Assert.AreEqual(5, changed.PlayerCount);
            Assert.IsFalse(original.IsRevolutionEnabled);
        }

        // 既定の設定では縛りはあり。With() で縛りの有無だけを変えられる
        [Test]
        public void With_ChangesSuitLock()
        {
            DaifugoRuleSettings original = DaifugoRuleSettings.Basic.With(
                playerCount: 5,
                deck: Deck.Create(2),
                isRevolutionEnabled: true
            );

            DaifugoRuleSettings changed = original.With(isSuitLockEnabled: true);

            Assert.IsTrue(DaifugoRuleSettings.Default.IsSuitLockEnabled);
            Assert.IsTrue(changed.IsSuitLockEnabled);
            Assert.IsTrue(changed.IsRevolutionEnabled);
            Assert.AreEqual(5, changed.PlayerCount);
            Assert.IsFalse(original.IsSuitLockEnabled);
        }

        // 既定の設定では 11 バックはあり。With() で 11 バックの有無だけを変えられる
        [Test]
        public void With_ChangesElevenBack()
        {
            DaifugoRuleSettings original = DaifugoRuleSettings.Basic.With(
                playerCount: 5,
                deck: Deck.Create(2),
                isSuitLockEnabled: true
            );

            DaifugoRuleSettings changed = original.With(isElevenBackEnabled: true);

            Assert.IsTrue(DaifugoRuleSettings.Default.IsElevenBackEnabled);
            Assert.IsTrue(changed.IsElevenBackEnabled);
            Assert.IsTrue(changed.IsSuitLockEnabled);
            Assert.AreEqual(5, changed.PlayerCount);
            Assert.IsFalse(original.IsElevenBackEnabled);
        }

        // 既定の設定では階段あり。With() で階段の有無だけを変えられる
        [Test]
        public void With_ChangesStairs()
        {
            DaifugoRuleSettings original = DaifugoRuleSettings.Basic.With(
                playerCount: 5,
                deck: Deck.Create(2),
                isEightCutEnabled: true
            );

            DaifugoRuleSettings changed = original.With(isStairsEnabled: false);

            Assert.IsTrue(DaifugoRuleSettings.Default.IsStairsEnabled);
            Assert.IsTrue(original.IsStairsEnabled);
            Assert.IsFalse(changed.IsStairsEnabled);
            Assert.IsTrue(changed.IsEightCutEnabled);
            Assert.AreEqual(5, changed.PlayerCount);
        }

        // With() でスペ 3 返しの有無だけを変えられる
        [Test]
        public void With_ChangesSpadeThreeReturn()
        {
            DaifugoRuleSettings original = DaifugoRuleSettings.Basic.With(
                playerCount: 5,
                deck: Deck.Create(2),
                isEightCutEnabled: true
            );

            DaifugoRuleSettings changed = original.With(isSpadeThreeReturnEnabled: true);

            Assert.IsTrue(changed.IsSpadeThreeReturnEnabled);
            Assert.IsTrue(changed.IsEightCutEnabled);
            Assert.AreEqual(5, changed.PlayerCount);
            Assert.IsFalse(original.IsSpadeThreeReturnEnabled);
        }

        // With() で都落ちの有無だけを変えられる
        [Test]
        public void With_ChangesDaifugoFall()
        {
            DaifugoRuleSettings original = DaifugoRuleSettings.Basic.With(
                playerCount: 5,
                deck: Deck.Create(2),
                isEightCutEnabled: true
            );

            DaifugoRuleSettings changed = original.With(isDaifugoFallEnabled: true);

            Assert.IsTrue(changed.IsDaifugoFallEnabled);
            Assert.IsTrue(changed.IsEightCutEnabled);
            Assert.AreEqual(5, changed.PlayerCount);
            Assert.IsFalse(original.IsDaifugoFallEnabled);
        }

        // 5 スキップ・7 渡し・9 リバース・10 捨て・Q ボンバー・数字縛り・下剋上は、既定でも基本ルールでもなし。With() でそれぞれ変えられる
        [Test]
        public void LocalRules_AreDisabledByDefault_AndChangeableWithWith()
        {
            foreach (
                DaifugoRuleSettings settings in new[]
                {
                    DaifugoRuleSettings.Default,
                    DaifugoRuleSettings.Basic,
                    DaifugoRuleSettings.Default.With(playerCount: 5, deck: Deck.Create(2)),
                }
            )
            {
                Assert.IsFalse(settings.IsFiveSkipEnabled);
                Assert.IsFalse(settings.IsSevenPassEnabled);
                Assert.IsFalse(settings.IsNineReverseEnabled);
                Assert.IsFalse(settings.IsTenDiscardEnabled);
                Assert.IsFalse(settings.IsQueenBomberEnabled);
                Assert.IsFalse(settings.IsNumberLockEnabled);
                Assert.IsFalse(settings.IsGekokujoEnabled);
            }

            DaifugoRuleSettings original = DaifugoRuleSettings.Default;
            Assert.IsTrue(original.With(isFiveSkipEnabled: true).IsFiveSkipEnabled);
            Assert.IsTrue(original.With(isSevenPassEnabled: true).IsSevenPassEnabled);
            Assert.IsTrue(original.With(isNineReverseEnabled: true).IsNineReverseEnabled);
            Assert.IsTrue(original.With(isTenDiscardEnabled: true).IsTenDiscardEnabled);
            Assert.IsTrue(original.With(isQueenBomberEnabled: true).IsQueenBomberEnabled);
            Assert.IsTrue(original.With(isNumberLockEnabled: true).IsNumberLockEnabled);
            Assert.IsTrue(original.With(isGekokujoEnabled: true).IsGekokujoEnabled);
            DaifugoRuleSettings changed = original.With(isFiveSkipEnabled: true);
            Assert.IsFalse(changed.IsSevenPassEnabled);
            Assert.IsTrue(changed.IsEightCutEnabled);
            Assert.IsFalse(original.IsFiveSkipEnabled);
        }

        // 階段革命・6 戻し・砂嵐・救急車・天変地異・エンペラーは、既定でも基本ルールでもなし。With() でそれぞれ変えられる
        [Test]
        public void AdditionalRules_AreDisabledByDefault_AndChangeableWithWith()
        {
            foreach (
                DaifugoRuleSettings settings in new[]
                {
                    DaifugoRuleSettings.Default,
                    DaifugoRuleSettings.Basic,
                    DaifugoRuleSettings.Default.With(playerCount: 5, deck: Deck.Create(2)),
                }
            )
            {
                Assert.IsFalse(settings.IsStairsRevolutionEnabled);
                Assert.IsFalse(settings.IsSixReturnEnabled);
                Assert.IsFalse(settings.IsSandstormEnabled);
                Assert.IsFalse(settings.IsAmbulanceEnabled);
                Assert.IsFalse(settings.IsCataclysmEnabled);
                Assert.IsFalse(settings.IsEmperorEnabled);
            }

            DaifugoRuleSettings original = DaifugoRuleSettings.Default;
            Assert.IsTrue(original.With(isStairsRevolutionEnabled: true).IsStairsRevolutionEnabled);
            Assert.IsTrue(original.With(isSixReturnEnabled: true).IsSixReturnEnabled);
            Assert.IsTrue(original.With(isSandstormEnabled: true).IsSandstormEnabled);
            Assert.IsTrue(original.With(isAmbulanceEnabled: true).IsAmbulanceEnabled);
            Assert.IsTrue(original.With(isCataclysmEnabled: true).IsCataclysmEnabled);
            Assert.IsTrue(original.With(isEmperorEnabled: true).IsEmperorEnabled);
            DaifugoRuleSettings changed = original.With(isEmperorEnabled: true);
            Assert.IsFalse(changed.IsSandstormEnabled);
            Assert.IsTrue(changed.IsEightCutEnabled);
            Assert.IsFalse(original.IsEmperorEnabled);
        }

        // カード交換の枚数は、既定で大富豪 ⇔ 大貧民 2 枚・富豪 ⇔ 貧民 1 枚で、With() で変えられる（0 = 交換しない）
        [Test]
        public void ExchangeCardCounts_HaveDefaults_AndChangeableWithWith()
        {
            Assert.AreEqual(2, DaifugoRuleSettings.Default.DaifugoExchangeCardCount);
            Assert.AreEqual(1, DaifugoRuleSettings.Default.FugoExchangeCardCount);
            Assert.AreEqual(2, DaifugoRuleSettings.Basic.DaifugoExchangeCardCount);
            Assert.AreEqual(
                1,
                DaifugoRuleSettings
                    .Default.With(playerCount: 5, deck: Deck.Create(2))
                    .FugoExchangeCardCount
            );

            DaifugoRuleSettings changed = DaifugoRuleSettings.Default.With(
                daifugoExchangeCardCount: 3,
                fugoExchangeCardCount: 0
            );
            Assert.AreEqual(3, changed.DaifugoExchangeCardCount);
            Assert.AreEqual(0, changed.FugoExchangeCardCount);
            Assert.AreEqual(3, changed.With(isEightCutEnabled: false).DaifugoExchangeCardCount);
        }

        // カード交換の枚数は 0 以上（手札より多い枚数も設定できる。交換する時に手札の枚数までになる）
        [Test]
        public void ExchangeCardCounts_Throw_WhenNegative()
        {
            Assert.AreEqual(
                20,
                DaifugoRuleSettings
                    .Default.With(playerCount: 6)
                    .With(daifugoExchangeCardCount: 20)
                    .DaifugoExchangeCardCount
            );
            Assert.DoesNotThrow(() => DaifugoRuleSettings.Default.With(playerCount: 53));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                DaifugoRuleSettings.Default.With(daifugoExchangeCardCount: -1)
            );
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                DaifugoRuleSettings.Default.With(fugoExchangeCardCount: -1)
            );
        }

        // 特殊カードの効果が起きる数字は、指定しなければ通常の数字（Basic でルールを有効にしただけでも同じ）
        [Test]
        public void SpecialRanks_DefaultToStandardRanks()
        {
            foreach (
                DaifugoRuleSettings settings in new[]
                {
                    DaifugoRuleSettings.Default,
                    DaifugoRuleSettings.Basic.With(isEightCutEnabled: true),
                }
            )
            {
                CollectionAssert.AreEqual(new[] { CardRank.Eight }, settings.EightCutRanks);
                CollectionAssert.AreEqual(new[] { CardRank.Jack }, settings.ElevenBackRanks);
                CollectionAssert.AreEqual(new[] { CardRank.Six }, settings.SixReturnRanks);
                CollectionAssert.AreEqual(new[] { CardRank.Five }, settings.FiveSkipRanks);
                CollectionAssert.AreEqual(new[] { CardRank.Seven }, settings.SevenPassRanks);
                CollectionAssert.AreEqual(new[] { CardRank.Nine }, settings.NineReverseRanks);
                CollectionAssert.AreEqual(new[] { CardRank.Ten }, settings.TenDiscardRanks);
                CollectionAssert.AreEqual(new[] { CardRank.Queen }, settings.QueenBomberRanks);
                CollectionAssert.AreEqual(new[] { CardRank.Three }, settings.SandstormRanks);
                CollectionAssert.AreEqual(new[] { CardRank.Nine }, settings.AmbulanceRanks);
                CollectionAssert.AreEqual(
                    new[]
                    {
                        CardRank.Three,
                        CardRank.Four,
                        CardRank.Five,
                        CardRank.Six,
                        CardRank.Seven,
                        CardRank.Eight,
                        CardRank.Nine,
                        CardRank.Ten,
                    },
                    settings.CataclysmRanks
                );
                CollectionAssert.AreEqual(
                    CardNotation.ParseCards("S3"),
                    settings.SpadeThreeReturnCards
                );
            }
        }

        // スペ 3 返しのカードは弱い順・重複なしで持ち、他の項目を変えても引き継ぐ。空も指定できる
        [Test]
        public void SpadeThreeReturnCards_AreSortedAndDistinct_AndKeptByWith()
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Default.With(
                spadeThreeReturnCards: CardNotation.ParseCards("D7 H5 D7")
            );

            CollectionAssert.AreEqual(
                CardNotation.ParseCards("H5 D7"),
                settings.SpadeThreeReturnCards
            );
            CollectionAssert.AreEqual(
                settings.SpadeThreeReturnCards,
                settings.With(playerCount: 5).SpadeThreeReturnCards
            );
            CollectionAssert.IsEmpty(
                settings.With(spadeThreeReturnCards: Array.Empty<Card>()).SpadeThreeReturnCards
            );
        }

        // スペ 3 返しのカードにジョーカーは指定できない
        [Test]
        public void SpadeThreeReturnCards_Throw_WhenContainsJoker()
        {
            Assert.Throws<ArgumentException>(() =>
                DaifugoRuleSettings.Default.With(
                    spadeThreeReturnCards: CardNotation.ParseCards("S3 JK")
                )
            );
        }

        // 特殊カードの数字は弱い順・重複なしで持ち、他の項目を変えても引き継ぐ。空も指定できる
        [Test]
        public void SpecialRanks_AreSortedAndDistinct_AndKeptByWith()
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Default.With(
                elevenBackRanks: new[]
                {
                    CardRank.Jack,
                    CardRank.Four,
                    CardRank.Seven,
                    CardRank.Four,
                }
            );

            CollectionAssert.AreEqual(
                new[] { CardRank.Four, CardRank.Seven, CardRank.Jack },
                settings.ElevenBackRanks
            );
            CollectionAssert.AreEqual(
                settings.ElevenBackRanks,
                settings.With(playerCount: 5).ElevenBackRanks
            );
            CollectionAssert.IsEmpty(
                settings.With(eightCutRanks: Array.Empty<CardRank>()).EightCutRanks
            );
        }

        // 特殊カードの数字は 3〜2 の数字だけ指定できる
        [Test]
        public void SpecialRanks_Throw_WhenNotNumberRank()
        {
            Assert.Throws<ArgumentException>(() =>
                DaifugoRuleSettings.Default.With(eightCutRanks: new[] { CardRank.None })
            );
            Assert.Throws<ArgumentException>(() =>
                DaifugoRuleSettings.Default.With(queenBomberRanks: new[] { (CardRank)99 })
            );
            Assert.Throws<ArgumentException>(() =>
                DaifugoRuleSettings.Default.With(sandstormRanks: new[] { CardRank.None })
            );
            Assert.Throws<ArgumentException>(() =>
                DaifugoRuleSettings.Default.With(ambulanceRanks: new[] { CardRank.None })
            );
            Assert.Throws<ArgumentException>(() =>
                DaifugoRuleSettings.Default.With(cataclysmRanks: new[] { CardRank.None })
            );
        }

        // ToString() はデバッグ用で、表示用の文章（日本語のルール名など）は含まない
        [Test]
        public void ToString_IsLanguageNeutral()
        {
            string text = DaifugoRuleSettings.Default.ToString();

            StringAssert.Contains("PlayerCount=4", text);
            StringAssert.Contains("IsEightCutEnabled=True", text);
            StringAssert.Contains("DaifugoExchangeCardCount=2", text);
            StringAssert.Contains("EightCutRanks=8", text);
            StringAssert.Contains("ElevenBackRanks=J", text);
            Assert.IsTrue(text.All(character => character < 0x80));
        }

        // 全ての項目が同じ設定は等しく、ハッシュ値も同じ。1 つでも違えば等しくない
        [Test]
        public void Equals_ComparesAllValues()
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Default;

            Assert.IsTrue(settings.Equals(DaifugoRuleSettings.Default.With(playerCount: 4)));
            Assert.AreEqual(
                settings.GetHashCode(),
                DaifugoRuleSettings.Default.With(playerCount: 4).GetHashCode()
            );
            Assert.IsTrue(settings.Equals((object)settings.With(isEightCutEnabled: true)));
            Assert.IsFalse(settings.Equals(settings.With(isEightCutEnabled: false)));
            Assert.IsFalse(settings.Equals(settings.With(daifugoExchangeCardCount: 3)));
            Assert.IsTrue(settings.Equals(settings.With(eightCutRanks: new[] { CardRank.Eight })));
            Assert.IsFalse(settings.Equals(settings.With(eightCutRanks: new[] { CardRank.Four })));
            Assert.IsFalse(
                settings.Equals(settings.With(firstGameStart: DaifugoFirstGameStart.Random))
            );
            Assert.IsTrue(settings.Equals(settings.With(startCard: Card.Parse("D3"))));
            Assert.IsFalse(settings.Equals(settings.With(startCard: Card.Parse("C3"))));
            Assert.IsFalse(settings.Equals(settings.With(sandstormRanks: new[] { CardRank.Four })));
            Assert.IsFalse(settings.Equals(settings.With(ambulanceRanks: new[] { CardRank.Four })));
            Assert.IsFalse(settings.Equals(settings.With(cataclysmRanks: new[] { CardRank.Four })));
            Assert.IsTrue(
                settings.Equals(settings.With(spadeThreeReturnCards: CardNotation.ParseCards("S3")))
            );
            Assert.IsFalse(
                settings.Equals(settings.With(spadeThreeReturnCards: CardNotation.ParseCards("H3")))
            );
            Assert.IsFalse(settings.Equals(DaifugoRuleSettings.Basic));
            Assert.IsFalse(settings.Equals(null));
        }

        // 既定の山札は 52 枚＋ジョーカー 1 枚（Deck.Create() と同じ）で、あり得るカードも同じ。配る枚数は全部
        [Test]
        public void Default_UsesStandardDeckAndDealsAllCards()
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Default;

            CollectionAssert.AreEqual(Deck.Create(), settings.DeckCards);
            CollectionAssert.AreEqual(settings.DeckCards, settings.PossibleCards);
            Assert.AreEqual(DaifugoRuleSettings.DealAllCards, settings.HandCardCount);
            Assert.AreEqual(CardRank.Two, settings.StrongestRank);
            Assert.AreEqual(CardRank.Three, settings.WeakestRank);
        }

        // 山札は自由に指定できる（同じカードが複数あってもよい）。ジョーカーの枚数は山札から数える
        [Test]
        public void With_Deck_ReplacesDeck()
        {
            List<Card> deck = Deck.Create(jokerCount: 1)
                .Concat(Deck.Create(jokerCount: 1))
                .ToList();

            DaifugoRuleSettings settings = DaifugoRuleSettings.Default.With(deck: deck);

            CollectionAssert.AreEqual(deck, settings.DeckCards);
            CollectionAssert.AreEqual(deck, settings.PossibleCards);
            Assert.AreEqual(106, settings.DeckCards.Count);
            Assert.AreEqual(2, settings.DeckCards.Count(card => card.IsJoker));
        }

        // 数字を絞った山札では、一番強い数字・一番弱い数字は山札にある数字で決まる
        [TestCase("S3 S4 S5 SA S2", CardRank.Two, CardRank.Three)]
        [TestCase("S3 S4 S5 S6 S7 JK", CardRank.Seven, CardRank.Three)]
        [TestCase("S9 H10 DJ", CardRank.Jack, CardRank.Nine)]
        [TestCase("JK JK", CardRank.None, CardRank.None)]
        public void StrongestAndWeakestRank_DependOnPossibleCards(
            string deck,
            CardRank strongest,
            CardRank weakest
        )
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Default.With(
                playerCount: 2,
                deck: CardNotation.ParseCards(deck)
            );

            Assert.AreEqual(strongest, settings.StrongestRank);
            Assert.AreEqual(weakest, settings.WeakestRank);
        }

        // あり得るカードは山札を全て含む必要がある。山札を変えると、あり得るカードも新しい山札と同じになる
        [Test]
        public void With_PossibleCards_MustContainDeck()
        {
            List<Card> fullDeck = Deck.Create();
            List<Card> deck = fullDeck.Skip(10).ToList();

            DaifugoRuleSettings settings = DaifugoRuleSettings.Default.With(
                deck: deck,
                possibleCards: fullDeck
            );

            CollectionAssert.AreEqual(deck, settings.DeckCards);
            CollectionAssert.AreEqual(fullDeck, settings.PossibleCards);
            CollectionAssert.AreEqual(deck, settings.With(deck: deck).PossibleCards);
            Assert.Throws<ArgumentException>(() =>
                DaifugoRuleSettings.Default.With(deck: fullDeck, possibleCards: deck)
            );
            Assert.Throws<ArgumentException>(() =>
                DaifugoRuleSettings.Default.With(possibleCards: CardNotation.ParseCards("S3 S3"))
            );
        }

        // 配る枚数は 0（全部）以上で、人数 × 配る枚数が山札の枚数以下
        [Test]
        public void With_HandCardCount_Validates()
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Default.With(handCardCount: 3);

            Assert.AreEqual(3, settings.HandCardCount);
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                DaifugoRuleSettings.Default.With(handCardCount: -1)
            );
            Assert.DoesNotThrow(() => DaifugoRuleSettings.Default.With(handCardCount: 13));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                DaifugoRuleSettings.Default.With(handCardCount: 14)
            );
        }

        // 配るのに必要な山札の枚数は、全部配るなら人数分、配る枚数を決めたら人数 × その枚数
        [Test]
        public void RequiredDeckCardCount_DependsOnPlayerAndHandCardCount()
        {
            Assert.AreEqual(4, DaifugoRuleSettings.Default.RequiredDeckCardCount);
            Assert.AreEqual(
                5,
                DaifugoRuleSettings.Default.With(playerCount: 5).RequiredDeckCardCount
            );
            Assert.AreEqual(
                12,
                DaifugoRuleSettings.Default.With(handCardCount: 3).RequiredDeckCardCount
            );
        }

        // 山札は、配るのに必要な枚数ちょうどまで減らせる
        [Test]
        public void With_AcceptsDeckOfRequiredDeckCardCount()
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Default.With(handCardCount: 3);
            List<Card> deck = Deck.Create();

            Assert.DoesNotThrow(() =>
                settings.With(deck: deck.Take(settings.RequiredDeckCardCount))
            );
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                settings.With(deck: deck.Take(settings.RequiredDeckCardCount - 1))
            );
        }

        // 配った時の手札が多すぎる設定は作れない（CPU が見積もれる枚数まで）
        [Test]
        public void With_Throws_WhenInitialHandIsTooLarge()
        {
            List<Card> threeDecks = Enumerable
                .Range(0, 3)
                .SelectMany(index => Deck.Create(jokerCount: 0))
                .ToList();
            DaifugoRuleSettings twoPlayers = DaifugoRuleSettings.Default.With(playerCount: 2);

            Assert.DoesNotThrow(() =>
                twoPlayers.With(deck: Deck.Create().Concat(Deck.Create()).ToList())
            );
            Assert.Throws<ArgumentException>(() => twoPlayers.With(deck: threeDecks));
            Assert.DoesNotThrow(() => twoPlayers.With(deck: threeDecks, handCardCount: 10));
        }

        // 山札は並び順を除いて比べる。山札・あり得るカード・配る枚数が違えば等しくない
        [Test]
        public void Equals_ComparesDeckIgnoringOrder()
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Default;
            List<Card> reversed = Deck.Create();
            reversed.Reverse();

            Assert.IsTrue(settings.Equals(settings.With(deck: reversed)));
            Assert.AreEqual(settings.GetHashCode(), settings.With(deck: reversed).GetHashCode());
            Assert.IsFalse(settings.Equals(settings.With(deck: Deck.Create().Skip(1))));
            Assert.IsFalse(
                settings.Equals(settings.With(possibleCards: Deck.Create(jokerCount: 2)))
            );
            Assert.IsFalse(settings.Equals(settings.With(handCardCount: 5)));
        }

        // 山札・あり得るカード・特殊カードの数字は読み取り専用で、キャストしても書き換えられない
        // （Default などは全体で共有するため、書き換えられると他のゲームまで変わってしまう）
        [Test]
        public void Lists_AreReadOnly()
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Default.With(
                deck: Deck.Create().Take(20),
                possibleCards: Deck.Create()
            );

            ReadOnlyAssert.IsReadOnly(DaifugoRuleSettings.Default.DeckCards);
            ReadOnlyAssert.IsReadOnly(DaifugoRuleSettings.Default.PossibleCards);
            ReadOnlyAssert.IsReadOnly(settings.DeckCards);
            ReadOnlyAssert.IsReadOnly(settings.PossibleCards);
            ReadOnlyAssert.IsReadOnly(settings.EightCutRanks);
            ReadOnlyAssert.IsReadOnly(settings.ElevenBackRanks);
            ReadOnlyAssert.IsReadOnly(settings.SixReturnRanks);
            ReadOnlyAssert.IsReadOnly(settings.FiveSkipRanks);
            ReadOnlyAssert.IsReadOnly(settings.SevenPassRanks);
            ReadOnlyAssert.IsReadOnly(settings.NineReverseRanks);
            ReadOnlyAssert.IsReadOnly(settings.TenDiscardRanks);
            ReadOnlyAssert.IsReadOnly(settings.QueenBomberRanks);
            ReadOnlyAssert.IsReadOnly(settings.SandstormRanks);
            ReadOnlyAssert.IsReadOnly(settings.AmbulanceRanks);
            ReadOnlyAssert.IsReadOnly(settings.CataclysmRanks);
            ReadOnlyAssert.IsReadOnly(settings.SpadeThreeReturnCards);
        }
    }
}
