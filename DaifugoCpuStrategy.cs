using System;
using System.Collections.Generic;
using System.Linq;

namespace Zizo.Daifugo
{
    // 同梱の CPU
    // ・今できる手（出せる手を全てと、パス）にスコアをつけ（EvaluateMoves）、スコアが一番大きい手を選ぶ（ChoosePlay）
    //   スコアは、下の考え方の優先順位を段階に分け、同じ段階の中を手札の見積もりなどで比べたもの
    // ・強さ（DaifugoCpuLevel）で、スコアをつけた手のどれを選ぶかが変わる
    //   ・Strong: いつもスコアが一番高い手
    //   ・Normal / Weak: スコアの順位で重みをつけて、ランダムに選ぶ（Normal は上位、Weak は下位ほど選びやすい）
    //     どの強さでも、上がれる時は上がり、反則上がりになる手・後で反則上がりになる手は（他に手があれば）選ばない
    //   ・カード交換も同じように、渡すカードの組み合わせを順位で選ぶ
    // ・カードを数える: 山札から自分の手札と場に出たカードを除いたものを、他のプレイヤーが持っているかもしれないカードとして考える
    //   （例: 2 とジョーカーが出尽くしていれば、A は誰にも返されない）
    // ・手札の見積もり（DaifugoHandEvaluator）: 手札を同じ数字の組・階段に分け、
    //   誰にも返されない（場を流せる）手と、返されるかもしれない手（弱いほど重い）の数で、上がりやすさを見積もる
    // ・出し切れるなら出す
    // ・勝ち切れる: 場を流せる手を出した後、残りの手札が「場を流せる手 + 最後に出す手 1 つ」に分けられるなら、
    //   場を流せる手から出して上がりまで持っていく（8 切り・スペ 3 返し・砂嵐・救急車も場を流せる手として扱う）
    // ・場が空の時は、出した後の手札が一番軽くなる手（一番弱い手）から出す。同じなら枚数の多い手
    // ・場にカードがある時は、手札が軽くなる（手が 1 つ減る）手があれば出す。ペアを崩すなど手が減らない手しかなければパスする
    //   ・場を流せる手は温存する。残りの手札で勝ち切れそうな時（返される手が、場を流せる手の数 + 1 以下）だけ出す
    //   ・同じくらいの手が複数あれば、縛りになる手を出す（他のプレイヤーが出しにくくなるため）
    // ・他のプレイヤーが上がりそうな時（手札が DangerHandCount 枚以下）
    //   ・場が空の時は、そのプレイヤーの手札と同じ枚数の手を避ける（そのまま出し切られないため）
    //   ・場にカードがある時はパスせず、場を流せる手、なければ一番強い手で止める
    //   ・都落ちが有効で、自分が前のゲームの大富豪の時は、まだ誰も上がっていなければ DaifugoFallDangerHandCount 枚以下で急ぐ
    //   ・パスしたら出せないルールでは、もうパスしたプレイヤーは場が流れるまで出せないので、止める相手に数えない
    // ・革命が有効な場合、革命になる手（階段革命を含む）は、出した後の手札を革命後の強さで見積もる（残りの手札が強くなるなら出す）
    // ・11 バックは場が流れると元に戻るので、手札は革命の状態だけで見積もる（6 戻しで 11 バックが終わることは、返されるかの判定で考える）
    // ・エンペラーが有効な場合、手札をエンペラーにも分けて見積もる
    // ・禁止上がりが有効な場合
    //   ・禁止のカードで上がる手（反則上がり）は出さない。それしか出せなければパスし、場が空でパスできない時だけ出す
    //   ・残りの手札が禁止のカードだけになる手（後で反則上がりになる手）は、なるべく出さない
    //   ・勝ち切る時は、禁止のカードを含まない手を最後に残す
    // ・カード交換では、渡した後の手札が一番軽くなるカード（ペアや階段を崩さない弱いカード）を渡す
    // ・7 渡し・10 捨ても、渡した・捨てた後の手札が一番軽くなるカードを選ぶ。7・10 を含む手は、その分も手札が減るものとして見積もる
    // ・Q ボンバーでは、捨てた後の自分の手札が一番軽くなる数字を選ぶ（同じなら、自分が多く持ち、他のプレイヤーが持っていそうにない数字）
    public sealed class DaifugoCpuStrategy : IDaifugoCpuStrategy
    {
        // 他のプレイヤーの手札がこの枚数以下になったら、上がられないように止める
        internal const int DangerHandCount = 2;

