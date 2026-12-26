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
    //   ・Weak は場に出たカードを覚えない（下のカードを数えることをせず、山札から自分の手札を除いたものを考える）
    // ・カードを数える: 山札から自分の手札と場に出たカードを除いたものを、他のプレイヤーが持っているかもしれないカードとして考える
    //   （例: 2 とジョーカーが出尽くしていれば、A は誰にも返されない）
    // ・手札の見積もり（DaifugoHandEvaluator）: 手札を同じ数字の組・階段に分け、
    //   誰にも返されない（場を流せる）手と、返されるかもしれない手（弱いほど重い）の数で、上がりやすさを見積もる
    //   ・ジョーカーは後で役に立つので、手札に残っている分だけ軽く見積もる（早いうちに単体や穴埋めで使わない）
    // ・出し切れるなら出す
    // ・勝ち切れる: 場を流せる手を出した後、残りの手札が「場を流せる手 + 最後に出す手 1 つ」に分けられるなら、
    //   場を流せる手から出して上がりまで持っていく（8 切り・スペ 3 返し・砂嵐・救急車も場を流せる手として扱う）
    //   上がるまでの手数が一番少ない手を選ぶ（例: 8 8 9 なら、8 を 1 枚ずつでなくペアで出す）
    // ・場が空の時は、出した後の手札が一番軽くなる手（一番弱い手）から出す。同じなら枚数の多い手
    // ・場にカードがある時は、手札が軽くなる（手が 1 つ減る）手があれば出す。ペアを崩すなど手が減らない手しかなければパスする
    //   ・場を流せる手は温存する。残りの手札で勝ち切れそうな時（返される手が、場を流せる手の数 + 1 以下）だけ出す
    //   ・縛りになる手は、他のプレイヤーが返しにくくなるので、少し強いくらいの手なら優先して出す（SuitLockBonus）
    //   ・パス禁止（IsForcedPlayEnabled）でパスできず、手が減らない手しかない時は、その中で弱い手を優先する（強いカードを温存する）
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
    //   ・7 渡し・9 戻し・10 捨て・Q ボンバー・カード交換でも、残りの手札が禁止のカードだけになる選び方は（他に選び方があれば）しない
    //   ・勝ち切る時は、禁止のカードを含まない手を最後に残す
    // ・カード交換では、渡した後の手札が一番軽くなるカード（ペアや階段を崩さない弱いカード）を渡す
    // ・7 渡し・9 戻し・10 捨ても、渡した・捨てた後の手札が一番軽くなるカードを選ぶ。7・9・10 を含む手は、その分も手札が減るものとして見積もる
    // ・Q ボンバーでは、捨てた後の自分の手札が一番軽くなる数字を選ぶ（同じなら、自分が多く持ち、他のプレイヤーが持っていそうにない数字）
    // ・9 もらいでは、他のプレイヤーが持っていそうなカードのうち一番強いもの（ジョーカー、なければ革命の向きで一番強い数字）を、手札の一番多いプレイヤーに要求する
    // ・4 止め・10 返し・7 カウンターは、出した後の手札が重くならなければ出す（4 止め・10 返しは、場を流して自分から出せる分も足して比べる）
    //   出し切って上がれるなら必ず出し、反則上がりになるなら出さない。両方出せる時は、出した後が軽くなる方（同じなら 4 止め）
    // ・場が複数ある時（ChooseMove）は、場ごとに「その場だけの普通の大富豪」としてスコアをつけ、全ての場の手を合わせて比べる
    //   （一方の場を捨ててもう一方で勝つ、などの場をまたぐ読みはしない）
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

        // 勝ち切る手を比べる時の、上がるまでの手数 1 つ分の重み（手札の重さの差より優先する）
        private const double WinOutPlayCountWeight = 10;

        // 勝ち切る手を比べる時の、不自然なところ 1 つ分の重み（上がるまでの手数より小さく、強さの差より大きい）
        private const double WinOutUnnaturalWeight = 1;

        // 勝ち切る手を比べる時の、枚数 1 枚分の重み（強さの差より小さく、手札の重さの差より大きい）
        private const double WinOutCardCountTieBreakScale = 0.0001;

        // 上がりそうなプレイヤーを止める時に、場を流せる手に足す量（どの強さよりも大きい）
        private const double ControlBlockBonus = 100;

        // 縛りになる手に足す量。1〜2 段階強いくらいまでなら縛りになる手を選ぶが、縛りのために 2 などを早く使わない程度に小さくする
        private const double SuitLockBonus = 0.15;

        // パスできない時に、手札が軽くならない手を比べる、強さ 1 段階分の重み
        // パス禁止では階段などを温存しにくいので、4 段階くらい弱い手なら、階段を崩してでも優先する
        // （例: 33 に、♠678 を崩して 77 を出し、QQQQ は崩さない）。ジョーカーを使うなど、手札がもっと重くなる手は避ける
        private const double ForcedKeepHandStrengthWeight = 0.6;

        // ヒント（EvaluateNaturalMoves）で、自然な手の中で一番スコアが高い手との差がこれ以内なら、弱い手を優先する
        internal const double NaturalScoreMargin = 1.0;

        // 同じくらいの手を比べるための、強さ・枚数の重み（手札の重さの差より小さい）
        private const double TieBreakScale = 0.001;
        private const double SecondTieBreakScale = 0.00001;
        private const double FollowTieBreakScale = 0.0005;

        // 勝ち切る手・止める手・場を流す手で、他が同じなら縛りになる手を選ぶための量（手札の重さ・強さの差より小さい）
        private const double SuitLockTieBreak = SecondTieBreakScale;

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
            return ChooseMove(new[] { view })?.Play;
        }

        // 場が複数ある時に、どの場に何を出すか（またはパス）を選ぶ。できる手がなければ null
        // views は DaifugoPlayerView.CreateForAllFields() で作る
        public DaifugoMoveEvaluation ChooseMove(IReadOnlyList<DaifugoPlayerView> views)
        {
            IReadOnlyList<DaifugoMoveEvaluation> moves = EvaluateMoves(views);
            if (moves.Count == 0)
            {
                return null;
            }

            // 上がれる時は、どの強さでも上がる
            if (Level == DaifugoCpuLevel.Strong || moves[0].Reason == DaifugoMoveReason.Finish)
            {
                return moves[0];
            }

            // 反則上がりになる手・後で反則上がりになる手は、他に手があれば選ばない
            List<DaifugoMoveEvaluation> safeMoves = moves
                .Where(move =>
                    move.Reason != DaifugoMoveReason.ForbiddenFinish
                    && move.Reason != DaifugoMoveReason.LeavesOnlyForbiddenCards
                )
                .ToList();
            if (safeMoves.Count == 0)
            {
                return moves[0];
            }

            // Normal は、親の時に一番強いカード（一番強い数字・ジョーカー）を含む手を、一番良い手でない限り選ばない
            // （順位の重みで選ぶと、初手から 2 を出すような不自然な手を選ぶことがあるため）
            if (Level == DaifugoCpuLevel.Normal)
            {
                List<DaifugoMoveEvaluation> naturalLeads = safeMoves
                    .Where(move =>
                        move == moves[0]
                        || move.IsPass
                        || !IsLeadWithStrongestCard(move.Play, GetView(views, move))
                    )
                    .ToList();
                if (naturalLeads.Count > 0)
                {
                    safeMoves = naturalLeads;
                }
            }

            return SelectByRank(safeMoves);
        }

        // 親（場にカードがない時）に、一番強いカード（今の強さの向きで一番強い数字か、ジョーカー）を含む手を出すか
        private static bool IsLeadWithStrongestCard(CardPlay play, DaifugoPlayerView view)
        {
            if (view.FieldPlay != null)
            {
                return false;
            }

            CardRank strongestRank = view.IsStrengthReversed
                ? view.Settings.WeakestRank
                : view.Settings.StrongestRank;
            return play.Cards.Any(card => card.IsJoker || card.Rank == strongestRank);
        }

        // 今できる手（出せる手を全てと、パスできるならパス）にスコアをつけ、スコアの大きい順に返す
        // （同じスコアなら、出せる手は view.LegalPlays の順で、パスは最後）
        // Weak は場に出たカードを覚えないので、他の強さとスコアが変わることがある
        public IReadOnlyList<DaifugoMoveEvaluation> EvaluateMoves(DaifugoPlayerView view)
        {
            return EvaluateMoves(new[] { view });
        }

        // 場が複数ある時に、全ての場の手（とパス）にスコアをつける。views は DaifugoPlayerView.CreateForAllFields() で作る
        public IReadOnlyList<DaifugoMoveEvaluation> EvaluateMoves(
            IReadOnlyList<DaifugoPlayerView> views
        )
        {
            if (views == null || views.Any(view => view == null))
            {
                throw new ArgumentNullException(nameof(views));
            }

            var moves = new List<DaifugoMoveEvaluation>();
            foreach (DaifugoPlayerView view in views.Where(view => view.LegalPlays.Count > 0))
            {
                var thinking = new DaifugoCpuThinking(
                    view,
                    GetRememberedPlayedCards(view.PlayedCards)
                );
                List<int> dangerHandCounts = GetDangerHandCounts(view);
                foreach (CardPlay play in view.LegalPlays)
                {
                    moves.Add(EvaluatePlay(play, view, thinking, dangerHandCounts));
                }
            }

            if (views.Any(view => view.CanPass))
            {
                moves.Add(
                    new DaifugoMoveEvaluation(null, GetScore(PassTier, 0), DaifugoMoveReason.Pass)
                );
            }

            // OrderByDescending は安定なので、同じスコアなら元の順のまま
            return moves.OrderByDescending(move => move.Score).ToList();
        }

        // ヒント向けに、EvaluateMoves() の順を、人の目から見て自然な手が先頭になるように並べ替える（スコアは変えない）
        // CPU は階段を残すためにペアを崩す・縛れない方を出す・ジョーカーで補う、などをすることがあり、ヒントとして見ると不自然なため、
        // 不自然な手（IsNaturalPlay() が false）を出す手があれば、それを先頭にする
        // ・先頭にするのは、自然な出す手のうち、その中で一番スコアが高い手との差が NaturalScoreMargin 以内の手で、一番弱い手（同じなら枚数が多い手）
        // ・自然な出す手は、CPU が一番に選ぶ手と同じ段階のものに限る（パスより悪い手・後で反則上がりになる手などは先頭にしない）
        // ・CPU が一番に選ぶ手が、パス・上がる手・勝ち切る手・上がりそうな人を止める手の時と、自然な出す手がない時は並べ替えない
        public IReadOnlyList<DaifugoMoveEvaluation> EvaluateNaturalMoves(
            IReadOnlyList<DaifugoPlayerView> views
        )
        {
            IReadOnlyList<DaifugoMoveEvaluation> moves = EvaluateMoves(views);
            if (moves.Count == 0)
            {
                return moves;
            }

            DaifugoMoveEvaluation best = moves[0];
            if (
                best.IsPass
                || best.Reason == DaifugoMoveReason.Finish
                || best.Reason == DaifugoMoveReason.WinOut
                || best.Reason == DaifugoMoveReason.Block
            )
            {
                return moves;
            }

            int bestTier = GetTier(best.Score);
            List<DaifugoMoveEvaluation> naturalMoves = moves
                .Where(move =>
                    !move.IsPass
                    && GetTier(move.Score) == bestTier
                    && IsNaturalPlay(move.Play, GetView(views, move))
                )
                .ToList();
            if (naturalMoves.Count == 0)
            {
                return moves;
            }

            double topScore = naturalMoves.Max(move => move.Score);
            DaifugoMoveEvaluation natural = naturalMoves
                .Where(move => move.Score >= topScore - NaturalScoreMargin)
                .OrderBy(move =>
                    DaifugoRules.GetStrength(move.Play, GetView(views, move).IsStrengthReversed)
                )
                .ThenByDescending(move => move.Play.Count)
                .ThenByDescending(move => move.Score)
                .First();
            return new[] { natural }.Concat(moves.Where(move => move != natural)).ToList();
        }

        // move の場の view（場が 1 つなら views[0]）
        private static DaifugoPlayerView GetView(
            IReadOnlyList<DaifugoPlayerView> views,
            DaifugoMoveEvaluation move
        )
        {
            return views.FirstOrDefault(view => view.Field == move.Field) ?? views[0];
        }

        // 人の目から見て自然な手か
        // ・同じ数字の組を出す時に、手札にある同じ数字を残さない（ペアなどを崩さない）
        // ・ジョーカーで補わない（ジョーカーだけの手はよい）
        // ・縛れる手が同じ強さの中にあるのに、縛れない方を出さない
        internal static bool IsNaturalPlay(CardPlay play, DaifugoPlayerView view)
        {
            return !SplitsGroup(play, view.Hand)
                && !(play.ContainsJoker && !play.IsJokerOnly)
                && !MissesSuitLock(play, view);
        }

        // 勝ち切る手の不自然なところの数（ジョーカーを使う・同じ数字の組を崩す）
        private static int GetWinOutUnnaturalCount(CardPlay play, DaifugoPlayerView view)
        {
            return (play.ContainsJoker ? 1 : 0) + (SplitsGroup(play, view.Hand) ? 1 : 0);
        }

        // 同じ数字の組を出す時に、手札にある同じ数字を残す（ペアなどを崩す）か
        private static bool SplitsGroup(CardPlay play, IReadOnlyList<Card> hand)
        {
            if (play.Type != PlayType.Group || play.IsJokerOnly)
            {
                return false;
            }

            CardRank rank = play.Cards.First(card => !card.IsJoker).Rank;
            return hand.Count(card => !card.IsJoker && card.Rank == rank)
                > play.Cards.Count(card => !card.IsJoker);
        }

        // 同じ形・枚数・強さで縛れる手（スート・色）があるのに、play では縛れないか
        private static bool MissesSuitLock(CardPlay play, DaifugoPlayerView view)
        {
            DaifugoPlayContext context = view.PlayContext;
            if (view.FieldPlay == null || DaifugoRules.StartsLock(play, context))
            {
                return false;
            }

            return view.LegalPlays.Any(other =>
                other.Type == play.Type
                && other.Count == play.Count
                && other.Strength == play.Strength
                && DaifugoRules.StartsLock(other, context)
            );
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
                view.Settings,
                excludedCards: view.Settings.UnexchangeableCards
            );
        }

        // カードを出した後に選ぶこと（7 渡し・9 戻し・10 捨て・Q ボンバー・9 もらい・K 牧師・4 止め / 7 カウンター・4 爆破）を、種類に応じて
        // ChoosePendingCards / ChooseBombRanks / ChooseDemand / ChooseEightCutCounter で選ぶ
        public DaifugoChoiceAnswer ChoosePendingChoice(DaifugoPlayerView view)
        {
            DaifugoPendingChoice choice = ValidateChoice(view);
            switch (choice.Kind)
            {
                case DaifugoChoiceKind.GiveCards:
                case DaifugoChoiceKind.ReturnCards:
                case DaifugoChoiceKind.PassAroundCards:
                case DaifugoChoiceKind.DiscardCards:
                case DaifugoChoiceKind.BlastCards:
                    return DaifugoChoiceAnswer.FromCards(ChoosePendingCards(view));
                case DaifugoChoiceKind.BombRanks:
                    return DaifugoChoiceAnswer.FromRanks(ChooseBombRanks(view));
                case DaifugoChoiceKind.DemandCards:
                    return ChooseDemand(view);
                case DaifugoChoiceKind.EightCutCounter:
                    CardPlay counter = ChooseEightCutCounter(view);
                    return counter == null
                        ? DaifugoChoiceAnswer.Pass()
                        : DaifugoChoiceAnswer.FromCards(counter.Cards);
                default:
                    throw new ArgumentException(
                        $"Unsupported choice kind: {choice.Kind}",
                        nameof(view)
                    );
            }
        }

        // 7 渡し・9 戻し・K 牧師・10 捨て・4 爆破で、渡した・捨てた後の手札が一番軽くなるカードを選ぶ（同じなら弱いカード）。ジョーカーはなるべく選ばない
        // excludedCards は選ばない
        public IReadOnlyList<Card> ChoosePendingCards(DaifugoPlayerView view)
        {
            DaifugoPendingChoice choice = ValidateChoice(view);
            if (
                choice.Kind != DaifugoChoiceKind.GiveCards
                && choice.Kind != DaifugoChoiceKind.ReturnCards
                && choice.Kind != DaifugoChoiceKind.PassAroundCards
                && choice.Kind != DaifugoChoiceKind.DiscardCards
                && choice.Kind != DaifugoChoiceKind.BlastCards
            )
            {
                throw new ArgumentException(
                    "The pending choice is not a card choice",
                    nameof(view)
                );
            }

            return ChooseCardsToRemove(
                view.Hand,
                choice.Count,
                GetRememberedPlayedCards(view.PlayedCards),
                view.IsRevolution,
                view.Settings,
                excludedCards: Array.Empty<Card>()
            );
        }

        // Q ボンバーで、捨てた後の自分の手札が一番軽くなる数字を選ぶ
        // 同じなら、自分が多く持っている数字、他のプレイヤーが持っていそうにない数字（他のプレイヤーの手札を減らさない）、弱い数字の順
        // あり得るカードにない数字は、他の数字を選び終えた後に選ぶ
        // 複数選ぶ時は 1 つずつ、それまでに選んだ数字を捨てた後の手札で選ぶ（組み合わせると禁止のカードだけが残る、などを避ける）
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
                GetRememberedPlayedCards(view.PlayedCards),
                view.Settings.PossibleCards
            );
            var evaluator = new DaifugoHandEvaluator(
                view.Hand,
                unknownCards,
                view.IsRevolution,
                view.Settings
            );
            var chosenRanks = new List<CardRank>();
            List<Card> remaining = view.Hand.ToList();
            for (int count = 0; count < choice.Count; count++)
            {
                CardRank bestRank = Card
                    .NumberRanks.Where(rank => !chosenRanks.Contains(rank))
                    .OrderBy(rank =>
                        view.Settings.PossibleCards.Any(card => !card.IsJoker && card.Rank == rank)
                            ? 0
                            : 1
                    )
                    .ThenBy(rank =>
                        DaifugoHandEvaluator.RoundCost(
                            evaluator.Evaluate(RemoveRank(remaining, rank)).Cost
                        )
                    )
                    .ThenByDescending(rank =>
                        remaining.Count(card => !card.IsJoker && card.Rank == rank)
                    )
                    .ThenBy(rank => unknownCards.Count(card => !card.IsJoker && card.Rank == rank))
                    .ThenBy(rank => rank)
                    .First();
                chosenRanks.Add(bestRank);
                remaining = RemoveRank(remaining, bestRank);
            }

            return chosenRanks;
        }

        // 9 もらいで、もらう相手と数字を選ぶ（DaifugoChoiceAnswer.FromDemand）
        // 数字は、他のプレイヤーが持っていそうなカード（あり得るカードから、自分の手札と覚えている出たカードを除いたもの）のうち一番強いもの
        // （ジョーカー、なければ革命の向きで一番強い数字。持っていそうなカードがなければ、一番強い数字）
        // 相手は、手札の一番多いプレイヤー（同じなら、手番の回る順で近いプレイヤー）
        public DaifugoChoiceAnswer ChooseDemand(DaifugoPlayerView view)
        {
            DaifugoPendingChoice choice = ValidateChoice(view);
            if (choice.Kind != DaifugoChoiceKind.DemandCards)
            {
                throw new ArgumentException(
                    "The pending choice is not a demand choice",
                    nameof(view)
                );
            }

            List<int> targets = GetDemandTargets(view);
            if (targets.Count == 0)
            {
                throw new ArgumentException(
                    "There is no player to demand cards from",
                    nameof(view)
                );
            }

            int playerCount = view.HandCounts.Count;
            int target = targets
                .OrderByDescending(candidate => view.HandCounts[candidate])
                .ThenBy(candidate =>
                    (
                        (
                            view.IsTurnOrderReversed
                                ? view.Player - candidate
                                : candidate - view.Player
                        ) + playerCount
                    ) % playerCount
                )
                .First();

            List<Card> unknownCards = DaifugoHandEvaluator.GetUnknownCards(
                view.Hand,
                GetRememberedPlayedCards(view.PlayedCards),
                view.Settings.PossibleCards
            );
            IEnumerable<CardRank> ranksByStrength = view.IsRevolution
                ? Card.NumberRanks.OrderBy(rank => rank)
                : Card.NumberRanks.OrderByDescending(rank => rank);
            // ジョーカーは CardRank.None で表す
            List<CardRank> candidates = new[] { CardRank.None }.Concat(ranksByStrength).ToList();
            List<CardRank> heldRanks = candidates
                .Where(rank =>
                    unknownCards.Any(card =>
                        rank == CardRank.None ? card.IsJoker : !card.IsJoker && card.Rank == rank
                    )
                )
                .ToList();
            CardRank demandedRank = heldRanks.Count > 0 ? heldRanks[0] : ranksByStrength.First();
            return DaifugoChoiceAnswer.FromDemand(target, demandedRank);
        }

        // 9 もらいで、もらう相手に選べるプレイヤー（自分以外の、まだ上がっていなくて手札が残っているプレイヤー。DaifugoGame.GetDemandTargets() と同じ）
        private static List<int> GetDemandTargets(DaifugoPlayerView view)
        {
            return Enumerable
                .Range(0, view.HandCounts.Count)
                .Where(candidate =>
                    candidate != view.Player
                    && view.HandCounts[candidate] > 0
                    && !view.FinishOrder.Contains(candidate)
                    && !view.ForbiddenFinishPlayers.Contains(candidate)
                    && !view.RetiredPlayers.Contains(candidate)
                )
                .ToList();
        }

        // 4 止め・10 返し・7 カウンターで出す手を選ぶ（出さないなら null）
        // 出した後の手札の重さ（4 止め・10 返しは、場を流して自分から出せる分（LeadValue）を引く）が、今の手札より重くならない手のうち、一番軽くなる手
        // 出し切って上がれる手は必ず選び、反則上がりになる手は選ばない
        public CardPlay ChooseEightCutCounter(DaifugoPlayerView view)
        {
            DaifugoPendingChoice choice = ValidateChoice(view);
            if (choice.Kind != DaifugoChoiceKind.EightCutCounter || view.FieldPlay == null)
            {
                throw new ArgumentException(
                    "The pending choice is not an eight cut counter",
                    nameof(view)
                );
            }

            IReadOnlyList<CardPlay> counters = DaifugoRules.GetEightCutCounters(
                view.Hand,
                view.FieldPlay,
                view.Settings
            );
            if (counters.Count == 0)
            {
                return null;
            }

            var evaluator = new DaifugoHandEvaluator(
                view.Hand,
                DaifugoHandEvaluator.GetUnknownCards(
                    view.Hand,
                    GetRememberedPlayedCards(view.PlayedCards),
                    view.Settings.PossibleCards
                ),
                view.IsRevolution,
                view.Settings
            );
            double currentCost = evaluator.Evaluate(view.Hand).Cost;
            CardPlay bestCounter = null;
            double bestValue = 0;
            foreach (CardPlay counter in counters)
            {
                if (IsForbiddenFinish(counter, view))
                {
                    continue;
                }

                List<Card> remaining = view.Hand.ToList();
                foreach (Card card in counter.Cards)
                {
                    remaining.Remove(card);
                }

                if (remaining.Count == 0)
                {
                    return counter;
                }

                double value = currentCost - evaluator.Evaluate(remaining).Cost;
                if (
                    DaifugoRules.IsFourStop(counter, view.FieldPlay, view.Settings)
                    || DaifugoRules.IsTenReturn(counter, view.FieldPlay, view.Settings)
                )
                {
                    value += LeadValue;
                }

                value = DaifugoHandEvaluator.RoundCost(value);
                if (value >= 0 && (bestCounter == null || value > bestValue))
                {
                    bestCounter = counter;
                    bestValue = value;
                }
            }

            return bestCounter;
        }

        // cards から rank のカード（ジョーカーを除く）を除いたもの
        private static List<Card> RemoveRank(IReadOnlyList<Card> cards, CardRank rank)
        {
            return cards.Where(card => card.IsJoker || card.Rank != rank).ToList();
        }

        // 覚えている、場に出たカード（Weak は覚えていないので空）
        private IReadOnlyList<Card> GetRememberedPlayedCards(IReadOnlyList<Card> playedCards)
        {
            return Level == DaifugoCpuLevel.Weak ? Array.Empty<Card>() : playedCards;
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
        // excludedCards は選ばない
        private IReadOnlyList<Card> ChooseCardsToRemove(
            IReadOnlyList<Card> hand,
            int count,
            IReadOnlyList<Card> playedCards,
            bool isRevolution,
            DaifugoRuleSettings settings,
            IReadOnlyList<Card> excludedCards
        )
        {
            List<Card> sorted = hand.ToList();
            sorted.Sort(Card.CompareByStrength);

            List<Card> selectable = sorted.Where(card => !excludedCards.Contains(card)).ToList();
            List<Card> candidates = selectable
                .Where(card => !card.IsJoker)
                .Take(MaxExchangeCandidateCount)
                .ToList();
            if (candidates.Count < count)
            {
                return selectable.Take(count).ToList();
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
            if (Level == DaifugoCpuLevel.Strong)
            {
                return orderedCombinations[0];
            }

            // 残りの手札が禁止のカードだけになる（後で反則上がりになる）選び方は、他に選び方があれば選ばない
            List<List<Card>> safeCombinations = orderedCombinations
                .Where(cards =>
                    !evaluator.IsOnlyForbiddenCards(DaifugoCpuThinking.RemoveCards(sorted, cards))
                )
                .ToList();
            return SelectByRank(
                safeCombinations.Count > 0 ? safeCombinations : orderedCombinations
            );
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
                    view,
                    ForbiddenFinishTier,
                    -DaifugoRules.GetStrength(play, view.IsStrengthReversed) * TieBreakScale,
                    DaifugoMoveReason.ForbiddenFinish
                );
            }

            // ラッキーセブンも、残りの手札に関係なくその場で上がれる
            if (play.Count == view.Hand.Count || CausesLuckySeven(play, view))
            {
                return CreateEvaluation(play, view, FinishTier, 0, DaifugoMoveReason.Finish);
            }

            double remainingCost = DaifugoHandEvaluator.RoundCost(thinking.GetRemainingCost(play));
            if (thinking.IsControlNow(play) && thinking.CanWinOutAfter(play))
            {
                // どの手から出しても勝ち切れるので、上がるまでの手数が同じなら、人の目から見て自然な順にする
                // （ジョーカーを使う手・同じ数字の組を崩す手は後に回し、弱い手・枚数の多い手から出す）
                return CreateEvaluation(
                    play,
                    view,
                    WinOutTier,
                    -thinking.GetWinOutPlayCountAfter(play) * WinOutPlayCountWeight
                        - GetWinOutUnnaturalCount(play, view) * WinOutUnnaturalWeight
                        - DaifugoRules.GetStrength(play, view.IsStrengthReversed) * TieBreakScale
                        + play.Count * WinOutCardCountTieBreakScale
                        - remainingCost * SecondTieBreakScale
                        + GetSuitLockTieBreak(play, view),
                    DaifugoMoveReason.WinOut
                );
            }

            if (LeavesOnlyForbiddenCards(play, view))
            {
                return CreateEvaluation(
                    play,
                    view,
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
        // 場が複数ある時に、カードがある場の手（手札が軽くなる量で比べる）と比べられるように、今の手札の重さからの差にする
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
                + DaifugoHandEvaluator.RoundCost(thinking.HandEvaluation.Cost)
                - remainingCost
                - DaifugoRules.GetStrength(play, view.IsRevolution) * TieBreakScale
                + play.Count * SecondTieBreakScale;
            return CreateEvaluation(play, view, NormalTier, score, DaifugoMoveReason.Lead);
        }

        // 場にカードがある時
        // ・上がりそうなプレイヤーがいれば止める: 場を流せる手、なければ強い手ほど高い（パスより上）
        // ・手札が軽くなる手は、軽くなる量が大きいほど高い（パスより上）。同じなら縛りになる手、弱い手
        // ・勝ち切れそうな時の場を流せる手は、パスより上
        // ・それ以外（ペアを崩す手、温存したい場を流せる手など）はパスより下。パスできない時（パス禁止）は、弱い手ほど高い。同じなら縛りになる手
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
                    - remainingCost * TieBreakScale
                    + GetSuitLockTieBreak(play, view);
                return CreateEvaluation(
                    play,
                    view,
                    NormalTier,
                    blockScore,
                    DaifugoMoveReason.Block
                );
            }

            double suitLockBonus = StartsSuitLock(play, view) ? SuitLockBonus : 0;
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
                    + suitLockBonus
                    - DaifugoRules.GetStrength(play, view.IsRevolution) * FollowTieBreakScale;
                return CreateEvaluation(
                    play,
                    view,
                    NormalTier,
                    score,
                    DaifugoMoveReason.ReduceHand
                );
            }

            DaifugoHandEvaluation remaining = thinking.EvaluateRemaining(play);
            if (isControl && remaining.WeakCount <= remaining.ControlCount + 1)
            {
                return CreateEvaluation(
                    play,
                    view,
                    ControlTier,
                    -remainingCost + GetSuitLockTieBreak(play, view),
                    DaifugoMoveReason.UseControl
                );
            }

            double strengthPenalty = view.CanPass
                ? 0
                : DaifugoRules.GetStrength(play, view.IsStrengthReversed)
                    * ForcedKeepHandStrengthWeight;
            return CreateEvaluation(
                play,
                view,
                KeepHandTier,
                value + suitLockBonus - strengthPenalty,
                DaifugoMoveReason.KeepHand
            );
        }

        private static DaifugoMoveEvaluation CreateEvaluation(
            CardPlay play,
            DaifugoPlayerView view,
            int tier,
            double scoreInTier,
            DaifugoMoveReason reason
        )
        {
            return new DaifugoMoveEvaluation(play, GetScore(tier, scoreInTier), reason, view.Field);
        }

        private static double GetScore(int tier, double scoreInTier)
        {
            return tier * TierWidth + scoreInTier;
        }

        // スコアの段階（段階の中の点数は ±TierWidth / 2 に収まるので、四捨五入で求まる）
        private static int GetTier(double score)
        {
            return (int)Math.Round(score / TierWidth);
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

        // 縛り（スート・色）が有効で、まだ縛られていない時に、play を出すと縛りになるか
        private static bool StartsSuitLock(CardPlay play, DaifugoPlayerView view)
        {
            return DaifugoRules.StartsLock(play, view.PlayContext);
        }

        // 縛りになる手なら SuitLockTieBreak（他が同じなら縛りになる手を選ぶ）
        private static double GetSuitLockTieBreak(CardPlay play, DaifugoPlayerView view)
        {
            return view.FieldPlay != null && StartsSuitLock(play, view) ? SuitLockTieBreak : 0;
        }

        // play を出すとラッキーセブンになるか（6 バリア中は起きない）
        private static bool CausesLuckySeven(CardPlay play, DaifugoPlayerView view)
        {
            return DaifugoRules.CausesLuckySeven(
                play,
                view.IsSixBarrier ? view.Settings.WithoutPlayEffects() : view.Settings
            );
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
