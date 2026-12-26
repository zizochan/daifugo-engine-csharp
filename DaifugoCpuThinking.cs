using System;
using System.Collections.Generic;
using System.Linq;

namespace Zizo.Daifugo
{
    // DaifugoCpuStrategy が 1 回の手番の中で使う見積もり（同じ計算を何度もしないように、結果を覚えておく）
    internal sealed class DaifugoCpuThinking
    {
        private readonly DaifugoPlayerView _view;
        private readonly List<Card> _unknownCards;
        private readonly int _maxOpponentHandCount;
        private readonly Dictionary<bool, DaifugoHandEvaluator> _evaluators =
            new Dictionary<bool, DaifugoHandEvaluator>();
        private readonly Dictionary<CardPlay, DaifugoHandEvaluation> _remainingEvaluations =
            new Dictionary<CardPlay, DaifugoHandEvaluation>();
        private readonly Dictionary<CardPlay, bool> _isControlNow =
            new Dictionary<CardPlay, bool>();

        // rememberedPlayedCards: 覚えている、場に出たカード（他のプレイヤーが持っているかもしれないカードから除く）
        public DaifugoCpuThinking(DaifugoPlayerView view, IReadOnlyList<Card> rememberedPlayedCards)
        {
            _view = view;
            _unknownCards = DaifugoHandEvaluator.GetUnknownCards(
                view.Hand,
                rememberedPlayedCards,
                view.Settings.PossibleCards
            );
            List<int> opponentHandCounts = GetActiveOpponents(view)
                .Select(player => view.HandCounts[player])
                .ToList();
            _maxOpponentHandCount =
                opponentHandCounts.Count > 0 ? opponentHandCounts.Max() : int.MaxValue;
            HandEvaluation = GetEvaluator(view.IsRevolution).Evaluate(view.Hand);
        }

        // 今の手札の見積もり
        public DaifugoHandEvaluation HandEvaluation { get; }

        // play を出した後の手札の見積もり（革命になる手なら、革命後の強さで見積もる）
        // 7 渡し・10 捨てになる手は、渡す・捨てる分も、手札が一番軽くなるように減らしてから見積もる
        public DaifugoHandEvaluation EvaluateRemaining(CardPlay play)
        {
            if (!_remainingEvaluations.TryGetValue(play, out DaifugoHandEvaluation evaluation))
            {
                DaifugoHandEvaluator evaluator = GetEvaluator(GetRevolutionAfter(play));
                List<Card> remaining = RemoveCards(_view.Hand, play.Cards);
                int removeCount = Math.Min(GetPassAndDiscardCount(play), remaining.Count);
                for (int count = 0; count < removeCount; count++)
                {
                    List<Card> candidates = remaining
                        .Where(card => !card.IsJoker)
                        .Distinct()
                        .ToList();
                    if (candidates.Count == 0)
                    {
                        candidates = remaining.Distinct().ToList();
                    }

                    Card best = candidates
                        .OrderBy(card =>
                            DaifugoHandEvaluator.RoundCost(
                                evaluator.Evaluate(RemoveCards(remaining, new[] { card })).Cost
                            )
                        )
                        .ThenBy(card => card.Strength)
                        .First();
                    remaining.Remove(best);
                }

                evaluation = evaluator.Evaluate(remaining);
                _remainingEvaluations.Add(play, evaluation);
            }

            return evaluation;
        }

        // play を出すと、7 渡し・9 戻し・10 捨てで手札から減らす枚数
        private int GetPassAndDiscardCount(CardPlay play)
        {
            DaifugoRuleSettings settings = EffectSettings;
            return (
                    settings.IsSevenPassEnabled
                        ? DaifugoRules.GetRankCount(play, settings.SevenPassRanks)
                        : 0
                )
                + (
                    settings.IsNineReturnEnabled
                        ? DaifugoRules.GetRankCount(play, settings.NineReturnRanks)
                        : 0
                )
                + (
                    settings.IsTenDiscardEnabled
                        ? DaifugoRules.GetRankCount(play, settings.TenDiscardRanks)
                        : 0
                );
        }

        public double GetRemainingCost(CardPlay play)
        {
            return EvaluateRemaining(play).Cost;
        }

        // 今 play を出すと、誰にも返されずに場が流れるか（8 切り・スペ 3 返し・砂嵐・救急車を含む）
        public bool IsControlNow(CardPlay play)
        {
            if (!_isControlNow.TryGetValue(play, out bool isControl))
            {
                isControl = CalculateIsControlNow(play);
                _isControlNow.Add(play, isControl);
            }

            return isControl;
        }

        // play を出して場を流した後、残りの手札を、場を流せる手から出して最後に 1 つ出せば上がれるか
        // 最後に出す手は、禁止のカードを含まない手にする
        // 手札の見積もりの分け方で判定し、そうでなければ、勝ち切れる分け方を探す
        // （例: 8 8 8 3 3 JK で禁止上がりがある時、8 8 を出した残りは「3 3 JK の砂嵐 + 8」と見積もられ、どちらで上がっても反則上がりになるが、
        //  「8 JK の 8 切り + 3 3」に分ければ勝ち切れる）
        public bool CanWinOutAfter(CardPlay play)
        {
            DaifugoHandEvaluation remaining = EvaluateRemaining(play);
            bool isRevolution = GetRevolutionAfter(play);
            if (remaining.WeakCount <= 1)
            {
                IEnumerable<CardPlay> lastPlays =
                    remaining.WeakCount == 1 ? remaining.WeakPlays : remaining.ControlPlays;
                if (
                    lastPlays.Any(lastPlay =>
                        !DaifugoRules.IsForbiddenFinishPlay(
                            lastPlay,
                            new DaifugoPlayContext(_view.Settings, isStrengthReversed: isRevolution)
                        )
                    )
                )
                {
                    return true;
                }
            }

            return GetEvaluator(isRevolution).FindMinWinOutPlayCount(GetRemainingCards(remaining))
                != null;
        }