        // 前のゲームの大富豪が、他のプレイヤーの手札がこの枚数以下になったら、都落ちしないように急ぐ
        internal const int DaifugoFallDangerHandCount = 3;

        // カード交換で、渡すカードの候補にする枚数（弱い順）
        internal const int MaxExchangeCandidateCount = 10;

        // 強さごとの、順位による選びやすさの偏り。順位 r（0 が一番上）、候補 n 個の時、重みは exp(-偏り × r / (n - 1))
        // プラスなら上位ほど、マイナスなら下位ほど選びやすく、0 なら均等。絶対値が大きいほど偏る
        internal const double NormalRankBias = 5;
        internal const double WeakRankBias = -2;

        // 重みに応じて選ぶ時の乱数の細かさ
        private const int RandomResolution = 1000000;

        // 場にカードがある時に出す、手札が軽くなる量の最小値（返される手 1 つ分）
        private const double PlayImprovementThreshold = DaifugoHandEvaluator.WeakPlayBaseCost;

        // 場を流して、次に自分から出せることの価値（返される手を 1 つ出せる）
        private const double LeadValue = DaifugoHandEvaluator.WeakPlayBaseCost;

        // スコアの段階（大きいほど優先）。スコアは「段階 × TierWidth + 段階の中の点数」
        // 段階の中の点数は ±TierWidth / 2 に収まるので、段階が違えば必ず段階の大きい方が高い
        private const double TierWidth = 1000;
        private const int ForbiddenFinishTier = 0;
        private const int LeavesOnlyForbiddenCardsTier = 1;
        private const int KeepHandTier = 2;
        private const int PassTier = 3;
        private const int ControlTier = 4;
        private const int NormalTier = 5;
        private const int WinOutTier = 6;
        private const int FinishTier = 7;

        // 場が空の時に、上がりそうなプレイヤーの手札と同じ枚数の手を下げる量
        private const double DangerousLeadPenalty = 100;

        // 上がりそうなプレイヤーを止める時に、場を流せる手に足す量（どの強さよりも大きい）
        private const double ControlBlockBonus = 100;

        // 縛りになる手に足す量。手札の重さの最小の差（1 / 14）より小さく、FollowTieBreakScale による差より大きい
        private const double SuitLockBonus = 0.02;

        // 同じくらいの手を比べるための、強さ・枚数の重み（手札の重さの差より小さい）
        private const double TieBreakScale = 0.001;
        private const double SecondTieBreakScale = 0.00001;
        private const double FollowTieBreakScale = 0.0005;

        // スコアが一番大きい手を選ぶ（パスなら null）
        private readonly IRandomSource _random;

        // いつもスコアが一番高い手を選ぶ CPU（Strong）
        public DaifugoCpuStrategy()
            : this(DaifugoCpuLevel.Strong, null) { }

        // 強さを指定する。Strong 以外はランダムに選ぶので random が必要（Strong の場合は null でよい）
        public DaifugoCpuStrategy(DaifugoCpuLevel level, IRandomSource random)
        {
            if (level != DaifugoCpuLevel.Strong && random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }

            Level = level;
            _random = random;
        }

        public DaifugoCpuLevel Level { get; }

        // スコアをつけた手から、強さに応じて選ぶ（パスなら null）
        public CardPlay ChoosePlay(DaifugoPlayerView view)
        {
            IReadOnlyList<DaifugoMoveEvaluation> moves = EvaluateMoves(view);
            if (moves.Count == 0)
            {
                return null;
            }

            // 上がれる時は、どの強さでも上がる
            if (Level == DaifugoCpuLevel.Strong || moves[0].Reason == DaifugoMoveReason.Finish)
            {
                return moves[0].Play;
            }

            // 反則上がりになる手・後で反則上がりになる手は、他に手があれば選ばない
            List<DaifugoMoveEvaluation> safeMoves = moves
                .Where(move =>
                    move.Reason != DaifugoMoveReason.ForbiddenFinish
                    && move.Reason != DaifugoMoveReason.LeavesOnlyForbiddenCards
                )
                .ToList();
            return safeMoves.Count == 0 ? moves[0].Play : SelectByRank(safeMoves).Play;
        }

