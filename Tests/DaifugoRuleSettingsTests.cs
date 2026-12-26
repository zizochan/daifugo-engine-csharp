using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Zizo.Daifugo.Tests
{
    public class DaifugoRuleSettingsTests
    {
        // 既定の設定は 4 人、ジョーカー 2 枚
        [Test]
        public void Default_IsFourPlayersAndTwoJokers()
        {
            Assert.AreEqual(4, DaifugoRuleSettings.Default.PlayerCount);
            Assert.AreEqual(2, DaifugoRuleSettings.Default.DeckCards.Count(card => card.IsJoker));
            Assert.AreEqual(54, DaifugoRuleSettings.Default.DeckCards.Count);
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
            Assert.DoesNotThrow(() => DaifugoRuleSettings.Default.With(playerCount: 54));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                DaifugoRuleSettings.Default.With(playerCount: 55)
            );
        }

        // With() は指定した項目だけを変えた設定を作り、元の設定は変わらない
        [Test]
        public void With_ChangesOnlySpecifiedValues()
        {
            DaifugoRuleSettings original = DaifugoRuleSettings.Default.With(playerCount: 4);

            DaifugoRuleSettings changedPlayerCount = original.With(playerCount: 5);
            DaifugoRuleSettings changedJokerCount = original.With(deck: Deck.Create(3));

            Assert.AreEqual(5, changedPlayerCount.PlayerCount);
            Assert.AreEqual(2, changedPlayerCount.DeckCards.Count(card => card.IsJoker));
            Assert.AreEqual(4, changedJokerCount.PlayerCount);
            Assert.AreEqual(3, changedJokerCount.DeckCards.Count(card => card.IsJoker));
            Assert.AreEqual(4, original.PlayerCount);
            Assert.AreEqual(2, original.DeckCards.Count(card => card.IsJoker));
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
            Assert.AreEqual(2, settings.DeckCards.Count(card => card.IsJoker));
            Assert.IsTrue(settings.IsEvenDealEnabled);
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

        // パス禁止は、既定でも基本ルールでもなし。With() で変えられ、等しさの比較にも使われる
        [Test]
        public void With_ChangesForcedPlay()
        {
            DaifugoRuleSettings original = DaifugoRuleSettings.Default;

            DaifugoRuleSettings changed = original.With(isForcedPlayEnabled: true);

            Assert.IsFalse(original.IsForcedPlayEnabled);
            Assert.IsFalse(DaifugoRuleSettings.Basic.IsForcedPlayEnabled);
            Assert.IsTrue(changed.IsForcedPlayEnabled);
            Assert.IsTrue(changed.With(playerCount: 5).IsForcedPlayEnabled);
            Assert.IsTrue(changed.IsPassLockoutEnabled);
            Assert.AreNotEqual(original, changed);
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

        // 5 スキップ・7 渡し・9 戻し・K 牧師・9 リバース・10 捨て・Q ボンバー・数字縛り・下剋上は、既定でも基本ルールでもなし。With() でそれぞれ変えられる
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
                Assert.IsFalse(settings.IsNineReturnEnabled);
                Assert.IsFalse(settings.IsNineDemandEnabled);
                Assert.IsFalse(settings.IsPassAroundEnabled);
                Assert.IsFalse(settings.IsNineReverseEnabled);
                Assert.IsFalse(settings.IsTenDiscardEnabled);
                Assert.IsFalse(settings.IsQueenBomberEnabled);
                Assert.IsFalse(settings.IsNumberLockEnabled);
                Assert.IsFalse(settings.IsStepNumberLockEnabled);
                Assert.IsFalse(settings.IsGekokujoEnabled);
            }

            DaifugoRuleSettings original = DaifugoRuleSettings.Default;
            Assert.IsTrue(original.With(isFiveSkipEnabled: true).IsFiveSkipEnabled);
            Assert.IsTrue(original.With(isSevenPassEnabled: true).IsSevenPassEnabled);
            Assert.IsTrue(original.With(isNineReturnEnabled: true).IsNineReturnEnabled);
            Assert.IsTrue(original.With(isNineDemandEnabled: true).IsNineDemandEnabled);
            Assert.IsTrue(original.With(isPassAroundEnabled: true).IsPassAroundEnabled);
            Assert.IsTrue(original.With(isNineReverseEnabled: true).IsNineReverseEnabled);
            Assert.IsTrue(original.With(isTenDiscardEnabled: true).IsTenDiscardEnabled);
            Assert.IsTrue(original.With(isQueenBomberEnabled: true).IsQueenBomberEnabled);
            Assert.IsTrue(original.With(isNumberLockEnabled: true).IsNumberLockEnabled);
            Assert.IsTrue(original.With(isStepNumberLockEnabled: true).IsStepNumberLockEnabled);
            Assert.IsTrue(original.With(isGekokujoEnabled: true).IsGekokujoEnabled);
            DaifugoRuleSettings changed = original.With(isFiveSkipEnabled: true);
            Assert.IsFalse(changed.IsSevenPassEnabled);
            Assert.IsTrue(changed.IsEightCutEnabled);
            Assert.IsFalse(original.IsFiveSkipEnabled);
        }

        // 階段革命・一揆・6 戻し・砂嵐・救急車・天変地異・エンペラー・4 止め・7 カウンター・10 封じ・6 バリアは、既定でも基本ルールでもなし。With() でそれぞれ変えられる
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
                Assert.IsFalse(settings.IsUprisingEnabled);
                Assert.IsFalse(settings.IsSixReturnEnabled);
                Assert.IsFalse(settings.IsSandstormEnabled);
                Assert.IsFalse(settings.IsAmbulanceEnabled);
                Assert.IsFalse(settings.IsCataclysmEnabled);
                Assert.IsFalse(settings.IsEmperorEnabled);
                Assert.IsFalse(settings.IsFourStopEnabled);
                Assert.IsFalse(settings.IsSevenCounterEnabled);
                Assert.IsFalse(settings.IsTenSealEnabled);
                Assert.IsFalse(settings.IsSixBarrierEnabled);
            }

            DaifugoRuleSettings original = DaifugoRuleSettings.Default;
            Assert.IsTrue(original.With(isStairsRevolutionEnabled: true).IsStairsRevolutionEnabled);
            Assert.IsTrue(original.With(isUprisingEnabled: true).IsUprisingEnabled);
            Assert.IsTrue(original.With(isSixReturnEnabled: true).IsSixReturnEnabled);
            Assert.IsTrue(original.With(isSandstormEnabled: true).IsSandstormEnabled);
            Assert.IsTrue(original.With(isAmbulanceEnabled: true).IsAmbulanceEnabled);
            Assert.IsTrue(original.With(isCataclysmEnabled: true).IsCataclysmEnabled);
            Assert.IsTrue(original.With(isEmperorEnabled: true).IsEmperorEnabled);
            Assert.IsTrue(original.With(isFourStopEnabled: true).IsFourStopEnabled);
            Assert.IsTrue(original.With(isSevenCounterEnabled: true).IsSevenCounterEnabled);
            Assert.IsTrue(original.With(isTenSealEnabled: true).IsTenSealEnabled);
            Assert.IsTrue(original.With(isSixBarrierEnabled: true).IsSixBarrierEnabled);
            DaifugoRuleSettings changed = original.With(isEmperorEnabled: true);
            Assert.IsFalse(changed.IsSandstormEnabled);
            Assert.IsTrue(changed.IsEightCutEnabled);
            Assert.IsFalse(original.IsEmperorEnabled);
        }

        // 差の数字縛りの差は既定で 2 だけ。With() で複数にも変えられ（小さい順・重複なし）、設定の比較にも含まれる。1〜12 以外にはできない
        [Test]
        public void StepNumberLockSteps_HasDefault_AndChangeableInRange()
        {
            CollectionAssert.AreEqual(new[] { 2 }, DaifugoRuleSettings.Default.StepNumberLockSteps);

            DaifugoRuleSettings changed = DaifugoRuleSettings.Default.With(
                stepNumberLockSteps: new[] { 3, 1, 2, 3 }
            );
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, changed.StepNumberLockSteps);
            CollectionAssert.AreEqual(
                new[] { 1, 2, 3 },
                changed.With(isEightCutEnabled: false).StepNumberLockSteps
            );
            Assert.AreNotEqual(DaifugoRuleSettings.Default, changed);
            ReadOnlyAssert.IsReadOnly(changed.StepNumberLockSteps);
            Assert.DoesNotThrow(() =>
                DaifugoRuleSettings.Default.With(stepNumberLockSteps: new[] { 12 })
            );
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                DaifugoRuleSettings.Default.With(stepNumberLockSteps: new[] { 0, 2 })
            );
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                DaifugoRuleSettings.Default.With(stepNumberLockSteps: new[] { 13 })
            );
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

        // 先に受け取ってから選ぶカード交換は、既定でも基本ルールでもなし。With() で変えられ、設定の比較にも含まれる
        [Test]
        public void ExchangeReceiveFirst_IsDisabledByDefault_AndChangeableWithWith()
        {
            Assert.IsFalse(DaifugoRuleSettings.Default.IsExchangeReceiveFirstEnabled);
            Assert.IsFalse(DaifugoRuleSettings.Basic.IsExchangeReceiveFirstEnabled);

            DaifugoRuleSettings changed = DaifugoRuleSettings.Default.With(
                isExchangeReceiveFirstEnabled: true
            );
            Assert.IsTrue(changed.IsExchangeReceiveFirstEnabled);
            Assert.IsTrue(changed.With(isEightCutEnabled: false).IsExchangeReceiveFirstEnabled);
            Assert.AreNotEqual(DaifugoRuleSettings.Default, changed);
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
            Assert.DoesNotThrow(() => DaifugoRuleSettings.Default.With(playerCount: 54));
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
                CollectionAssert.AreEqual(new[] { CardRank.Ten }, settings.TenSealRanks);
                CollectionAssert.AreEqual(new[] { CardRank.Six }, settings.SixBarrierRanks);
                CollectionAssert.AreEqual(new[] { CardRank.Ace }, settings.AceRotationRanks);
                CollectionAssert.AreEqual(new[] { CardRank.King }, settings.KingPickupRanks);
                CollectionAssert.AreEqual(new[] { CardRank.Four }, settings.FourBlastRanks);
                CollectionAssert.AreEqual(new[] { CardRank.Five }, settings.FiveSkipRanks);
                CollectionAssert.AreEqual(new[] { CardRank.Seven }, settings.SevenPassRanks);
                CollectionAssert.AreEqual(new[] { CardRank.Nine }, settings.NineReturnRanks);
                CollectionAssert.AreEqual(new[] { CardRank.Nine }, settings.NineDemandRanks);
                CollectionAssert.AreEqual(new[] { CardRank.King }, settings.PassAroundRanks);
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
                CollectionAssert.AreEqual(new[] { CardRank.Four }, settings.FourStopRanks);
                CollectionAssert.AreEqual(
                    CardNotation.ParseCards("D7"),
                    settings.SevenCounterCards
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

        // 7 カウンターのカードも弱い順・重複なしで持ち、他の項目を変えても引き継ぐ。ジョーカーは指定できない
        [Test]
        public void SevenCounterCards_AreSortedAndDistinct_AndKeptByWith()
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Default.With(
                sevenCounterCards: CardNotation.ParseCards("D7 H5 D7")
            );

            CollectionAssert.AreEqual(CardNotation.ParseCards("H5 D7"), settings.SevenCounterCards);
            CollectionAssert.AreEqual(
                settings.SevenCounterCards,
                settings.With(playerCount: 5).SevenCounterCards
            );
            Assert.Throws<ArgumentException>(() =>
                DaifugoRuleSettings.Default.With(sevenCounterCards: CardNotation.ParseCards("JK"))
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

        // 既定の山札は 52 枚＋ジョーカー 2 枚（Deck.Create() と同じ）で、あり得るカードも同じ。配る枚数は全部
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

        // 手札の枚数を揃える（既定であり）: 人数で割って余る枚数を、配る前に抜く
        [TestCase(2, 2, 0)]
        [TestCase(3, 2, 0)]
        [TestCase(4, 2, 2)]
        [TestCase(5, 2, 4)]
        [TestCase(6, 2, 0)]
        [TestCase(4, 1, 1)]
        [TestCase(4, 0, 0)]
        public void EvenDealRemovedCardCount_IsRemainderByPlayerCount(
            int playerCount,
            int jokerCount,
            int expected
        )
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Default.With(
                playerCount: playerCount,
                deck: Deck.Create(jokerCount)
            );

            Assert.IsTrue(settings.IsEvenDealEnabled);
            Assert.AreEqual(expected, settings.EvenDealRemovedCardCount);
        }

        // 無効の場合・配る枚数を決めた場合・ジョーカー以外が足りず揃えられない場合は、抜かない
        [Test]
        public void EvenDealRemovedCardCount_IsZero_WhenNotNeeded()
        {
            DaifugoRuleSettings settings = DaifugoRuleSettings.Default;

            Assert.AreEqual(0, settings.With(isEvenDealEnabled: false).EvenDealRemovedCardCount);
            Assert.AreEqual(0, settings.With(handCardCount: 5).EvenDealRemovedCardCount);
            Assert.AreEqual(
                0,
                settings
                    .With(deck: CardNotation.ParseCards("S3 JK JK JK JK JK"))
                    .EvenDealRemovedCardCount
            );
        }

        // 配った時の手札の上限は、余りを抜いた後の枚数で調べる（113 枚を 2 人に配ると、揃えれば 56 枚、揃えなければ 57 枚）
        [Test]
        public void With_InitialHandLimit_ConsidersEvenDeal()
        {
            List<Card> deck = Deck.Create(jokerCount: 0).Repeat(2).AddCards(Card.Joker, 9);
            DaifugoRuleSettings twoPlayers = DaifugoRuleSettings.Default.With(playerCount: 2);

            Assert.DoesNotThrow(() => twoPlayers.With(deck: deck));
            Assert.Throws<ArgumentException>(() =>
                twoPlayers.With(deck: deck, isEvenDealEnabled: false)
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
                settings.Equals(settings.With(possibleCards: Deck.Create(jokerCount: 3)))
            );
            Assert.IsFalse(settings.Equals(settings.With(handCardCount: 5)));
            Assert.IsFalse(settings.Equals(settings.With(isEvenDealEnabled: false)));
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
            ReadOnlyAssert.IsReadOnly(settings.TenSealRanks);
            ReadOnlyAssert.IsReadOnly(settings.SixBarrierRanks);
            ReadOnlyAssert.IsReadOnly(settings.AceRotationRanks);
            ReadOnlyAssert.IsReadOnly(settings.KingPickupRanks);
            ReadOnlyAssert.IsReadOnly(settings.FourBlastRanks);
            ReadOnlyAssert.IsReadOnly(settings.FiveSkipRanks);
            ReadOnlyAssert.IsReadOnly(settings.SevenPassRanks);
            ReadOnlyAssert.IsReadOnly(settings.NineReturnRanks);
            ReadOnlyAssert.IsReadOnly(settings.NineDemandRanks);
            ReadOnlyAssert.IsReadOnly(settings.PassAroundRanks);
            ReadOnlyAssert.IsReadOnly(settings.NineReverseRanks);
            ReadOnlyAssert.IsReadOnly(settings.TenDiscardRanks);
            ReadOnlyAssert.IsReadOnly(settings.QueenBomberRanks);
            ReadOnlyAssert.IsReadOnly(settings.SandstormRanks);
            ReadOnlyAssert.IsReadOnly(settings.AmbulanceRanks);
            ReadOnlyAssert.IsReadOnly(settings.CataclysmRanks);
            ReadOnlyAssert.IsReadOnly(settings.SpadeThreeReturnCards);
            ReadOnlyAssert.IsReadOnly(settings.FourStopRanks);
            ReadOnlyAssert.IsReadOnly(settings.SevenCounterCards);
        }

        // 必ず配るカード・交換で渡せないカードは、既定ではなし。変えると別の設定になり、With で引き継ぐ
        [Test]
        public void FixedDealCardsAndUnexchangeableCards_AreKept()
        {
            CollectionAssert.IsEmpty(DaifugoRuleSettings.Default.FixedDealCards);
            CollectionAssert.IsEmpty(DaifugoRuleSettings.Default.UnexchangeableCards);

            DaifugoRuleSettings settings = DaifugoRuleSettings.Default.With(
                fixedDealCards: new[] { new[] { Card.Joker } },
                unexchangeableCards: new[] { Card.Joker, Card.Joker }
            );
            DaifugoRuleSettings changed = settings.With(isEightCutEnabled: false);

            Assert.AreNotEqual(DaifugoRuleSettings.Default, settings);
            CollectionAssert.AreEqual(new[] { Card.Joker }, changed.FixedDealCards[0]);
            CollectionAssert.AreEqual(new[] { Card.Joker }, changed.UnexchangeableCards);
            ReadOnlyAssert.IsReadOnly(settings.FixedDealCards[0]);
            ReadOnlyAssert.IsReadOnly(settings.UnexchangeableCards);
        }

        // 山札にない・人数より多い・手札に収まらない必ず配るカードは指定できない
        [TestCase(2, "JK JK JK")]
        [TestCase(2, "S3", "", "H4")]
        [TestCase(27, "S3 H3 D3")]
        public void FixedDealCards_Throws_WhenInvalid(int playerCount, params string[] cards)
        {
            Assert.Throws<ArgumentException>(() =>
                DaifugoRuleSettings.Default.With(
                    playerCount: playerCount,
                    fixedDealCards: cards.Select(CardNotation.ParseCards)
                )
            );
        }

        // 場の数は既定では 1 で、With() で変えられ、等しさの比較にも使われる
        [Test]
        public void With_ChangesFieldCount()
        {
            DaifugoRuleSettings changed = DaifugoRuleSettings.Default.With(fieldCount: 2);

            Assert.AreEqual(1, DaifugoRuleSettings.Default.FieldCount);
            Assert.AreEqual(2, changed.With(playerCount: 5).FieldCount);
            Assert.AreNotEqual(DaifugoRuleSettings.Default, changed);
        }

        // 手札の回し渡しは既定ではなしで、With() で変えられ、等しさの比較にも使われる
        [Test]
        public void With_ChangesHandRotation()
        {
            DaifugoRuleSettings changed = DaifugoRuleSettings.Default.With(
                isHandRotationEnabled: true
            );

            Assert.IsFalse(DaifugoRuleSettings.Default.IsHandRotationEnabled);
            Assert.IsTrue(changed.With(playerCount: 5).IsHandRotationEnabled);
            Assert.AreNotEqual(DaifugoRuleSettings.Default, changed);
        }

        // K 拾いは既定ではなしで、With() で変えられ、数字も含めて等しさの比較に使われる。6 バリア中は効果が起きない
        [Test]
        public void With_ChangesKingPickup()
        {
            DaifugoRuleSettings changed = DaifugoRuleSettings.Default.With(
                isKingPickupEnabled: true
            );
            DaifugoRuleSettings acePickup = changed.With(kingPickupRanks: new[] { CardRank.Ace });

            Assert.IsFalse(DaifugoRuleSettings.Default.IsKingPickupEnabled);
            Assert.IsFalse(DaifugoRuleSettings.Basic.IsKingPickupEnabled);
            Assert.IsTrue(changed.With(playerCount: 5).IsKingPickupEnabled);
            Assert.AreNotEqual(DaifugoRuleSettings.Default, changed);
            Assert.AreNotEqual(changed, acePickup);
            CollectionAssert.AreEqual(
                new[] { CardRank.Ace },
                acePickup.With(playerCount: 5).KingPickupRanks
            );
            Assert.IsFalse(changed.WithoutPlayEffects().IsKingPickupEnabled);
        }

        // 4 爆破は既定ではなしで、With() で変えられ、数字も含めて等しさの比較に使われる。6 バリア中は効果が起きない
        [Test]
        public void With_ChangesFourBlast()
        {
            DaifugoRuleSettings changed = DaifugoRuleSettings.Default.With(
                isFourBlastEnabled: true
            );
            DaifugoRuleSettings fiveBlast = changed.With(fourBlastRanks: new[] { CardRank.Five });

            Assert.IsFalse(DaifugoRuleSettings.Default.IsFourBlastEnabled);
            Assert.IsFalse(DaifugoRuleSettings.Basic.IsFourBlastEnabled);
            Assert.IsTrue(changed.With(playerCount: 5).IsFourBlastEnabled);
            Assert.AreNotEqual(DaifugoRuleSettings.Default, changed);
            Assert.AreNotEqual(changed, fiveBlast);
            CollectionAssert.AreEqual(
                new[] { CardRank.Five },
                fiveBlast.With(playerCount: 5).FourBlastRanks
            );
            Assert.IsFalse(changed.WithoutPlayEffects().IsFourBlastEnabled);
        }

        // 残り枚数で順位は既定ではなしで、With() で変えられ、等しさの比較に使われる。6 バリア中も変わらない（カードの効果ではない）
        [Test]
        public void With_ChangesCardCountRanking()
        {
            DaifugoRuleSettings changed = DaifugoRuleSettings.Default.With(
                isCardCountRankingEnabled: true
            );

            Assert.IsFalse(DaifugoRuleSettings.Default.IsCardCountRankingEnabled);
            Assert.IsFalse(DaifugoRuleSettings.Basic.IsCardCountRankingEnabled);
            Assert.IsTrue(changed.With(playerCount: 5).IsCardCountRankingEnabled);
            Assert.AreNotEqual(DaifugoRuleSettings.Default, changed);
            Assert.IsTrue(changed.WithoutPlayEffects().IsCardCountRankingEnabled);
        }

        // 大富豪の余裕は既定ではなしで、With() で変えられ、等しさの比較に使われる。6 バリア中も変わらない（カードの効果ではない）
        [Test]
        public void With_ChangesDaifugoLeeway()
        {
            DaifugoRuleSettings changed = DaifugoRuleSettings.Default.With(
                isDaifugoLeewayEnabled: true
            );

            Assert.IsFalse(DaifugoRuleSettings.Default.IsDaifugoLeewayEnabled);
            Assert.IsFalse(DaifugoRuleSettings.Basic.IsDaifugoLeewayEnabled);
            Assert.IsTrue(changed.With(playerCount: 5).IsDaifugoLeewayEnabled);
            Assert.AreNotEqual(DaifugoRuleSettings.Default, changed);
            Assert.IsTrue(changed.WithoutPlayEffects().IsDaifugoLeewayEnabled);
        }

        // ラッキーセブンは既定ではなしで、With() で変えられ、数字も含めて等しさの比較に使われる。6 バリア中はなしになる（カードの効果）
        [Test]
        public void With_ChangesLuckySeven()
        {
            DaifugoRuleSettings changed = DaifugoRuleSettings.Default.With(
                isLuckySevenEnabled: true
            );

            Assert.IsFalse(DaifugoRuleSettings.Default.IsLuckySevenEnabled);
            Assert.IsFalse(DaifugoRuleSettings.Basic.IsLuckySevenEnabled);
            CollectionAssert.AreEqual(
                new[] { CardRank.Seven },
                DaifugoRuleSettings.Default.LuckySevenRanks
            );
            Assert.IsTrue(changed.With(playerCount: 5).IsLuckySevenEnabled);
            Assert.AreNotEqual(DaifugoRuleSettings.Default, changed);
            Assert.AreNotEqual(
                DaifugoRuleSettings.Default,
                DaifugoRuleSettings.Default.With(luckySevenRanks: new[] { CardRank.Five })
            );
            Assert.IsFalse(changed.WithoutPlayEffects().IsLuckySevenEnabled);
        }

        // 暗殺は既定ではなしで、With() で変えられ、等しさの比較に使われる。6 バリア中はなしになる（カードの効果）
        [Test]
        public void With_ChangesAssassination()
        {
            DaifugoRuleSettings changed = DaifugoRuleSettings.Default.With(
                isAssassinationEnabled: true
            );

            Assert.IsFalse(DaifugoRuleSettings.Default.IsAssassinationEnabled);
            Assert.IsFalse(DaifugoRuleSettings.Basic.IsAssassinationEnabled);
            Assert.IsTrue(changed.With(playerCount: 5).IsAssassinationEnabled);
            Assert.AreNotEqual(DaifugoRuleSettings.Default, changed);
            Assert.IsFalse(changed.WithoutPlayEffects().IsAssassinationEnabled);
        }

        // Q 解きは既定ではなしで、With() で変えられ、数字も含めて等しさの比較に使われる。6 バリア中はなしになる（カードの効果）
        [Test]
        public void With_ChangesQueenUnlock()
        {
            DaifugoRuleSettings changed = DaifugoRuleSettings.Default.With(
                isQueenUnlockEnabled: true
            );

            Assert.IsFalse(DaifugoRuleSettings.Default.IsQueenUnlockEnabled);
            Assert.IsFalse(DaifugoRuleSettings.Basic.IsQueenUnlockEnabled);
            CollectionAssert.AreEqual(
                new[] { CardRank.Queen },
                DaifugoRuleSettings.Default.QueenUnlockRanks
            );
            Assert.IsTrue(changed.With(playerCount: 5).IsQueenUnlockEnabled);
            Assert.AreNotEqual(DaifugoRuleSettings.Default, changed);
            Assert.AreNotEqual(
                DaifugoRuleSettings.Default,
                DaifugoRuleSettings.Default.With(queenUnlockRanks: new[] { CardRank.King })
            );
            Assert.IsFalse(changed.WithoutPlayEffects().IsQueenUnlockEnabled);
        }

        // A 回しは既定ではなしで、With() で変えられ、数字も含めて等しさの比較に使われる
        [Test]
        public void With_ChangesAceRotation()
        {
            DaifugoRuleSettings changed = DaifugoRuleSettings.Default.With(
                isAceRotationEnabled: true
            );
            DaifugoRuleSettings kingRotation = changed.With(
                aceRotationRanks: new[] { CardRank.King }
            );

            Assert.IsFalse(DaifugoRuleSettings.Default.IsAceRotationEnabled);
            Assert.IsFalse(DaifugoRuleSettings.Basic.IsAceRotationEnabled);
            Assert.IsTrue(changed.With(playerCount: 5).IsAceRotationEnabled);
            Assert.AreNotEqual(DaifugoRuleSettings.Default, changed);
            Assert.AreNotEqual(changed, kingRotation);
            CollectionAssert.AreEqual(
                new[] { CardRank.King },
                kingRotation.With(playerCount: 5).AceRotationRanks
            );
        }

        // 勝手に革命の確率の上げ幅は既定では 0 で、With() で 0〜100 に変えられ、等しさの比較にも使われる
        [Test]
        public void With_ChangesRandomRevolutionStepPercent()
        {
            DaifugoRuleSettings changed = DaifugoRuleSettings.Default.With(
                randomRevolutionStepPercent: 20
            );

            Assert.AreEqual(0, DaifugoRuleSettings.Default.RandomRevolutionStepPercent);
            Assert.AreEqual(20, changed.With(playerCount: 5).RandomRevolutionStepPercent);
            Assert.AreNotEqual(DaifugoRuleSettings.Default, changed);
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                DaifugoRuleSettings.Default.With(randomRevolutionStepPercent: -1)
            );
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                DaifugoRuleSettings.Default.With(randomRevolutionStepPercent: 101)
            );
        }

        // 場の数は 1 以上で、2 以上の時は 9 リバースと一緒に使えない
        [Test]
        public void With_Throws_WhenFieldCountIsInvalid()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                DaifugoRuleSettings.Default.With(fieldCount: 0)
            );
            Assert.Throws<ArgumentException>(() =>
                DaifugoRuleSettings.Default.With(fieldCount: 2, isNineReverseEnabled: true)
            );
        }

        // 偶奇場は既定ではなしで、With() で変えられ、等しさの比較にも使われる。場が複数ある時とは一緒に使えない
        [Test]
        public void With_ChangesParityField()
        {
            DaifugoRuleSettings changed = DaifugoRuleSettings.Default.With(
                isParityFieldEnabled: true
            );

            Assert.IsFalse(DaifugoRuleSettings.Default.IsParityFieldEnabled);
            Assert.IsTrue(changed.With(playerCount: 5).IsParityFieldEnabled);
            Assert.AreNotEqual(DaifugoRuleSettings.Default, changed);
            Assert.Throws<ArgumentException>(() => changed.With(fieldCount: 2));
        }

        // 逆のカード交換は既定ではなしで、With() で変えられ、等しさの比較にも使われる
        [Test]
        public void With_ChangesReverseExchange()
        {
            DaifugoRuleSettings changed = DaifugoRuleSettings.Default.With(
                isReverseExchangeEnabled: true
            );

            Assert.IsFalse(DaifugoRuleSettings.Default.IsReverseExchangeEnabled);
            Assert.IsTrue(changed.With(playerCount: 5).IsReverseExchangeEnabled);
            Assert.AreNotEqual(DaifugoRuleSettings.Default, changed);
        }

        // 色縛りは既定ではなしで、With() で変えられ、等しさの比較に使われる。6 バリア中も起きる（縛りはカードの効果ではない）
        [Test]
        public void With_ChangesColorLock()
        {
            DaifugoRuleSettings changed = DaifugoRuleSettings.Default.With(
                isColorLockEnabled: true
            );

            Assert.IsFalse(DaifugoRuleSettings.Default.IsColorLockEnabled);
            Assert.IsFalse(DaifugoRuleSettings.Basic.IsColorLockEnabled);
            Assert.IsTrue(changed.With(playerCount: 5).IsColorLockEnabled);
            Assert.AreNotEqual(DaifugoRuleSettings.Default, changed);
            Assert.IsTrue(changed.WithoutPlayEffects().IsColorLockEnabled);
        }

        // ジョーカー請求は既定ではなしで、With() で変えられ、数字も含めて等しさの比較に使われる。6 バリア中はなしになる（カードの効果）
        [Test]
        public void With_ChangesJokerClaim()
        {
            DaifugoRuleSettings changed = DaifugoRuleSettings.Default.With(
                isJokerClaimEnabled: true
            );

            Assert.IsFalse(DaifugoRuleSettings.Default.IsJokerClaimEnabled);
            Assert.IsFalse(DaifugoRuleSettings.Basic.IsJokerClaimEnabled);
            CollectionAssert.AreEqual(
                new[] { CardRank.Four },
                DaifugoRuleSettings.Default.JokerClaimRanks
            );
            Assert.IsTrue(changed.With(playerCount: 5).IsJokerClaimEnabled);
            Assert.AreNotEqual(DaifugoRuleSettings.Default, changed);
            Assert.AreNotEqual(
                DaifugoRuleSettings.Default,
                DaifugoRuleSettings.Default.With(jokerClaimRanks: new[] { CardRank.King })
            );
            Assert.IsFalse(changed.WithoutPlayEffects().IsJokerClaimEnabled);
        }

        // 10 返しは既定ではなしで、With() で変えられ、数字も含めて等しさの比較に使われる
        [Test]
        public void With_ChangesTenReturn()
        {
            DaifugoRuleSettings changed = DaifugoRuleSettings.Default.With(
                isTenReturnEnabled: true
            );

            Assert.IsFalse(DaifugoRuleSettings.Default.IsTenReturnEnabled);
            Assert.IsFalse(DaifugoRuleSettings.Basic.IsTenReturnEnabled);
            CollectionAssert.AreEqual(
                new[] { CardRank.Ten },
                DaifugoRuleSettings.Default.TenReturnRanks
            );
            Assert.IsTrue(changed.With(playerCount: 5).IsTenReturnEnabled);
            Assert.AreNotEqual(DaifugoRuleSettings.Default, changed);
            Assert.AreNotEqual(
                DaifugoRuleSettings.Default,
                DaifugoRuleSettings.Default.With(tenReturnRanks: new[] { CardRank.Jack })
            );
        }
    }
}