        // play を出した後、上がるまでの一番少ない手数（CanWinOutAfter が true の時に使う）
        // 勝ち切れる分け方を探せなければ、手札の見積もりの分け方の手数
        public int GetWinOutPlayCountAfter(CardPlay play)
        {
            DaifugoHandEvaluation remaining = EvaluateRemaining(play);
            return GetEvaluator(GetRevolutionAfter(play))
                    .FindMinWinOutPlayCount(GetRemainingCards(remaining))
                ?? remaining.ControlCount + remaining.WeakCount;
        }

        // 見積もりに使った、残りの手札のカード（7 渡し・10 捨てで減らした後）
        private static List<Card> GetRemainingCards(DaifugoHandEvaluation remaining)
        {
            return remaining
                .ControlPlays.Concat(remaining.WeakPlays)
                .SelectMany(remainingPlay => remainingPlay.Cards)
                .ToList();
        }

        // まだ上がっていない（抜けていない）他のプレイヤー
        public static IEnumerable<int> GetActiveOpponents(DaifugoPlayerView view)
        {
            return Enumerable
                .Range(0, view.HandCounts.Count)
                .Where(player =>
                    player != view.Player
                    && player != view.FallenPlayer
                    && !view.RetiredPlayers.Contains(player)
                    && view.HandCounts[player] > 0
                );
        }

        // hand から cards を除いた手札
        public static List<Card> RemoveCards(IReadOnlyList<Card> hand, IEnumerable<Card> cards)
        {
            List<Card> remaining = hand.ToList();
            foreach (Card card in cards)
            {
                remaining.Remove(card);
            }

            return remaining;
        }

        private bool CalculateIsControlNow(CardPlay play)
        {
            DaifugoRuleSettings settings = EffectSettings;
            if (DaifugoRules.CausesFieldClear(play, _view.FieldPlay, settings))
            {
                return true;
            }

            // 出した後の強さの向きと縛り・10 封じで、他のプレイヤーが返せるかを見る（11 バック中に 6 戻しをすると、11 バックが終わる）
            bool isRevolutionAfter = GetRevolutionAfter(play);
            bool isElevenBackAfter = _view.IsElevenBack
                ? !DaifugoRules.CausesSixReturn(play, settings)
                : DaifugoRules.CausesElevenBack(play, settings);
            IReadOnlyCollection<CardSuit> lockedSuitsAfter =
                DaifugoRules.CausesQueenUnlock(play, settings) ? Array.Empty<CardSuit>()
                : _view.LockedSuits.Count > 0 || !DaifugoRules.HasSuitLock(_view.Settings)
                    ? _view.LockedSuits
                : DaifugoRules.GetNewSuitLock(play, _view.PlayContext);
            // 色縛りは、スートで縛られていない時だけ始まる
            IReadOnlyCollection<CardColor> lockedColorsAfter =
                DaifugoRules.CausesQueenUnlock(play, settings) ? Array.Empty<CardColor>()
                : _view.LockedColors.Count > 0
                || !_view.Settings.IsColorLockEnabled
                || lockedSuitsAfter.Count > 0
                    ? _view.LockedColors
                : DaifugoRules.GetNewColorLock(play, _view.PlayContext);
            bool isTenSealedAfter = _view.IsTenSealed || DaifugoRules.CausesTenSeal(play, settings);
            bool isSixBarrierAfter =
                _view.IsSixBarrier || DaifugoRules.CausesSixBarrier(play, settings);
            return GetEvaluator(isRevolutionAfter)
                .IsUnbeatable(
                    play,
                    isRevolutionAfter != isElevenBackAfter,
                    lockedSuitsAfter,
                    isTenSealedAfter,
                    isSixBarrierAfter,
                    lockedColorsAfter
                );
        }

        // play を出した後に革命中か（革命・一揆で入れ替わる）
        private bool GetRevolutionAfter(CardPlay play)
        {
            DaifugoRuleSettings settings = EffectSettings;
            return _view.IsRevolution
                != (
                    DaifugoRules.CausesRevolution(play, settings)
                    || DaifugoRules.CausesUprising(play, settings, Title)
                );
        }

        // 自分の前のゲームの身分（1 ゲーム目などはなし）
        private DaifugoTitle? Title => _view.PreviousResult?.Titles[_view.Player];

        // 今出す手の効果を判定する設定（6 バリア中は、特殊カードの効果のルールを全てなしにしたもの）
        private DaifugoRuleSettings EffectSettings =>
            _view.IsSixBarrier ? _view.Settings.WithoutPlayEffects() : _view.Settings;

        private DaifugoHandEvaluator GetEvaluator(bool isRevolution)
        {
            if (!_evaluators.TryGetValue(isRevolution, out DaifugoHandEvaluator evaluator))
            {
                evaluator = new DaifugoHandEvaluator(
                    _view.Hand,
                    _unknownCards,
                    isRevolution,
                    _view.Settings,
                    _maxOpponentHandCount,
                    Title
                );
                _evaluators.Add(isRevolution, evaluator);
            }

            return evaluator;
        }
    }
}
