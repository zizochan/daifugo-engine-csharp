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

        public DaifugoCpuThinking(DaifugoPlayerView view)
        {
            _view = view;
            _unknownCards = DaifugoHandEvaluator.GetUnknownCards(
                view.Hand,
                view.PlayedCards,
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

        // play を出すと、7 渡し・10 捨てで手札から減らす枚数
        private int GetPassAndDiscardCount(CardPlay play)
        {
            DaifugoRuleSettings settings = _view.Settings;
            return (
                    settings.IsSevenPassEnabled
                        ? DaifugoRules.GetRankCount(play, settings.SevenPassRanks)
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
        public bool CanWinOutAfter(CardPlay play)
        {
            DaifugoHandEvaluation remaining = EvaluateRemaining(play);
            bool isRevolution = GetRevolutionAfter(play);
            if (remaining.WeakCount > 1)
            {
                return false;
            }

            IEnumerable<CardPlay> lastPlays =
                remaining.WeakCount == 1 ? remaining.WeakPlays : remaining.ControlPlays;
            return lastPlays.Any(lastPlay =>
                !DaifugoRules.IsForbiddenFinishPlay(
                    lastPlay,
                    new DaifugoPlayContext(_view.Settings, isStrengthReversed: isRevolution)
                )
            );
        }

        // まだ上がっていない（抜けていない）他のプレイヤー
        public static IEnumerable<int> GetActiveOpponents(DaifugoPlayerView view)
        {
            return Enumerable
                .Range(0, view.HandCounts.Count)
                .Where(player =>
                    player != view.Player
                    && player != view.FallenPlayer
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
            DaifugoRuleSettings settings = _view.Settings;
            if (DaifugoRules.CausesFieldClear(play, _view.FieldPlay, settings))
            {
                return true;
            }

            // 出した後の強さの向きと縛りで、他のプレイヤーが返せるかを見る（11 バック中に 6 戻しをすると、11 バックが終わる）
            bool isRevolutionAfter = GetRevolutionAfter(play);
            bool isElevenBackAfter = _view.IsElevenBack
                ? !DaifugoRules.CausesSixReturn(play, settings)
                : DaifugoRules.CausesElevenBack(play, settings);
            IReadOnlyCollection<CardSuit> lockedSuitsAfter =
                _view.LockedSuits.Count > 0 || !settings.IsSuitLockEnabled
                    ? _view.LockedSuits
                    : DaifugoRules.GetNewSuitLock(play, _view.PlayContext);
            return GetEvaluator(isRevolutionAfter)
                .IsUnbeatable(play, isRevolutionAfter != isElevenBackAfter, lockedSuitsAfter);
        }

        private bool GetRevolutionAfter(CardPlay play)
        {
            return _view.IsRevolution != DaifugoRules.CausesRevolution(play, _view.Settings);
        }

        private DaifugoHandEvaluator GetEvaluator(bool isRevolution)
        {
            if (!_evaluators.TryGetValue(isRevolution, out DaifugoHandEvaluator evaluator))
            {
                evaluator = new DaifugoHandEvaluator(
                    _view.Hand,
                    _unknownCards,
                    isRevolution,
                    _view.Settings,
                    _maxOpponentHandCount
                );
                _evaluators.Add(isRevolution, evaluator);
            }

            return evaluator;
        }
    }
}
