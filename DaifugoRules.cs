using System;
using System.Collections.Generic;
using System.Linq;

namespace Zizo.Daifugo
{
    // 出せるかどうかの判定と、出せる手の列挙
    public static class DaifugoRules
    {
        // 革命になる、同じ数字の複数枚出しの枚数（これ以上）
        internal const int RevolutionCardCount = 4;

        // 階段革命になる、階段の枚数（これ以上）
        internal const int StairsRevolutionCardCount = 4;

        // 一揆になる、同じ数字の複数枚出しの枚数（これ以上）
        internal const int UprisingCardCount = 3;

        // 砂嵐になる、同じ数字（SandstormRanks）の枚数
        internal const int SandstormCardCount = 3;

        // 救急車になる、同じ数字（AmbulanceRanks）の枚数
        internal const int AmbulanceCardCount = 2;

        // ラッキーセブンになる、同じ数字（LuckySevenRanks）の枚数
        internal const int LuckySevenCardCount = 3;

        // 4 止めで出す枚数の、出た 8 の枚数に対する倍率
        internal const int FourStopCardCountMultiplier = 2;

        // 数字縛り（NumberLock）の差（差の数字縛りは DaifugoRuleSettings.StepNumberLockSteps）
        internal const int NumberLockStep = 1;

        // play を、context の場の上に出せるか（場が空なら、出し方の形が有効な限り常に出せる）
        // 同じ形・同じ枚数で、より強い場合だけ出せる
        // 強さが逆（革命中・11 バック中など）の場合は強さが逆になる（ジョーカーだけの手は最強のまま）
        // 縛り中は、縛られたスートの手しか出せない
        // 数字縛り中は、縛られた数字より 1 つ（差の数字縛りでは LockedRankStep だけ）強い数字の手（ジョーカーだけの手はその数字の代わりで、その数字がなくても出せる）しか出せない（強さは比べない）
        // ただし、ジョーカーだけの手の上にジョーカーだけの手は、数字縛り中も出せない（ジョーカーより強い手はない）
        // スペ 3 返しが有効な場合、ジョーカーだけの手の上に、同じ枚数のスペ 3 返しのカード（SpadeThreeReturnCards、既定は♠3）を出せる
        // 砂嵐が有効な場合、3 枚出しの上に砂嵐の数字（SandstormRanks、既定は 3）を 3 枚、強さ（と数字縛り）に関係なく出せる（縛りには従う）
        // 階段・エンペラーが無効な場合、その形は出せない
        // 偶奇場の場合、今の場に合う数字の手（ジョーカーだけの手はどちらでもよい）しか出せない。スペ 3 返しだけは、場に関係なく出せる
        // 10 封じ中は、一番強い数字（強さが逆の時は一番弱い数字）とジョーカーを含む手は出せない（スペ 3 返し・砂嵐でも出せない）
        // 6 バリア中は、スペ 3 返し・砂嵐の効果がないので、普通の強さで比べる
        public static bool CanBeat(CardPlay play, DaifugoPlayContext context)
        {
            if (play == null)
            {
                throw new ArgumentNullException(nameof(play));
            }

            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            if (!IsPlayTypeEnabled(play, context.Settings))
            {
                return false;
            }

            CardPlay fieldPlay = context.FieldPlay;
            if (fieldPlay == null)
            {
                return MatchesFieldParity(play, context);
            }

            if (!MatchesSuitLock(play, context) || !MatchesColorLock(play, context))
            {
                return false;
            }

            if (context.IsTenSealed && play.Cards.Any(card => IsTenSealedCard(card, context)))
            {
                return false;
            }

            if (!context.IsSixBarrier && CausesSpadeThreeReturn(play, fieldPlay, context.Settings))
            {
                return true;
            }

            if (!MatchesFieldParity(play, context))
            {
                return false;
            }

            if (
                !context.IsSixBarrier
                && CausesSandstorm(play, context.Settings)
                && fieldPlay.Type == PlayType.Group
                && fieldPlay.Count == SandstormCardCount
            )
            {
                return true;
            }

            if (CausesAssassination(play, context))
            {
                return true;
            }

            bool isReversed = context.IsStrengthReversed;
            if (context.LockedRank != null)
            {
                return play.Type == fieldPlay.Type
                    && play.Count == fieldPlay.Count
                    && !(play.IsJokerOnly && fieldPlay.IsJokerOnly)
                    && MatchesNumberLock(
                        play,
                        context.LockedRank.Value,
                        isReversed,
                        context.LockedRankStep
                    );
            }

            return play.Type == fieldPlay.Type
                && play.Count == fieldPlay.Count
                && GetStrength(play, isReversed) > GetStrength(fieldPlay, isReversed);
        }

        // 強さが逆かどうかを考えた強さ（大きいほど強い）。同じ形・同じ枚数の出し方どうしで比べる
        // isReversed の場合は数字の強さが逆になる。ジョーカーだけの手は、逆の場合も最強のまま
        public static int GetStrength(CardPlay play, bool isReversed)
        {
            if (play == null)
            {
                throw new ArgumentNullException(nameof(play));
            }

            if (!isReversed || play.IsJokerOnly)
            {
                return play.Strength;
            }

            return -play.Strength;
        }

        // 革命になる手か（同じ数字の 4 枚以上の複数枚出し。ジョーカーを含めてよい）
        // 革命が有効かどうかは見ないので、DaifugoRuleSettings.IsRevolutionEnabled と合わせて使う
        public static bool IsRevolutionPlay(CardPlay play)
        {
            if (play == null)
            {
                throw new ArgumentNullException(nameof(play));
            }

            return play.Type == PlayType.Group && play.Count >= RevolutionCardCount;
        }

        // ルール設定で、play が革命になる手か（革命が有効なら同じ数字の 4 枚以上、階段革命が有効なら 4 枚以上の階段）
        // 革命と階段革命は別のルールで、片方だけ有効にしてもよい
        public static bool CausesRevolution(CardPlay play, DaifugoRuleSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            return (settings.IsRevolutionEnabled && IsRevolutionPlay(play))
                || (settings.IsStairsRevolutionEnabled && IsStairsRevolutionPlay(play));
        }

        // ルール設定で、title の身分のプレイヤーが play を出すと一揆になるか（一揆が有効で、大貧民が同じ数字の 3 枚以上を出した）
        // title は前のゲームの身分（1 ゲーム目など、身分がなければ null で、一揆にならない）
        // 革命になる手（CausesRevolution）は一揆にしない（同じ手で 2 回入れ替わらないように）。革命になるかどうかは、この 2 つを合わせて見る
        public static bool CausesUprising(
            CardPlay play,
            DaifugoRuleSettings settings,
            DaifugoTitle? title
        )
        {
            if (play == null)
            {
                throw new ArgumentNullException(nameof(play));
            }

            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            return settings.IsUprisingEnabled
                && title == DaifugoTitle.Daihinmin
                && play.Type == PlayType.Group
                && play.Count >= UprisingCardCount
                && !CausesRevolution(play, settings);
        }

        // 階段革命になる手か（4 枚以上の階段。ジョーカーを含めてよい）
        // 階段革命が有効かどうかは見ないので、CausesRevolution() と合わせて使う
        public static bool IsStairsRevolutionPlay(CardPlay play)
        {
            if (play == null)
            {
                throw new ArgumentNullException(nameof(play));
            }

            return play.Type == PlayType.Stairs && play.Count >= StairsRevolutionCardCount;
        }