        // 今できる手（出せる手を全てと、パスできるならパス）にスコアをつけ、スコアの大きい順に返す
        // （同じスコアなら、出せる手は view.LegalPlays の順で、パスは最後）
        public IReadOnlyList<DaifugoMoveEvaluation> EvaluateMoves(DaifugoPlayerView view)
        {
            if (view == null)
            {
                throw new ArgumentNullException(nameof(view));
            }

            var moves = new List<DaifugoMoveEvaluation>();
            if (view.LegalPlays.Count > 0)
            {
                var thinking = new DaifugoCpuThinking(view);
                List<int> dangerHandCounts = GetDangerHandCounts(view);
                foreach (CardPlay play in view.LegalPlays)
                {
                    moves.Add(EvaluatePlay(play, view, thinking, dangerHandCounts));
                }
            }

            if (view.CanPass)
            {
                moves.Add(
                    new DaifugoMoveEvaluation(null, GetScore(PassTier, 0), DaifugoMoveReason.Pass)
                );
            }

            // OrderByDescending は安定なので、同じスコアなら元の順のまま
            return moves.OrderByDescending(move => move.Score).ToList();
        }

        // 渡した後の手札が一番軽くなるカードを渡す（同じなら弱いカード）。ジョーカーは渡さない
        public IReadOnlyList<Card> ChooseExchangeCards(DaifugoPlayerView view, int count)
        {
            if (view == null)
            {
                throw new ArgumentNullException(nameof(view));
            }

            return ChooseCardsToRemove(
                view.Hand,
                count,
                Array.Empty<Card>(),
                isRevolution: false,
                view.Settings
            );
        }

        // カードを出した後に選ぶこと（7 渡し・10 捨て・Q ボンバー）を、種類に応じて ChoosePendingCards / ChooseBombRanks で選ぶ
        public DaifugoChoiceAnswer ChoosePendingChoice(DaifugoPlayerView view)
        {
            DaifugoPendingChoice choice = ValidateChoice(view);
            switch (choice.Kind)
            {
                case DaifugoChoiceKind.GiveCards:
                case DaifugoChoiceKind.DiscardCards:
                    return DaifugoChoiceAnswer.FromCards(ChoosePendingCards(view));
                case DaifugoChoiceKind.BombRanks:
                    return DaifugoChoiceAnswer.FromRanks(ChooseBombRanks(view));
                default:
                    throw new ArgumentException(
                        $"Unsupported choice kind: {choice.Kind}",
                        nameof(view)
                    );
            }
        }

        // 7 渡し・10 捨てで、渡した・捨てた後の手札が一番軽くなるカードを選ぶ（同じなら弱いカード）。ジョーカーはなるべく選ばない
        public IReadOnlyList<Card> ChoosePendingCards(DaifugoPlayerView view)
        {
            DaifugoPendingChoice choice = ValidateChoice(view);
            if (choice.Kind == DaifugoChoiceKind.BombRanks)
            {
                throw new ArgumentException(
                    "The pending choice is not a card choice",
                    nameof(view)
                );
            }

            return ChooseCardsToRemove(
                view.Hand,
                choice.Count,
                view.PlayedCards,
                view.IsRevolution,
                view.Settings
            );
        }