        // 禁止上がりのカードか（このカードを含む手で上がると反則上がり）。禁止上がりが有効かどうかは見ない
        // ジョーカー、一番強い数字（あり得るカードの中で一番強い数字。通常の山札では 2、isReversed なら 3）、8 切りが有効なら 8 切りの数字（EightCutRanks）
        // スペ 3 返しのカードは、出し方で決まるので IsForbiddenFinishPlay() で判定する
        public static bool IsForbiddenFinishCard(
            Card card,
            bool isReversed,
            DaifugoRuleSettings settings
        )
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            if (card.IsJoker)
            {
                return true;
            }

            CardRank strongestRank = isReversed ? settings.WeakestRank : settings.StrongestRank;
            return card.Rank == strongestRank
                || (settings.IsEightCutEnabled && settings.EightCutRanks.Contains(card.Rank));
        }

        // ルール設定で禁止上がりが有効で、play を context の場に出す時、上がりに使えない手か
        // （手札が play だけの時に出すと反則上がり）。禁止のカードは、出す前の強さの向きで決まる
        // 6 バリア中は、どのカードで上がっても反則にならない
        public static bool IsForbiddenFinishPlay(CardPlay play, DaifugoPlayContext context)
        {
            if (play == null)
            {
                throw new ArgumentNullException(nameof(play));
            }

            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            DaifugoRuleSettings settings = context.Settings;
            if (!settings.IsForbiddenFinishEnabled)
            {
                return false;
            }

            if (context.IsSixBarrier)
            {
                return false;
            }

            return play.Cards.Any(card =>
                    IsForbiddenFinishCard(card, context.IsStrengthReversed, settings)
                ) || CausesSpadeThreeReturn(play, context.FieldPlay, settings);
        }

        // ルール設定で禁止上がりが有効で、hand から play を出すと残りの手札が禁止のカードだけになる（後で反則上がりになる）か
        // 強さが逆かどうかは、上がる時の状態が分からないため、呼び出し側が見込みで渡す（革命の状態など）
        public static bool LeavesOnlyForbiddenCards(
            IReadOnlyList<Card> hand,
            CardPlay play,
            bool isReversed,
            DaifugoRuleSettings settings
        )
        {
            if (hand == null)
            {
                throw new ArgumentNullException(nameof(hand));
            }

            if (play == null)
            {
                throw new ArgumentNullException(nameof(play));
            }

            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            if (!settings.IsForbiddenFinishEnabled)
            {
                return false;
            }

            List<Card> remaining = hand.ToList();
            foreach (Card card in play.Cards)
            {
                remaining.Remove(card);
            }

            return remaining.Count > 0
                && remaining.All(card => IsForbiddenFinishCard(card, isReversed, settings));
        }

        // ルール設定でスペ 3 返しが有効で、play がスペ 3 返しになる手か
        // （場がジョーカーだけの手の時に、スペ 3 返しのカード（SpadeThreeReturnCards、既定は♠3）だけを同じ枚数出す。ジョーカーはその代わりにならない）
        public static bool CausesSpadeThreeReturn(
            CardPlay play,
            CardPlay fieldPlay,
            DaifugoRuleSettings settings
        )
        {
            if (play == null)
            {
                throw new ArgumentNullException(nameof(play));
            }

            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            return settings.IsSpadeThreeReturnEnabled
                && fieldPlay != null
                && fieldPlay.IsJokerOnly
                && play.Type == PlayType.Group
                && play.Count == fieldPlay.Count
                && play.Cards.All(card => settings.SpadeThreeReturnCards.Contains(card));
        }

        // ルール設定で暗殺が有効で、play が context の場の手を暗殺する手か（強さに関係なく出せる）
        // 場の手が一番強い数字（強さが逆の時は一番弱い数字）の同じ数字の組で、play が一番弱い数字（逆なら一番強い数字）の同じ枚数の組
        // ジョーカーで補ってよい（どちらもジョーカーだけの手は含まない）。数字縛り中と 6 バリア中は起きない
        public static bool CausesAssassination(CardPlay play, DaifugoPlayContext context)
        {
            if (play == null)
            {
                throw new ArgumentNullException(nameof(play));
            }

            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            DaifugoRuleSettings settings = context.Settings;
            CardPlay fieldPlay = context.FieldPlay;
            if (
                !settings.IsAssassinationEnabled
                || context.IsSixBarrier
                || context.LockedRank != null
                || fieldPlay == null
            )
            {
                return false;
            }

            CardRank strongestRank = context.IsStrengthReversed
                ? settings.WeakestRank
                : settings.StrongestRank;
            CardRank weakestRank = context.IsStrengthReversed
                ? settings.StrongestRank
                : settings.WeakestRank;
            return IsGroupOf(fieldPlay, new[] { strongestRank }, fieldPlay.Count)
                && IsGroupOf(play, new[] { weakestRank }, fieldPlay.Count);
        }

        // ルール設定で 11 バックが有効で、play が 11 バックになる手か
        // （11 バックの数字（ElevenBackRanks、既定は J）を含む手。ジョーカーで補った数字も含む。ジョーカーだけの手は含まない）
        public static bool CausesElevenBack(CardPlay play, DaifugoRuleSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            return settings.IsElevenBackEnabled && GetRankCount(play, settings.ElevenBackRanks) > 0;
        }

        // ルール設定で 8 切りが有効で、play が 8 切りになる手か
        // （8 切りの数字（EightCutRanks、既定は 8）の 1 枚出し・複数枚出し。ジョーカーで補った数字も含む。ジョーカーだけの手は含まない）
        // 8 を含む階段・エンペラーは 8 切りにならない（公式ルールと同じ）
        public static bool CausesEightCut(CardPlay play, DaifugoRuleSettings settings)
        {
            if (play == null)
            {
                throw new ArgumentNullException(nameof(play));
            }

            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            return settings.IsEightCutEnabled
                && play.Type == PlayType.Group
                && GetRankCount(play, settings.EightCutRanks) > 0;
        }

        // ルール設定で 6 戻しが有効で、play が 6 戻しになる手か（11 バック中かどうかは見ない）
        // （6 戻しの数字（SixReturnRanks、既定は 6）を含む手。ジョーカーで補った数字も含む。ジョーカーだけの手は含まない）
        public static bool CausesSixReturn(CardPlay play, DaifugoRuleSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            return settings.IsSixReturnEnabled && GetRankCount(play, settings.SixReturnRanks) > 0;
        }

        // ルール設定で Q 解きが有効で、play が Q 解きになる手か（縛られているかどうかは見ない）
        // （Q 解きの数字（QueenUnlockRanks、既定は Q）を含む手。ジョーカーで補った数字も含む。ジョーカーだけの手は含まない）
        public static bool CausesQueenUnlock(CardPlay play, DaifugoRuleSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            return settings.IsQueenUnlockEnabled
                && GetRankCount(play, settings.QueenUnlockRanks) > 0;
        }

        // ルール設定で 10 封じが有効で、play が 10 封じになる手か（10 封じ中かどうかは見ない）
        // （10 封じの数字（TenSealRanks、既定は 10）を含む手。ジョーカーで補った数字も含む。ジョーカーだけの手は含まない）
        public static bool CausesTenSeal(CardPlay play, DaifugoRuleSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            return settings.IsTenSealEnabled && GetRankCount(play, settings.TenSealRanks) > 0;
        }

        // ルール設定で 6 バリアが有効で、play が 6 バリアになる手か（6 バリア中かどうかは見ない）
        // （6 バリアの数字（SixBarrierRanks、既定は 6）を含む手。ジョーカーで補った数字も含む。ジョーカーだけの手は含まない）
        public static bool CausesSixBarrier(CardPlay play, DaifugoRuleSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            return settings.IsSixBarrierEnabled && GetRankCount(play, settings.SixBarrierRanks) > 0;
        }

        // ルール設定で A 回しが有効な時に、play で起きる A 回しで全員が渡す枚数（A 回しの数字（AceRotationRanks、既定は A）の枚数。ジョーカーで補った数字も含む）
        // 無効な場合・その数字を含まない場合は 0
        public static int GetAceRotationCardCount(CardPlay play, DaifugoRuleSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            return settings.IsAceRotationEnabled
                ? GetRankCount(play, settings.AceRotationRanks)
                : 0;
        }

        // ルール設定で K 拾いが有効な時に、play で起きる K 拾いで各プレイヤーが取る枚数（K 拾いの数字（KingPickupRanks、既定は K）の枚数。ジョーカーで補った数字も含む）
        // 無効な場合・その数字を含まない場合は 0
        public static int GetKingPickupCardCount(CardPlay play, DaifugoRuleSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            return settings.IsKingPickupEnabled ? GetRankCount(play, settings.KingPickupRanks) : 0;
        }

        // ルール設定でジョーカー請求が有効な時に、play で次のプレイヤーに請求するジョーカーの枚数
        // （ジョーカー請求の数字（JokerClaimRanks、既定は 4）の枚数。ジョーカーで補った数字も含む）。無効な場合・その数字を含まない場合は 0
        public static int GetJokerClaimCardCount(CardPlay play, DaifugoRuleSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            return settings.IsJokerClaimEnabled ? GetRankCount(play, settings.JokerClaimRanks) : 0;
        }

        // ルール設定で K 牧師が有効な時に、play で全員が次のプレイヤーに渡す枚数
        // （K 牧師の数字（PassAroundRanks、既定は K）の枚数。ジョーカーで補った数字も含む）。無効な場合・その数字を含まない場合は 0
        public static int GetPassAroundCardCount(CardPlay play, DaifugoRuleSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            return settings.IsPassAroundEnabled ? GetRankCount(play, settings.PassAroundRanks) : 0;
        }

        // ルール設定で 4 爆破が有効な時に、play で場を取ったら 4 爆破で捨てる枚数（4 爆破の数字（FourBlastRanks、既定は 4）の枚数。ジョーカーで補った数字も含む）
        // 無効な場合・その数字を含まない場合は 0
        public static int GetFourBlastCardCount(CardPlay play, DaifugoRuleSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            return settings.IsFourBlastEnabled ? GetRankCount(play, settings.FourBlastRanks) : 0;
        }

        // 10 封じで出せなくなるカードか（ジョーカーと、今の強さの向きで一番強い数字。通常の山札では 2、強さが逆なら 3）
        // 10 封じ中かどうかは見ないので、DaifugoPlayContext.IsTenSealed と合わせて使う
        public static bool IsTenSealedCard(Card card, DaifugoPlayContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            if (card.IsJoker)
            {
                return true;
            }

            DaifugoRuleSettings settings = context.Settings;
            CardRank strongestRank = context.IsStrengthReversed
                ? settings.WeakestRank
                : settings.StrongestRank;
            return card.Rank == strongestRank;
        }

        // ルール設定で砂嵐が有効で、play が砂嵐になる手か
        // （砂嵐の数字（SandstormRanks、既定は 3）の 3 枚出し。ジョーカーで補ってよい。ジョーカーだけの手は含まない）
        public static bool CausesSandstorm(CardPlay play, DaifugoRuleSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            return settings.IsSandstormEnabled
                && IsGroupOf(play, settings.SandstormRanks, SandstormCardCount);
        }

        // ルール設定で救急車が有効で、play が救急車になる手か
        // （救急車の数字（AmbulanceRanks、既定は 9）の 2 枚出し。ジョーカーで補ってよい。ジョーカーだけの手は含まない）
        public static bool CausesAmbulance(CardPlay play, DaifugoRuleSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            return settings.IsAmbulanceEnabled
                && IsGroupOf(play, settings.AmbulanceRanks, AmbulanceCardCount);
        }

        // ルール設定でラッキーセブンが有効で、play がラッキーセブンになる手か
        // （ラッキーセブンの数字（LuckySevenRanks、既定は 7）のちょうど 3 枚出し。ジョーカーで補ってよい。ジョーカーだけの手は含まない）
        public static bool CausesLuckySeven(CardPlay play, DaifugoRuleSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            return settings.IsLuckySevenEnabled
                && IsGroupOf(play, settings.LuckySevenRanks, LuckySevenCardCount);
        }

        // 出すと、その場で場が流れる手か（8 切り・スペ 3 返し・砂嵐・救急車。fieldPlay は出す前の場の手）
        public static bool CausesFieldClear(
            CardPlay play,
            CardPlay fieldPlay,
            DaifugoRuleSettings settings
        )
        {
            return CausesEightCut(play, settings)
                || CausesFieldClearWithoutEightCut(play, fieldPlay, settings);
        }

        // 8 切り以外の理由（スペ 3 返し・砂嵐・救急車）で、出すとその場で場が流れる手か（7 カウンターで 8 切りを取り消しても流れるか）
        internal static bool CausesFieldClearWithoutEightCut(
            CardPlay play,
            CardPlay fieldPlay,
            DaifugoRuleSettings settings
        )
        {
            return CausesSpadeThreeReturn(play, fieldPlay, settings)
                || CausesSandstorm(play, settings)
                || CausesAmbulance(play, settings);
        }

        // eightCutPlay（8 切りになった手）を 4 止めで返す時に出す枚数（8 切りの数字（EightCutRanks）の枚数の 2 倍。8 切りにならない手は 0）
        public static int GetFourStopCardCount(CardPlay eightCutPlay, DaifugoRuleSettings settings)
        {
            if (eightCutPlay == null)
            {
                throw new ArgumentNullException(nameof(eightCutPlay));
            }

            if (!CausesEightCut(eightCutPlay, settings))
            {
                return 0;
            }

            return GetRankCount(eightCutPlay, settings.EightCutRanks) * FourStopCardCountMultiplier;
        }

        // effect（数字・カードで起きる特殊ルールの効果）を起こすのに、1 回の手でそろえる、効果の数字・カードの最小の枚数（ジョーカーで補ってよい）
        // 砂嵐・ラッキーセブンは 3 枚、救急車は 2 枚、4 止めは 8 切りの 8 が 1 枚の時の 2 枚。それ以外の効果は 1 枚
        public static int GetRequiredCardCount(DaifugoActionEvent effect)
        {
            switch (effect)
            {
                case DaifugoActionEvent.Sandstorm:
                    return SandstormCardCount;
                case DaifugoActionEvent.Ambulance:
                    return AmbulanceCardCount;
                case DaifugoActionEvent.LuckySeven:
                    return LuckySevenCardCount;
                case DaifugoActionEvent.FourStop:
                    return FourStopCardCountMultiplier;
                default:
                    return 1;
            }
        }