        // Q ボンバーで、捨てた後の自分の手札が一番軽くなる数字を選ぶ
        // 同じなら、自分が多く持っている数字、他のプレイヤーが持っていそうにない数字（他のプレイヤーの手札を減らさない）、弱い数字の順
        // あり得るカードにない数字は、他の数字を選び終えた後に選ぶ
        public IReadOnlyList<CardRank> ChooseBombRanks(DaifugoPlayerView view)
        {
            DaifugoPendingChoice choice = ValidateChoice(view);
            if (choice.Kind != DaifugoChoiceKind.BombRanks)
            {
                throw new ArgumentException(
                    "The pending choice is not a rank choice",
                    nameof(view)
                );
            }

            List<Card> unknownCards = DaifugoHandEvaluator.GetUnknownCards(
                view.Hand,
                view.PlayedCards,
                view.Settings.PossibleCards
            );
            var evaluator = new DaifugoHandEvaluator(
                view.Hand,
                unknownCards,
                view.IsRevolution,
                view.Settings
            );
            return Card
                .NumberRanks.OrderBy(rank =>
                    view.Settings.PossibleCards.Any(card => !card.IsJoker && card.Rank == rank)
                        ? 0
                        : 1
                )
                .ThenBy(rank =>
                    DaifugoHandEvaluator.RoundCost(
                        evaluator
                            .Evaluate(
                                view.Hand.Where(card => card.IsJoker || card.Rank != rank).ToList()
                            )
                            .Cost
                    )
                )
                .ThenByDescending(rank =>
                    view.Hand.Count(card => !card.IsJoker && card.Rank == rank)
                )
                .ThenBy(rank => unknownCards.Count(card => !card.IsJoker && card.Rank == rank))
                .ThenBy(rank => rank)
                .Take(choice.Count)
                .ToList();
        }

        private static DaifugoPendingChoice ValidateChoice(DaifugoPlayerView view)
        {
            if (view == null)
            {
                throw new ArgumentNullException(nameof(view));
            }

            return view.PendingChoice
                ?? throw new ArgumentException(
                    "There is no pending choice for this player",
                    nameof(view)
                );
        }

        // 手札から count 枚を除いた後の手札が一番軽くなるカードを選ぶ（同じなら弱いカード）。ジョーカーはなるべく選ばない
        private IReadOnlyList<Card> ChooseCardsToRemove(
            IReadOnlyList<Card> hand,
            int count,
            IReadOnlyList<Card> playedCards,
            bool isRevolution,
            DaifugoRuleSettings settings
        )
        {
            List<Card> sorted = hand.ToList();
            sorted.Sort(Card.CompareByStrength);

            List<Card> candidates = sorted
                .Where(card => !card.IsJoker)
                .Take(MaxExchangeCandidateCount)
                .ToList();
            if (candidates.Count < count)
            {
                return sorted.Take(count).ToList();
            }

            var evaluator = new DaifugoHandEvaluator(
                sorted,
                DaifugoHandEvaluator.GetUnknownCards(sorted, playedCards, settings.PossibleCards),
                isRevolution,
                settings
            );
            List<List<Card>> orderedCombinations = EnumerateCombinations(candidates, count)
                .OrderBy(cards =>
                    DaifugoHandEvaluator.RoundCost(
                        evaluator.Evaluate(DaifugoCpuThinking.RemoveCards(sorted, cards)).Cost
                    )
                )
                .ThenBy(cards => cards.Sum(card => card.Strength))
                .ToList();
            return Level == DaifugoCpuLevel.Strong
                ? orderedCombinations[0]
                : SelectByRank(orderedCombinations);
        }

        // 良い順に並んだ候補から、強さに応じた順位の重みでランダムに選ぶ
        private T SelectByRank<T>(IReadOnlyList<T> orderedCandidates)
        {
            if (orderedCandidates.Count == 1)
            {
                return orderedCandidates[0];
            }

            double rankBias = Level == DaifugoCpuLevel.Weak ? WeakRankBias : NormalRankBias;
            List<double> weights = Enumerable
                .Range(0, orderedCandidates.Count)
                .Select(rank => Math.Exp(-rankBias * rank / (orderedCandidates.Count - 1)))
                .ToList();
            double target = weights.Sum() * _random.Next(RandomResolution) / RandomResolution;
            for (int rank = 0; rank < orderedCandidates.Count; rank++)
            {
                target -= weights[rank];
                if (target < 0)
                {
                    return orderedCandidates[rank];
                }
            }

            return orderedCandidates[orderedCandidates.Count - 1];
        }