        // ルール設定で 4 止めが有効で、play が eightCutPlay（8 切りになった手）を返す 4 止めか
        // （4 止めの数字（FourStopRanks、既定は 4）を、GetFourStopCardCount() 枚そろえた手。ジョーカーで補ってよい。ジョーカーだけの手は含まない）
        public static bool IsFourStop(
            CardPlay play,
            CardPlay eightCutPlay,
            DaifugoRuleSettings settings
        )
        {
            if (play == null)
            {
                throw new ArgumentNullException(nameof(play));
            }

            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            return settings.IsFourStopEnabled
                && IsGroupOf(
                    play,
                    settings.FourStopRanks,
                    GetFourStopCardCount(eightCutPlay, settings)
                );
        }

        // ルール設定で 7 カウンターが有効で、play が eightCutPlay（8 切りになった手）を返す 7 カウンターか
        // （7 カウンターのカード（SevenCounterCards、既定は♦7）1 枚）
        public static bool IsSevenCounter(
            CardPlay play,
            CardPlay eightCutPlay,
            DaifugoRuleSettings settings
        )
        {
            if (play == null)
            {
                throw new ArgumentNullException(nameof(play));
            }

            if (eightCutPlay == null)
            {
                throw new ArgumentNullException(nameof(eightCutPlay));
            }

            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            return settings.IsSevenCounterEnabled
                && CausesEightCut(eightCutPlay, settings)
                && play.Type == PlayType.Group
                && play.Count == 1
                && settings.SevenCounterCards.Contains(play.Cards[0]);
        }

        // ルール設定で 10 返しが有効で、play が eightCutPlay（8 切りになった手）を返す 10 返しか
        // （10 返しの数字（TenReturnRanks、既定は 10）を、出た 8 と同じ枚数・同じスートでそろえた手。ジョーカーで補ってよい。ジョーカーだけの手は含まない）
        public static bool IsTenReturn(
            CardPlay play,
            CardPlay eightCutPlay,
            DaifugoRuleSettings settings
        )
        {
            if (play == null)
            {
                throw new ArgumentNullException(nameof(play));
            }

            if (eightCutPlay == null)
            {
                throw new ArgumentNullException(nameof(eightCutPlay));
            }

            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            if (
                !settings.IsTenReturnEnabled
                || !CausesEightCut(eightCutPlay, settings)
                || !IsGroupOf(
                    play,
                    settings.TenReturnRanks,
                    GetRankCount(eightCutPlay, settings.EightCutRanks)
                )
            )
            {
                return false;
            }

            // 出た 8 のスートを 1 枚ずつ、同じスートの 10 かジョーカーで受ける（8 の代わりのジョーカーの分は、どのスートでもよい）
            List<CardSuit> remainingSuits = play
                .Cards.Where(card => !card.IsJoker)
                .Select(card => card.Suit)
                .ToList();
            int missingCount = GetTenReturnSuits(eightCutPlay, settings)
                .Count(suit => !remainingSuits.Remove(suit));
            return missingCount <= play.Cards.Count(card => card.IsJoker);
        }

        // 10 返しで、出す 10 にそろえるスート（8 切りの数字として出したカードのスート。8 の代わりのジョーカーは含まない）
        private static List<CardSuit> GetTenReturnSuits(
            CardPlay eightCutPlay,
            DaifugoRuleSettings settings
        )
        {
            return eightCutPlay
                .Cards.Where(card => !card.IsJoker && settings.EightCutRanks.Contains(card.Rank))
                .Select(card => card.Suit)
                .ToList();
        }

        // hand から出せる、eightCutPlay（8 切りになった手）を返す手（4 止め・10 返し・7 カウンター）を全て返す（返せなければ空）
        // 4 止め・10 返しが先で、数字ごとに 1 つ（ジョーカーはなるべく使わず、弱いカードから使う）。7 カウンターはカードごとに 1 つ
        public static IReadOnlyList<CardPlay> GetEightCutCounters(
            IReadOnlyList<Card> hand,
            CardPlay eightCutPlay,
            DaifugoRuleSettings settings
        )
        {
            if (hand == null)
            {
                throw new ArgumentNullException(nameof(hand));
            }

            if (eightCutPlay == null)
            {
                throw new ArgumentNullException(nameof(eightCutPlay));
            }

            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            var counters = new List<CardPlay>();
            if (!CausesEightCut(eightCutPlay, settings))
            {
                return counters;
            }

            List<Card> sortedHand = hand.ToList();
            sortedHand.Sort(Card.CompareByStrength);
            if (settings.IsFourStopEnabled)
            {
                int count = GetFourStopCardCount(eightCutPlay, settings);
                List<Card> jokers = sortedHand.Where(card => card.IsJoker).ToList();
                foreach (CardRank rank in settings.FourStopRanks)
                {
                    List<Card> cards = sortedHand
                        .Where(card => !card.IsJoker && card.Rank == rank)
                        .Take(count)
                        .ToList();
                    if (cards.Count == 0 || cards.Count + jokers.Count < count)
                    {
                        continue;
                    }

                    cards.AddRange(jokers.Take(count - cards.Count));
                    CardPlay fourStop = PlayAnalyzer
                        .Analyze(cards)
                        .FirstOrDefault(play => IsFourStop(play, eightCutPlay, settings));
                    if (fourStop != null)
                    {
                        counters.Add(fourStop);
                    }
                }
            }

            if (settings.IsTenReturnEnabled)
            {
                int count = GetRankCount(eightCutPlay, settings.EightCutRanks);
                List<CardSuit> suits = GetTenReturnSuits(eightCutPlay, settings);
                foreach (CardRank rank in settings.TenReturnRanks)
                {
                    // 同じスートの 10 → 足りないスートはジョーカー → 8 の代わりのジョーカーの分は残りの 10 → ジョーカーの順に使う
                    List<Card> tens = sortedHand
                        .Where(card => !card.IsJoker && card.Rank == rank)
                        .ToList();
                    List<Card> jokers = sortedHand.Where(card => card.IsJoker).ToList();
                    var cards = new List<Card>();
                    int missingCount = 0;
                    foreach (CardSuit suit in suits)
                    {
                        int index = tens.FindIndex(card => card.Suit == suit);
                        if (index < 0)
                        {
                            missingCount++;
                            continue;
                        }

                        cards.Add(tens[index]);
                        tens.RemoveAt(index);
                    }

                    int freeCount = count - suits.Count;
                    int freeTenCount = Math.Min(tens.Count, freeCount);
                    cards.AddRange(tens.Take(freeTenCount));
                    missingCount += freeCount - freeTenCount;
                    if (missingCount > jokers.Count || cards.Count == 0)
                    {
                        continue;
                    }

                    cards.AddRange(jokers.Take(missingCount));
                    CardPlay tenReturn = PlayAnalyzer
                        .Analyze(cards)
                        .FirstOrDefault(play => IsTenReturn(play, eightCutPlay, settings));
                    if (tenReturn != null)
                    {
                        counters.Add(tenReturn);
                    }
                }
            }

            if (settings.IsSevenCounterEnabled)
            {
                foreach (Card card in settings.SevenCounterCards.Where(sortedHand.Contains))
                {
                    counters.Add(PlayAnalyzer.Analyze(new[] { card })[0]);
                }
            }

            return counters;
        }

        // cards が、eightCutPlay（8 切りになった手）を返す手（4 止め・10 返し・7 カウンター）になる場合は、その出し方を返す（ならない場合は null）
        public static CardPlay FindEightCutCounter(
            IReadOnlyList<Card> cards,
            CardPlay eightCutPlay,
            DaifugoRuleSettings settings
        )
        {
            if (cards == null)
            {
                throw new ArgumentNullException(nameof(cards));
            }

            if (eightCutPlay == null)
            {
                throw new ArgumentNullException(nameof(eightCutPlay));
            }

            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            return PlayAnalyzer
                .Analyze(cards)
                .FirstOrDefault(play =>
                    IsFourStop(play, eightCutPlay, settings)
                    || IsTenReturn(play, eightCutPlay, settings)
                    || IsSevenCounter(play, eightCutPlay, settings)
                );
        }

        // 手のスート（ジョーカーを除く。階段は階段のスート 1 つ）
        internal static IReadOnlyList<CardSuit> GetSuits(CardPlay play)
        {
            if (play == null)
            {
                throw new ArgumentNullException(nameof(play));
            }

            if (play.Type == PlayType.Stairs)
            {
                return new[] { play.StairsSuit };
            }

            return play
                .Cards.Where(card => !card.IsJoker)
                .Select(card => card.Suit)
                .Distinct()
                .OrderBy(suit => suit)
                .ToList();
        }

        // ルール設定で、スートの縛りが起きるか（縛りか片縛りのどちらかが有効。片縛りは、スートが全て同じ時の縛りも含む）
        internal static bool HasSuitLock(DaifugoRuleSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            return settings.IsSuitLockEnabled || settings.IsPartialSuitLockEnabled;
        }

        // context の縛りに合う手か（縛られていなければ常に true）
        // 全縛り（片縛りなし）: 手のスートが全て縛られたスートで、縛られたスートを全て含む。ジョーカーはどのスートの代わりにもなる
        // （同じカードが複数ある山札で、♠♥ 縛りに♠♠ を出せないように、足りないスートの数も見る）
        // 片縛り: 縛られたスートを全て含む（残りのカードのスートは何でもよい）。足りないスートはジョーカーで補える（階段は補えない）
        internal static bool MatchesSuitLock(CardPlay play, DaifugoPlayContext context)
        {
            if (play == null)
            {
                throw new ArgumentNullException(nameof(play));
            }

            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            IReadOnlyList<CardSuit> lockedSuits = context.LockedSuits;
            if (lockedSuits.Count == 0)
            {
                return true;
            }

            IReadOnlyList<CardSuit> suits = GetSuits(play);
            if (!context.Settings.IsPartialSuitLockEnabled && !suits.All(lockedSuits.Contains))
            {
                return false;
            }

            int missingCount = lockedSuits.Count(suit => !suits.Contains(suit));
            int substituteCount =
                play.Type == PlayType.Group ? play.Cards.Count(card => card.IsJoker) : 0;
            return missingCount <= substituteCount;
        }

        // context の場の上に play を出した時に縛りになるなら、縛られるスートを返す（ならなければ空）
        // 縛りになるのは（エンペラーを除く）、同じスートの階段どうしか、ジョーカーを含まない複数枚出し（1 枚出しを含む）どうしでスートが同じ場合
        // 片縛りが有効な場合、複数枚出しはスートの一部だけが同じでも、同じスートで縛りになる
        // 縛りが有効かどうか・もう縛られているかは見ないので、HasSuitLock() と合わせて使う
        internal static IReadOnlyList<CardSuit> GetNewSuitLock(
            CardPlay play,
            DaifugoPlayContext context
        )
        {
            if (play == null)
            {
                throw new ArgumentNullException(nameof(play));
            }

            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            // エンペラーはスートが全て違うので、縛りにはならない
            CardPlay fieldPlay = context.FieldPlay;
            if (
                fieldPlay == null
                || play.Type == PlayType.Emperor
                || play.Type != fieldPlay.Type
                || play.Count != fieldPlay.Count
            )
            {
                return Array.Empty<CardSuit>();
            }

            if (play.Type == PlayType.Group && (play.ContainsJoker || fieldPlay.ContainsJoker))
            {
                return Array.Empty<CardSuit>();
            }

            IReadOnlyList<CardSuit> suits = GetSuits(play);
            IReadOnlyList<CardSuit> fieldSuits = GetSuits(fieldPlay);
            if (context.Settings.IsPartialSuitLockEnabled)
            {
                return suits.Where(fieldSuits.Contains).ToList();
            }

            return suits.SequenceEqual(fieldSuits) ? suits : Array.Empty<CardSuit>();
        }

        // スートの色（♠♣ が黒、♥♦ が赤）。ジョーカーには色がないので例外
        public static CardColor GetColor(CardSuit suit)
        {
            switch (suit)
            {
                case CardSuit.Spade:
                case CardSuit.Club:
                    return CardColor.Black;
                case CardSuit.Heart:
                case CardSuit.Diamond:
                    return CardColor.Red;
                default:
                    throw new ArgumentException("Joker has no color", nameof(suit));
            }
        }

        // 手のカードの色の組み合わせ（ジョーカーを除く。同じ色は枚数分並ぶ。Black, Red の順。階段は階段のスートの色 1 つ）
        internal static IReadOnlyList<CardColor> GetColors(CardPlay play)
        {
            if (play == null)
            {
                throw new ArgumentNullException(nameof(play));
            }

            if (play.Type == PlayType.Stairs)
            {
                return new[] { GetColor(play.StairsSuit) };
            }

            return play
                .Cards.Where(card => !card.IsJoker)
                .Select(card => GetColor(card.Suit))
                .OrderBy(color => color)
                .ToList();
        }

        // context の色縛りに合う手か（縛られていなければ常に true）
        // 手の色が、縛られた色の組み合わせと同じ（ジョーカーは足りない色の代わりになる。階段は補えない）
        internal static bool MatchesColorLock(CardPlay play, DaifugoPlayContext context)
        {
            if (play == null)
            {
                throw new ArgumentNullException(nameof(play));
            }

            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            IReadOnlyList<CardColor> lockedColors = context.LockedColors;
            if (lockedColors.Count == 0)
            {
                return true;
            }

            // 縛られた色を 1 枚ずつ手の色から取っていき、余った色があれば合わない。足りない色はジョーカーで補う
            List<CardColor> remaining = GetColors(play).ToList();
            int missingCount = 0;
            foreach (CardColor color in lockedColors)
            {
                if (!remaining.Remove(color))
                {
                    missingCount++;
                }
            }

            int substituteCount =
                play.Type == PlayType.Group ? play.Cards.Count(card => card.IsJoker) : 0;
            return remaining.Count == 0 && missingCount <= substituteCount;
        }