        // 出す手 1 つのスコア。どの段階か（Tier）で大きく分け、同じ段階の中を細かい点数で比べる
        private static DaifugoMoveEvaluation EvaluatePlay(
            CardPlay play,
            DaifugoPlayerView view,
            DaifugoCpuThinking thinking,
            List<int> dangerHandCounts
        )
        {
            // 反則上がりになる手は、パスできない時だけ出す（同じなら弱い手）
            if (IsForbiddenFinish(play, view))
            {
                return CreateEvaluation(
                    play,
                    ForbiddenFinishTier,
                    -DaifugoRules.GetStrength(play, view.IsStrengthReversed) * TieBreakScale,
                    DaifugoMoveReason.ForbiddenFinish
                );
            }

            if (play.Count == view.Hand.Count)
            {
                return CreateEvaluation(play, FinishTier, 0, DaifugoMoveReason.Finish);
            }

            double remainingCost = DaifugoHandEvaluator.RoundCost(thinking.GetRemainingCost(play));
            if (thinking.IsControlNow(play) && thinking.CanWinOutAfter(play))
            {
                return CreateEvaluation(play, WinOutTier, -remainingCost, DaifugoMoveReason.WinOut);
            }

            if (LeavesOnlyForbiddenCards(play, view))
            {
                return CreateEvaluation(
                    play,
                    LeavesOnlyForbiddenCardsTier,
                    -remainingCost,
                    DaifugoMoveReason.LeavesOnlyForbiddenCards
                );
            }

            return view.FieldPlay == null
                ? EvaluateLeadPlay(play, view, thinking, dangerHandCounts, remainingCost)
                : EvaluateFollowPlay(play, view, thinking, dangerHandCounts, remainingCost);
        }

        // 場が空の時: 出した後の手札が軽い手（一番弱い手）ほど高い。同じなら弱い手、枚数の多い手
        // 上がりそうなプレイヤーがいれば、そのプレイヤーの手札と同じ枚数の手（場を流せる手を除く）を下げる
        private static DaifugoMoveEvaluation EvaluateLeadPlay(
            CardPlay play,
            DaifugoPlayerView view,
            DaifugoCpuThinking thinking,
            List<int> dangerHandCounts,
            double remainingCost
        )
        {
            bool isDangerous =
                dangerHandCounts.Contains(play.Count) && !thinking.IsControlNow(play);
            double score =
                (isDangerous ? -DangerousLeadPenalty : 0)
                - remainingCost
                - DaifugoRules.GetStrength(play, view.IsRevolution) * TieBreakScale
                + play.Count * SecondTieBreakScale;
            return CreateEvaluation(play, NormalTier, score, DaifugoMoveReason.Lead);
        }

        // 場にカードがある時
        // ・上がりそうなプレイヤーがいれば止める: 場を流せる手、なければ強い手ほど高い（パスより上）
        // ・手札が軽くなる手は、軽くなる量が大きいほど高い（パスより上）。同じなら縛りになる手、弱い手
        // ・勝ち切れそうな時の場を流せる手は、パスより上
        // ・それ以外（ペアを崩す手、温存したい場を流せる手など）はパスより下
        private static DaifugoMoveEvaluation EvaluateFollowPlay(
            CardPlay play,
            DaifugoPlayerView view,
            DaifugoCpuThinking thinking,
            List<int> dangerHandCounts,
            double remainingCost
        )
        {
            bool isControl = thinking.IsControlNow(play);
            if (dangerHandCounts.Count > 0)
            {
                double blockScore =
                    (
                        isControl
                            ? ControlBlockBonus
                            : DaifugoRules.GetStrength(play, view.IsStrengthReversed)
                    )
                    - remainingCost * TieBreakScale;
                return CreateEvaluation(play, NormalTier, blockScore, DaifugoMoveReason.Block);
            }

            double value = DaifugoHandEvaluator.RoundCost(
                GetFollowValue(play, thinking.HandEvaluation.Cost, thinking)
            );
            if (
                value
                >= PlayImprovementThreshold - Math.Pow(10, -DaifugoHandEvaluator.CostRoundingDigits)
            )
            {
                double score =
                    value
                    + (StartsSuitLock(play, view) ? SuitLockBonus : 0)
                    - DaifugoRules.GetStrength(play, view.IsRevolution) * FollowTieBreakScale;
                return CreateEvaluation(play, NormalTier, score, DaifugoMoveReason.ReduceHand);
            }

            DaifugoHandEvaluation remaining = thinking.EvaluateRemaining(play);
            if (isControl && remaining.WeakCount <= remaining.ControlCount + 1)
            {
                return CreateEvaluation(
                    play,
                    ControlTier,
                    -remainingCost,
                    DaifugoMoveReason.UseControl
                );
            }

            return CreateEvaluation(play, KeepHandTier, value, DaifugoMoveReason.KeepHand);
        }