        // context の場の上に play を出した時に色縛りになるなら、縛られる色の組み合わせを返す（ならなければ空）
        // 縛りになるのは（エンペラーを除く）、同じ色の階段どうしか、ジョーカーを含まない複数枚出し（1 枚出しを含む）どうしで色の組み合わせが同じ場合
        // 色縛りが有効かどうか・もう縛られているかは見ない
        internal static IReadOnlyList<CardColor> GetNewColorLock(
            CardPlay play,
            DaifugoPlayContext context
        )
        {
            if (play == null)
            {
                throw new ArgumentNullException(nameof(play));
            }

            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            // エンペラーは色の組み合わせがいつも同じなので、縛りにはならない
            CardPlay fieldPlay = context.FieldPlay;
            if (
                fieldPlay == null
                || play.Type == PlayType.Emperor
                || play.Type != fieldPlay.Type
                || play.Count != fieldPlay.Count
            )
            {
                return Array.Empty<CardColor>();
            }

            if (play.Type == PlayType.Group && (play.ContainsJoker || fieldPlay.ContainsJoker))
            {
                return Array.Empty<CardColor>();
            }

            IReadOnlyList<CardColor> colors = GetColors(play);
            return colors.SequenceEqual(GetColors(fieldPlay)) ? colors : Array.Empty<CardColor>();
        }

        // context の場の上に play を出すと、新しく縛り（スート・色）が始まるか（Q 解きは見ない）
        internal static bool StartsLock(CardPlay play, DaifugoPlayContext context)
        {
            if (context.IsSuitLocked)
            {
                return false;
            }

            if (HasSuitLock(context.Settings) && GetNewSuitLock(play, context).Count > 0)
            {
                return true;
            }

            return context.Settings.IsColorLockEnabled
                && !context.IsColorLocked
                && GetNewColorLock(play, context).Count > 0;
        }

        // rank が奇数か偶数か（A = 1、2 = 2 として数える）
        public static DaifugoParity GetParity(CardRank rank)
        {
            if (rank == CardRank.None)
            {
                throw new ArgumentException("Rank must not be None", nameof(rank));
            }

            // A・2 は、強さの順に並べるために 14・15 になっているので、数字としての値に戻してから調べる
            int number = rank > CardRank.King ? rank - CardRank.King : (int)rank;
            return number % 2 == 0 ? DaifugoParity.Even : DaifugoParity.Odd;
        }

        // 偶奇場で、今の場に合う手か（偶奇場でなければ true）。奇数と偶数が混ざる階段・エンペラーは、どちらの場にも合わない
        internal static bool MatchesFieldParity(CardPlay play, DaifugoPlayContext context)
        {
            return context.FieldParity == null
                || play.IsJokerOnly
                || (
                    play.Type == PlayType.Group
                    && GetParity(play.LowestRank) == context.FieldParity.Value
                );
        }

        // ルール設定で、play の形（階段・エンペラー）を出してよいか（偶奇場では、どちらも出せない）
        internal static bool IsPlayTypeEnabled(CardPlay play, DaifugoRuleSettings settings)
        {
            if (play == null)
            {
                throw new ArgumentNullException(nameof(play));
            }

            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            switch (play.Type)
            {
                case PlayType.Stairs:
                    return settings.IsStairsEnabled && !settings.IsParityFieldEnabled;
                case PlayType.Emperor:
                    return settings.IsEmperorEnabled && !settings.IsParityFieldEnabled;
                default:
                    return true;
            }
        }

        // 選んだカードを context の場に出せる場合は、その出し方を返す（出せない場合は null）
        // 出し方が複数ある場合は、FindPlays() の先頭（Group を優先し、その中で今の強さの向きで一番強いもの）を選ぶ
        // （例: S6 S7 JK は、普段は 6-7-8、強さが逆の時は 5-6-7）
        public static CardPlay FindPlay(IReadOnlyList<Card> cards, DaifugoPlayContext context)
        {
            return FindPlays(cards, context).FirstOrDefault();
        }