        private static DaifugoMoveEvaluation CreateEvaluation(
            CardPlay play,
            int tier,
            double scoreInTier,
            DaifugoMoveReason reason
        )
        {
            return new DaifugoMoveEvaluation(play, GetScore(tier, scoreInTier), reason);
        }

        private static double GetScore(int tier, double scoreInTier)
        {
            return tier * TierWidth + scoreInTier;
        }

        // 場にカードがある時に play を出す価値（手札が軽くなる量。場を流せるなら、次に自分から出せる分を足す）
        private static double GetFollowValue(
            CardPlay play,
            double handCost,
            DaifugoCpuThinking thinking
        )
        {
            double value = handCost - thinking.GetRemainingCost(play);
            return thinking.IsControlNow(play) ? value + LeadValue : value;
        }

        // 上がりそうな他のプレイヤーの手札の枚数（いなければ空）
        // パスしたら出せないルールでは、パスしたプレイヤーは場が流れるまで出せないので除く
        // （場に出したプレイヤーはパスしていないので除かれず、場が流れると先に出せる）
        private static List<int> GetDangerHandCounts(DaifugoPlayerView view)
        {
            int dangerHandCount = IsInDangerOfDaifugoFall(view)
                ? DaifugoFallDangerHandCount
                : DangerHandCount;
            return DaifugoCpuThinking
                .GetActiveOpponents(view)
                .Where(player =>
                    !view.Settings.IsPassLockoutEnabled || !view.PassedPlayers.Contains(player)
                )
                .Select(player => view.HandCounts[player])
                .Where(handCount => handCount <= dangerHandCount)
                .Distinct()
                .ToList();
        }

        // 都落ちが有効で、自分が前のゲームの大富豪で、まだ誰も上がっていないか
        private static bool IsInDangerOfDaifugoFall(DaifugoPlayerView view)
        {
            return view.Settings.IsDaifugoFallEnabled
                && view.PreviousResult != null
                && view.PreviousResult.FindPlayer(DaifugoTitle.Daifugo) == view.Player
                && view.FinishOrder.Count == 0;
        }

        // 縛りが有効で、まだ縛られていない時に、play を出すと縛りになるか
        private static bool StartsSuitLock(CardPlay play, DaifugoPlayerView view)
        {
            return view.Settings.IsSuitLockEnabled
                && view.LockedSuits.Count == 0
                && DaifugoRules.GetNewSuitLock(play, view.PlayContext).Count > 0;
        }

        // 禁止上がりが有効で、play を出すと禁止のカードで上がる（反則上がりになる）か
        private static bool IsForbiddenFinish(CardPlay play, DaifugoPlayerView view)
        {
            return play.Count == view.Hand.Count
                && DaifugoRules.IsForbiddenFinishPlay(play, view.PlayContext);
        }

        // 禁止上がりが有効で、play を出すと残りの手札が禁止のカードだけになる（後で反則上がりになる）か
        // 11 バックは場が流れると戻るので、革命の状態だけで判定する
        private static bool LeavesOnlyForbiddenCards(CardPlay play, DaifugoPlayerView view)
        {
            return DaifugoRules.LeavesOnlyForbiddenCards(
                view.Hand,
                play,
                view.IsRevolution,
                view.Settings
            );
        }

        // cards から count 枚を選ぶ組み合わせ（cards の並び順を保つ）
        private static IEnumerable<List<Card>> EnumerateCombinations(List<Card> cards, int count)
        {
            if (count == 0)
            {
                yield return new List<Card>();
                yield break;
            }

            for (int index = 0; index <= cards.Count - count; index++)
            {
                List<Card> rest = cards.Skip(index + 1).ToList();
                foreach (List<Card> combination in EnumerateCombinations(rest, count - 1))
                {
                    combination.Insert(0, cards[index]);
                    yield return combination;
                }
            }
        }
    }
}