        // 選んだカードを context の場に出せる出し方を全て返す（出せない場合は空）
        // ジョーカーの補い方（階段の端のジョーカーを上側・下側のどちらに補うかなど）が違うものは、別の出し方として返す
        // Group・Stairs・Emperor の順で、同じ形の中では今の強さの向きで強い順に並べる
        // （プレイヤーにジョーカーの補い方を選ばせる場合に使う）
        public static IReadOnlyList<CardPlay> FindPlays(
            IReadOnlyList<Card> cards,
            DaifugoPlayContext context
        )
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            return PlayAnalyzer
                .Analyze(cards)
                .Where(play => CanBeat(play, context))
                .OrderBy(play => play.Type)
                .ThenByDescending(play => GetStrength(play, context.IsStrengthReversed))
                .ToList();
        }

        // 手札から、context の場に出せる手を全て返す（弱い順。同じ強さなら枚数の少ない順）
        // 強さが逆の場合は、強さが逆になった順で判定・並べる。縛り中は、縛られたスートの手だけを返す
        // 階段・エンペラーが無効な場合、その形は返さない
        public static IReadOnlyList<CardPlay> GetLegalPlays(
            IReadOnlyList<Card> hand,
            DaifugoPlayContext context
        )
        {
            if (hand == null)
            {
                throw new ArgumentNullException(nameof(hand));
            }

            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            bool isReversed = context.IsStrengthReversed;
            var plays = new List<CardPlay>();
            var addedKeys = new HashSet<string>();
            foreach (
                List<Card> candidate in EnumerateCandidates(
                    hand,
                    context.FieldPlay,
                    context.Settings
                )
            )
            {
                foreach (CardPlay play in PlayAnalyzer.Analyze(candidate))
                {
                    if (!CanBeat(play, context))
                    {
                        continue;
                    }

                    // 同じカードでも、ジョーカーの補い方（強さ）が違えば別の手
                    if (addedKeys.Add(play.Key))
                    {
                        plays.Add(play);
                    }
                }
            }

            plays.Sort((left, right) => CompareByWeakness(left, right, isReversed));
            return plays;
        }

        // 数字縛りに合う手か（lockedRank より、今の強さの向きで step だけ強い数字の手。ジョーカーだけの手は、その数字の代わりになる）
        // step だけ強い数字がない（差が 1 なら、普段は 2、強さが逆の時は 3 で縛られている）場合は、ジョーカーだけの手しか出せない
        internal static bool MatchesNumberLock(
            CardPlay play,
            CardRank lockedRank,
            bool isReversed,
            int step
        )
        {
            if (play == null)
            {
                throw new ArgumentNullException(nameof(play));
            }

            if (play.Type != PlayType.Group)
            {
                return false;
            }

            if (play.IsJokerOnly)
            {
                return true;
            }

            CardRank? nextRank = GetNextRank(lockedRank, isReversed, step);
            return nextRank != null && play.LowestRank == nextRank.Value;
        }

        // rank より、強さの向きで step だけ強い数字（普段は大きい数字、強さが逆なら小さい数字。なければ null）
        internal static CardRank? GetNextRank(CardRank rank, bool isReversed, int step)
        {
            if (rank == CardRank.None)
            {
                throw new ArgumentException("Rank must not be None", nameof(rank));
            }

            int next = (int)rank + (isReversed ? -step : step);
            return next < (int)CardRank.Three || next > (int)CardRank.Two
                ? (CardRank?)null
                : (CardRank)next;
        }

        // context の場の上に play を出した時に数字縛りになるなら、縛られる数字（play の数字）を返す（ならなければ null）
        // 数字縛りになるのは、ジョーカーだけでない複数枚出し（1 枚出しを含む）どうしで、play が場の手より今の強さの向きでちょうど step だけ強い数字の場合
        // ルールが有効かどうか・もう縛られているかは見ないので、DaifugoRuleSettings.IsNumberLockEnabled / IsStepNumberLockEnabled と合わせて使う
        internal static CardRank? GetNewNumberLock(
            CardPlay play,
            DaifugoPlayContext context,
            int step
        )
        {
            if (play == null)
            {
                throw new ArgumentNullException(nameof(play));
            }

            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            CardPlay fieldPlay = context.FieldPlay;
            if (
                fieldPlay == null
                || play.Type != PlayType.Group
                || fieldPlay.Type != PlayType.Group
                || play.Count != fieldPlay.Count
                || play.IsJokerOnly
                || fieldPlay.IsJokerOnly
            )
            {
                return null;
            }

            return
                GetNextRank(fieldPlay.LowestRank, context.IsStrengthReversed, step)
                == play.LowestRank
                ? play.LowestRank
                : (CardRank?)null;
        }

        // 手の中で rank として出したカードの枚数（ジョーカーで補った分も含む。ジョーカーだけの手は 0）
        // 複数枚出しはそろえた数字ならその枚数、階段は rank を含めば 1 枚。5 スキップ・7 渡し・9 戻し・10 捨て・Q ボンバーの枚数に使う
        public static int GetRankCount(CardPlay play, CardRank rank)
        {
            if (play == null)
            {
                throw new ArgumentNullException(nameof(play));
            }

            if (!ContainsRank(play, rank))
            {
                return 0;
            }

            return play.Type == PlayType.Group ? play.Count : 1;
        }

        // 手の中で ranks のどれかとして出したカードの枚数（数字ごとの GetRankCount() の合計。同じ数字が重複していても 1 回だけ数える）
        // 例: ranks が 4・7 の時、4 5 6 7 の階段は 2 枚、7 の 2 枚出しは 2 枚
        // 特殊カードの効果が起きる数字（DaifugoRuleSettings.EightCutRanks など）を渡して、効果が起きるか・何枚分かを調べる
        public static int GetRankCount(CardPlay play, IEnumerable<CardRank> ranks)
        {
            if (play == null)
            {
                throw new ArgumentNullException(nameof(play));
            }

            if (ranks == null)
            {
                throw new ArgumentNullException(nameof(ranks));
            }

            return ranks.Distinct().Sum(rank => GetRankCount(play, rank));
        }

        // ルール設定で天変地異が有効で、hand が天変地異になる手札か
        // （天変地異の数字（CataclysmRanks、既定は 3〜10）のカードだけ。ジョーカーを含まない。空の手札は含まない）
        public static bool CausesCataclysm(IReadOnlyList<Card> hand, DaifugoRuleSettings settings)
        {
            if (hand == null)
            {
                throw new ArgumentNullException(nameof(hand));
            }

            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            return settings.IsCataclysmEnabled
                && hand.Count > 0
                && hand.All(card => !card.IsJoker && settings.CataclysmRanks.Contains(card.Rank));
        }

        // 手札から強い順に count 枚を返す（カード交換で、強いカードを渡す時に使う）
        public static IReadOnlyList<Card> GetStrongestCards(IReadOnlyList<Card> hand, int count)
        {
            if (hand == null)
            {
                throw new ArgumentNullException(nameof(hand));
            }

            if (count < 0 || count > hand.Count)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(count),
                    count,
                    "Count exceeds the hand size"
                );
            }

            List<Card> sorted = hand.ToList();
            sorted.Sort((left, right) => Card.CompareByStrength(right, left));
            return sorted.Take(count).ToList();
        }

        // 手札のうち、カード交換で渡せるカード（DaifugoRuleSettings.UnexchangeableCards 以外）
        public static IReadOnlyList<Card> GetExchangeableCards(
            IReadOnlyList<Card> hand,
            DaifugoRuleSettings settings
        )
        {
            if (hand == null)
            {
                throw new ArgumentNullException(nameof(hand));
            }

            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            return hand.Where(card => !settings.UnexchangeableCards.Contains(card)).ToList();
        }

        // cards が hand に含まれているか（同じカードが複数ある場合は枚数も見る）
        public static bool ContainsAll(IReadOnlyList<Card> hand, IReadOnlyList<Card> cards)
        {
            var remaining = hand.ToList();
            foreach (Card card in cards)
            {
                if (!remaining.Remove(card))
                {
                    return false;
                }
            }

            return true;
        }

        // ranks のどれかの数字を count 枚そろえた複数枚出しか（ジョーカーで補ってよい。ジョーカーだけの手は含まない）
        private static bool IsGroupOf(CardPlay play, IReadOnlyList<CardRank> ranks, int count)
        {
            if (play == null)
            {
                throw new ArgumentNullException(nameof(play));
            }

            return play.Type == PlayType.Group
                && play.Count == count
                && !play.IsJokerOnly
                && ranks.Contains(play.LowestRank);
        }

        // 手に rank の数字が含まれるか（ジョーカーで補った数字も含む。ジョーカーだけの手は含まない）
        private static bool ContainsRank(CardPlay play, CardRank rank)
        {
            if (play == null)
            {
                throw new ArgumentNullException(nameof(play));
            }

            return !play.IsJokerOnly && play.LowestRank <= rank && rank <= play.HighestRank;
        }

        private static int CompareByWeakness(CardPlay left, CardPlay right, bool isReversed)
        {
            int strengthComparison = GetStrength(left, isReversed)
                .CompareTo(GetStrength(right, isReversed));
            if (strengthComparison != 0)
            {
                return strengthComparison;
            }

            int countComparison = left.Count.CompareTo(right.Count);
            if (countComparison != 0)
            {
                return countComparison;
            }

            return left.Type.CompareTo(right.Type);
        }

        // 出し方の候補になるカードの組み合わせを列挙する（重複や出せないものを含む）
        private static IEnumerable<List<Card>> EnumerateCandidates(
            IReadOnlyList<Card> hand,
            CardPlay fieldPlay,
            DaifugoRuleSettings settings
        )
        {
            int jokerCount = hand.Count(card => card.IsJoker);
            List<Card> numberCards = hand.Where(card => !card.IsJoker).ToList();

            bool needsGroup = fieldPlay == null || fieldPlay.Type == PlayType.Group;
            bool needsStairs =
                settings.IsStairsEnabled
                && (fieldPlay == null || fieldPlay.Type == PlayType.Stairs);
            bool needsEmperor =
                settings.IsEmperorEnabled
                && (fieldPlay == null || fieldPlay.Type == PlayType.Emperor);
            int? requiredCount = fieldPlay?.Count;

            if (needsGroup)
            {
                foreach (
                    List<Card> candidate in EnumerateGroupCandidates(
                        numberCards,
                        jokerCount,
                        requiredCount
                    )
                )
                {
                    yield return candidate;
                }
            }

            if (needsStairs)
            {
                foreach (
                    List<Card> candidate in EnumerateStairsCandidates(
                        numberCards,
                        jokerCount,
                        requiredCount
                    )
                )
                {
                    yield return candidate;
                }
            }

            if (needsEmperor)
            {
                foreach (
                    List<Card> candidate in EnumerateEmperorCandidates(numberCards, jokerCount)
                )
                {
                    yield return candidate;
                }
            }
        }

        private static IEnumerable<List<Card>> EnumerateGroupCandidates(
            List<Card> numberCards,
            int jokerCount,
            int? requiredCount
        )
        {
            // ジョーカーだけの組み合わせ
            for (int usedJokerCount = 1; usedJokerCount <= jokerCount; usedJokerCount++)
            {
                if (requiredCount == null || requiredCount == usedJokerCount)
                {
                    yield return Enumerable.Repeat(Card.Joker, usedJokerCount).ToList();
                }
            }

            foreach (IGrouping<CardRank, Card> rankGroup in numberCards.GroupBy(card => card.Rank))
            {
                List<Card> sameRankCards = rankGroup.ToList();
                foreach (List<Card> subset in EnumerateDistinctSubsets(sameRankCards))
                {
                    for (int usedJokerCount = 0; usedJokerCount <= jokerCount; usedJokerCount++)
                    {
                        int totalCount = subset.Count + usedJokerCount;
                        if (requiredCount != null && requiredCount != totalCount)
                        {
                            continue;
                        }

                        var candidate = new List<Card>(subset);
                        candidate.AddRange(Enumerable.Repeat(Card.Joker, usedJokerCount));
                        yield return candidate;
                    }
                }
            }
        }

        private static IEnumerable<List<Card>> EnumerateStairsCandidates(
            List<Card> numberCards,
            int jokerCount,
            int? requiredCount
        )
        {
            const int lowestRankValue = (int)CardRank.Three;
            const int highestRankValue = (int)CardRank.Two;

            foreach (IGrouping<CardSuit, Card> suitGroup in numberCards.GroupBy(card => card.Suit))
            {
                var rankValues = new HashSet<int>(suitGroup.Select(card => (int)card.Rank));
                for (int lowest = lowestRankValue; lowest <= highestRankValue; lowest++)
                {
                    int maxCount = highestRankValue - lowest + 1;
                    for (int count = PlayAnalyzer.MinStairsCount; count <= maxCount; count++)
                    {
                        if (requiredCount != null && requiredCount != count)
                        {
                            continue;
                        }

                        var candidate = new List<Card>();
                        int missingCount = 0;
                        for (int rankValue = lowest; rankValue < lowest + count; rankValue++)
                        {
                            if (rankValues.Contains(rankValue))
                            {
                                candidate.Add(new Card(suitGroup.Key, (CardRank)rankValue));
                            }
                            else
                            {
                                missingCount++;
                            }
                        }

                        if (missingCount > jokerCount || missingCount == count)
                        {
                            continue;
                        }

                        candidate.AddRange(Enumerable.Repeat(Card.Joker, missingCount));
                        yield return candidate;
                    }
                }
            }
        }

        // エンペラーの候補（連続する 4 つの数字ごとに、各数字のカードかジョーカーを 1 枚ずつ。スートが重ならないもの）
        private static IEnumerable<List<Card>> EnumerateEmperorCandidates(
            List<Card> numberCards,
            int jokerCount
        )
        {
            const int lowestRankValue = (int)CardRank.Three;
            const int highestLowestRankValue =
                (int)CardRank.Two - PlayAnalyzer.EmperorCardCount + 1;
            Dictionary<int, List<Card>> cardsByRank = numberCards
                .GroupBy(card => (int)card.Rank)
                .ToDictionary(group => group.Key, group => group.Distinct().ToList());
            for (int lowest = lowestRankValue; lowest <= highestLowestRankValue; lowest++)
            {
                foreach (
                    List<Card> candidate in EnumerateEmperorCandidatesFrom(
                        cardsByRank,
                        lowest,
                        new List<Card>(),
                        jokerCount
                    )
                )
                {
                    yield return candidate;
                }
            }
        }

        // rankValue 以降の数字に、カードかジョーカーを 1 枚ずつ割り当てる（chosen: ここまでに選んだカード）
        private static IEnumerable<List<Card>> EnumerateEmperorCandidatesFrom(
            Dictionary<int, List<Card>> cardsByRank,
            int rankValue,
            List<Card> chosen,
            int remainingJokerCount
        )
        {
            if (chosen.Count == PlayAnalyzer.EmperorCardCount)
            {
                if (chosen.Any(card => !card.IsJoker))
                {
                    yield return new List<Card>(chosen);
                }

                yield break;
            }

            if (cardsByRank.TryGetValue(rankValue, out List<Card> rankCards))
            {
                foreach (Card card in rankCards)
                {
                    if (
                        chosen.Any(chosenCard =>
                            !chosenCard.IsJoker && chosenCard.Suit == card.Suit
                        )
                    )
                    {
                        continue;
                    }

                    chosen.Add(card);
                    foreach (
                        List<Card> candidate in EnumerateEmperorCandidatesFrom(
                            cardsByRank,
                            rankValue + 1,
                            chosen,
                            remainingJokerCount
                        )
                    )
                    {
                        yield return candidate;
                    }

                    chosen.RemoveAt(chosen.Count - 1);
                }
            }

            if (remainingJokerCount > 0)
            {
                chosen.Add(Card.Joker);
                foreach (
                    List<Card> candidate in EnumerateEmperorCandidatesFrom(
                        cardsByRank,
                        rankValue + 1,
                        chosen,
                        remainingJokerCount - 1
                    )
                )
                {
                    yield return candidate;
                }

                chosen.RemoveAt(chosen.Count - 1);
            }
        }

        // cards から 1 枚以上を選ぶ組み合わせ。同じカードは区別せず、カードごとに何枚使うかで数える
        // （同じカードが複数ある山札でも、同じ組み合わせは 1 回だけ返す。数は「カードごとの枚数 + 1」の積 - 1）
        // 同じカードがない場合は、先頭のカードほど早く切り替わる順（ビットで数える順）に返す
        private static IEnumerable<List<Card>> EnumerateDistinctSubsets(List<Card> cards)
        {
            List<List<Card>> sameCardGroups = cards
                .GroupBy(card => card)
                .Select(group => group.ToList())
                .ToList();
            var counts = new int[sameCardGroups.Count];
            return EnumerateSameCardCounts(sameCardGroups, counts, sameCardGroups.Count - 1)
                .Where(subset => subset.Count > 0);
        }

        // groupIndex 以前のまとまりで使う枚数を決めて、組み合わせを返す（groupIndex が小さいまとまりほど早く切り替わる）
        private static IEnumerable<List<Card>> EnumerateSameCardCounts(
            List<List<Card>> sameCardGroups,
            int[] counts,
            int groupIndex
        )
        {
            if (groupIndex < 0)
            {
                yield return sameCardGroups
                    .SelectMany((group, index) => group.Take(counts[index]))
                    .ToList();
                yield break;
            }

            for (int count = 0; count <= sameCardGroups[groupIndex].Count; count++)
            {
                counts[groupIndex] = count;
                foreach (
                    List<Card> subset in EnumerateSameCardCounts(
                        sameCardGroups,
                        counts,
                        groupIndex - 1
                    )
                )
                {
                    yield return subset;
                }
            }
        }
    }
}
