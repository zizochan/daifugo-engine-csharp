using System;
using System.Collections.Generic;
using System.Linq;

namespace Zizo.Daifugo
{
    // CPU が手札の良し悪しを見積もる
    // ・まだ見えていないカード（他のプレイヤーの手札にあり得るカード）を数え、手が返されるかを判定する
    // ・手札を、場が空の時に出す手（同じ数字の組・階段・エンペラー）に分け、手札の重さ（Cost）が一番小さくなる分け方を探す
    //   ・誰にも返されない（場を流せる）手は ControlPlayCost、それ以外は 1〜2。次の 2 つを FollowValueWeight で混ぜる
    //     ・自分から出した時に返されやすいか（返せる強さの種類が多いほど重い）
    //     ・他のプレイヤーの手に返す時に使いやすいか（返せる強さの種類が少ない、つまり弱い手ほど重い）
    //     例えば 11 バックの J は、自分から出すと弱い数字で返されるが、他のプレイヤーの手に返す時は強い手として使える
    // ・場が流れた後に出す手として見積もるため、強さの向きは革命の状態だけで考える（11 バックは、その手で J を出す時だけ考える）
    // ・ジョーカーは、どの手にも使えて後で役に立つので、手札に残っている分だけ軽くする（JokerHoldCost）
    // ・禁止上がりが有効な場合、禁止のカードだけが残った手札（上がると反則上がりになる）は、どの分け方よりも重くする
    internal sealed class DaifugoHandEvaluator
    {
        // 誰にも返されない手の重さ
        public const double ControlPlayCost = -1;

        // 返される可能性のある手の重さの最小値（これに、返せる強さの種類の割合を足す）
        public const double WeakPlayBaseCost = 1;

        // 手札に残っているジョーカー 1 枚分の重さ（返される手 1 つ分軽くする）
        // スペ 3 返しが有効だと、ジョーカー 1 枚の手は返される手になるため、これがないと早いうちから使ってしまう
        public const double JokerHoldCost = -WeakPlayBaseCost;

        // 禁止のカードだけが残った手札に足す重さ（どの分け方の差よりも大きい）
        public const double OnlyForbiddenCardsCost = 100;

        // 重さを比べる時の丸めの桁数（計算誤差で順番が変わらないように）
        public const int CostRoundingDigits = 6;

        // 強さの種類の数（数字 13 種類とジョーカー）
        private const int StrengthLevelCount = 13 + 1;

        // 返される手の重さのうち、他のプレイヤーの手に返す時の使いやすさの割合（残りは、自分から出した時の返されやすさ）
        internal const double FollowValueWeight = 0.7;

        // 分け方を探す局面の数の上限。これを超えたら、数字ごとにまとめるだけの簡易な分け方にする
        private const int MaxSearchStateCount = 20000;

        // 分け方を探せる手札の枚数の上限（カードをビットで表すため）。これより多い手札は、数字ごとにまとめるだけの簡易な分け方にする
        // （配った時の上限より多くても、カード交換・7 渡しで受け取って超えることがある）
        internal const int MaxSearchHandCardCount = sizeof(ulong) * 8;

        // 勝ち切れる分け方がないことを表す手数
        private const int CannotWinOut = int.MaxValue;

        private readonly List<Card> _hand;
        private readonly List<Card> _unknownCards;
        private readonly bool _isRevolution;
        private readonly DaifugoRuleSettings _settings;
        private readonly int _maxOpponentHandCount;
        private readonly DaifugoTitle? _title;

        private readonly Dictionary<ulong, DaifugoHandEvaluation> _memo =
            new Dictionary<ulong, DaifugoHandEvaluation>();
        private readonly Dictionary<(ulong mask, bool hasLastPlay), int> _winOutPlayCounts =
            new Dictionary<(ulong mask, bool hasLastPlay), int>();
        private readonly Dictionary<string, double> _playCosts = new Dictionary<string, double>();

        // hand: 見積もる手札（Evaluate() には、この一部を渡す）
        // unknownCards: 他のプレイヤーの手札にあり得るカード
        // maxOpponentHandCount: まだ上がっていない他のプレイヤーの手札の最大枚数（これより多い枚数の手は返されない）
        // title: 手札を持つプレイヤーの前のゲームの身分（一揆になる手を見分けるのに使う。なければ null）
        public DaifugoHandEvaluator(
            IReadOnlyList<Card> hand,
            IReadOnlyList<Card> unknownCards,
            bool isRevolution,
            DaifugoRuleSettings settings,
            int maxOpponentHandCount = int.MaxValue,
            DaifugoTitle? title = null
        )
        {
            if (hand == null)
            {
                throw new ArgumentNullException(nameof(hand));
            }

            _hand = hand.ToList();
            _hand.Sort(Card.CompareByStrength);
            _unknownCards =
                unknownCards?.ToList() ?? throw new ArgumentNullException(nameof(unknownCards));
            _isRevolution = isRevolution;
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _maxOpponentHandCount = maxOpponentHandCount;
            _title = title;
        }

        // 重さを比べるために丸める（計算誤差で順番が変わらないように）
        public static double RoundCost(double cost)
        {
            return Math.Round(cost, CostRoundingDigits);
        }

        // あり得るカード（DaifugoRuleSettings.PossibleCards）から、自分の手札と場に出たカードを除いたカード（他のプレイヤーの手札にあり得るカード）
        public static List<Card> GetUnknownCards(
            IReadOnlyList<Card> hand,
            IReadOnlyList<Card> playedCards,
            IReadOnlyList<Card> possibleCards
        )
        {
            List<Card> unknownCards = possibleCards.ToList();
            foreach (Card card in hand.Concat(playedCards))
            {
                unknownCards.Remove(card);
            }

            return unknownCards;
        }

        // 他のプレイヤーが play を返せないか（isReversed: 返す時の強さの向き、lockedSuits: 返す時の縛り、
        // isTenSealed / isSixBarrier: 返す時に 10 封じ中か・6 バリア中か、lockedColors: 返す時の色縛り）
        public bool IsUnbeatable(
            CardPlay play,
            bool isReversed,
            IReadOnlyCollection<CardSuit> lockedSuits,
            bool isTenSealed = false,
            bool isSixBarrier = false,
            IReadOnlyCollection<CardColor> lockedColors = null
        )
        {
            return play.Count > _maxOpponentHandCount
                || GetBeatingPlays(
                    play,
                    isReversed,
                    lockedSuits,
                    isTenSealed,
                    isSixBarrier,
                    lockedColors
                ).Count == 0;
        }

        // 手札の一部（remaining）を、一番重さの小さい分け方で分けた結果
        // 手札が MaxSearchHandCardCount 枚より多い場合は、数字ごとにまとめるだけの簡易な分け方の結果
        // 重さには、残っているジョーカーの分（JokerHoldCost）と、禁止のカードだけが残った分（OnlyForbiddenCardsCost）を含む
        public DaifugoHandEvaluation Evaluate(IReadOnlyList<Card> remaining)
        {
            if (remaining == null)
            {
                throw new ArgumentNullException(nameof(remaining));
            }

            DaifugoHandEvaluation evaluation;
            if (_hand.Count <= MaxSearchHandCardCount)
            {
                evaluation = Solve(ToMask(remaining));
            }
            else
            {
                if (!DaifugoRules.ContainsAll(_hand, remaining))
                {
                    throw new ArgumentException(
                        "Some cards are not in the hand",
                        nameof(remaining)
                    );
                }

                evaluation = SolveSimply(remaining);
            }

            double extraCost =
                remaining.Count(card => card.IsJoker) * JokerHoldCost
                + (IsOnlyForbiddenCards(remaining) ? OnlyForbiddenCardsCost : 0);
            return evaluation.AddCost(extraCost);
        }

        // remaining を「場を流せる手 + 最後に出す手 1 つ」に分けて上がるまでの、一番少ない手数（分けられなければ null）
        // 最後に出す手は、返される手でもよいが、禁止のカードで上がる手にはしない
        // 手札が MaxSearchHandCardCount 枚より多い場合や、局面の数が上限を超えた場合は、分け方を探さない（null になることがある）
        public int? FindMinWinOutPlayCount(IReadOnlyList<Card> remaining)
        {
            if (remaining == null)
            {
                throw new ArgumentNullException(nameof(remaining));
            }

            if (_hand.Count > MaxSearchHandCardCount)
            {
                return null;
            }

            int playCount = SolveWinOutPlayCount(ToMask(remaining), hasLastPlay: false);
            return playCount == CannotWinOut ? (int?)null : playCount;
        }

        // 禁止上がりが有効で、cards が禁止のカードだけか（空なら false）。強さの向きは革命の状態で判定する
        public bool IsOnlyForbiddenCards(IReadOnlyList<Card> cards)
        {
            return _settings.IsForbiddenFinishEnabled
                && cards.Count > 0
                && cards.All(card =>
                    DaifugoRules.IsForbiddenFinishCard(card, _isRevolution, _settings)
                );
        }

        // 場が流れた後に、play を場が空の時に出すとして、重さと、場を流せるかを返す
        public double GetPlayCost(CardPlay play, out bool isControl)
        {
            string key = play.Key;
            if (!_playCosts.TryGetValue(key, out double cost))
            {
                cost = CalculatePlayCost(play);
                _playCosts.Add(key, cost);
            }

            isControl = cost == ControlPlayCost;
            return cost;
        }

        private double CalculatePlayCost(CardPlay play)
        {
            // 8 切り・砂嵐・救急車は、出すと場が流れる（場が空の時に出すので、スペ 3 返しは考えない）
            if (
                DaifugoRules.CausesFieldClear(play, null, _settings)
                || play.Count > _maxOpponentHandCount
            )
            {
                return ControlPlayCost;
            }

            // その手で J を出すと、11 バックで強さが逆になった状態で返される（10 を出すと 10 封じ、6 を出すと 6 バリアの状態で返される）
            bool isReversed = _isRevolution != DaifugoRules.CausesElevenBack(play, _settings);
            IReadOnlyList<CardPlay> beatingPlays = GetBeatingPlays(
                play,
                isReversed,
                null,
                DaifugoRules.CausesTenSeal(play, _settings),
                DaifugoRules.CausesSixBarrier(play, _settings)
            );
            if (beatingPlays.Count == 0)
            {
                return ControlPlayCost;
            }

            int beatingLevelCount = beatingPlays
                .Select(beatingPlay => beatingPlay.Strength)
                .Distinct()
                .Count();
            double returnedRatio = Math.Min(1.0, (double)beatingLevelCount / StrengthLevelCount);
            double unusableRatio = 1 - (double)GetFollowableLevelCount(play) / StrengthLevelCount;
            return WeakPlayBaseCost
                + (1 - FollowValueWeight) * returnedRatio
                + FollowValueWeight * unusableRatio;
        }

        // 他のプレイヤーの手に返す時に、play で返せる強さの種類の数（play より弱い数字の数。ジョーカーだけの手は全て）
        // 返す時は 11 バックになる前の強さで比べるので、強さの向きは革命の状態だけで考える
        private int GetFollowableLevelCount(CardPlay play)
        {
            if (play.IsJokerOnly)
            {
                return StrengthLevelCount - 1;
            }

            return _isRevolution
                ? (int)CardRank.Two - play.Strength
                : play.Strength - (int)CardRank.Three;
        }

        private IReadOnlyList<CardPlay> GetBeatingPlays(
            CardPlay play,
            bool isReversed,
            IReadOnlyCollection<CardSuit> lockedSuits,
            bool isTenSealed,
            bool isSixBarrier,
            IReadOnlyCollection<CardColor> lockedColors = null
        )
        {
            // 偶奇場では、play を出した場は play と同じ偶奇の場なので、返す手も同じ偶奇に限る（ジョーカーだけの手は、どちらの場でも出せる）
            DaifugoParity? fieldParity =
                _settings.IsParityFieldEnabled && !play.IsJokerOnly
                    ? DaifugoRules.GetParity(play.LowestRank)
                    : (DaifugoParity?)null;
            return DaifugoRules.GetLegalPlays(
                _unknownCards,
                new DaifugoPlayContext(
                    _settings,
                    play,
                    isReversed,
                    lockedSuits,
                    fieldParity: fieldParity,
                    isTenSealed: isTenSealed,
                    isSixBarrier: isSixBarrier,
                    lockedColors: lockedColors
                )
            );
        }

        private ulong ToMask(IReadOnlyList<Card> remaining)
        {
            ulong mask = 0;
            foreach (Card card in remaining)
            {
                int index = FindIndex(mask, handCard => handCard == card, isInMask: false);
                if (index < 0)
                {
                    throw new ArgumentException(
                        "Some cards are not in the hand",
                        nameof(remaining)
                    );
                }

                mask |= Bit(index);
            }

            return mask;
        }

        private DaifugoHandEvaluation Solve(ulong mask)
        {
            if (mask == 0)
            {
                return DaifugoHandEvaluation.Empty;
            }

            if (_memo.TryGetValue(mask, out DaifugoHandEvaluation memoized))
            {
                return memoized;
            }

            DaifugoHandEvaluation best;
            if (_memo.Count >= MaxSearchStateCount)
            {
                best = SolveSimply(GetCards(mask));
            }
            else
            {
                best = null;
                // 一番弱いカードを含む手を全て試す（手札は弱い順に並んでいるので、一番下のビット）
                foreach ((CardPlay play, ulong usedMask) in EnumeratePlaysWithLowestCard(mask))
                {
                    double playCost = GetPlayCost(play, out bool isControl);
                    DaifugoHandEvaluation rest = Solve(mask & ~usedMask);
                    if (best == null || playCost + rest.Cost < best.Cost)
                    {
                        best = rest.Add(play, playCost, isControl);
                    }
                }
            }

            _memo[mask] = best;
            return best;
        }

        // hasLastPlay: 最後に出す手を、もう決めたか（残りは全て場を流せる手でなければならない）
        private int SolveWinOutPlayCount(ulong mask, bool hasLastPlay)
        {
            if (mask == 0)
            {
                return hasLastPlay ? 0 : CannotWinOut;
            }

            if (_winOutPlayCounts.TryGetValue((mask, hasLastPlay), out int memoized))
            {
                return memoized;
            }

            if (_winOutPlayCounts.Count >= MaxSearchStateCount)
            {
                return CannotWinOut;
            }

            int best = CannotWinOut;
            foreach ((CardPlay play, ulong usedMask) in EnumeratePlaysWithLowestCard(mask))
            {
                ulong restMask = mask & ~usedMask;
                GetPlayCost(play, out bool isControl);

                // 途中で革命を起こすと、残りの手が場を流せなくなることがあるので、革命・一揆になる手は最後にだけ出す
                if (
                    isControl
                    && !DaifugoRules.CausesRevolution(play, _settings)
                    && !DaifugoRules.CausesUprising(play, _settings, _title)
                )
                {
                    best = Math.Min(best, AddPlay(SolveWinOutPlayCount(restMask, hasLastPlay)));
                }

                if (!hasLastPlay && !IsForbiddenFinishPlay(play))
                {
                    best = Math.Min(
                        best,
                        AddPlay(SolveWinOutPlayCount(restMask, hasLastPlay: true))
                    );
                }
            }

            _winOutPlayCounts[(mask, hasLastPlay)] = best;
            return best;
        }

        private static int AddPlay(int playCount)
        {
            return playCount == CannotWinOut ? CannotWinOut : playCount + 1;
        }

        private bool IsForbiddenFinishPlay(CardPlay play)
        {
            return DaifugoRules.IsForbiddenFinishPlay(
                play,
                new DaifugoPlayContext(_settings, isStrengthReversed: _isRevolution)
            );
        }

        // 数字ごとにまとめ、ジョーカーは 1 枚ずつ出すとした分け方
        private DaifugoHandEvaluation SolveSimply(IReadOnlyList<Card> cards)
        {
            DaifugoHandEvaluation evaluation = DaifugoHandEvaluation.Empty;
            IEnumerable<List<Card>> groups = cards
                .Where(card => !card.IsJoker)
                .GroupBy(card => card.Rank)
                .Select(group => group.ToList())
                .Concat(cards.Where(card => card.IsJoker).Select(card => new List<Card> { card }));
            foreach (List<Card> group in groups)
            {
                CardPlay play = PlayAnalyzer
                    .Analyze(group)
                    .First(analyzed => analyzed.Type == PlayType.Group);
                double playCost = GetPlayCost(play, out bool isControl);
                evaluation = evaluation.Add(play, playCost, isControl);
            }

            return evaluation;
        }

        // 一番弱いカードを含む、場が空の時に出せる手と、使うカードのビットを列挙する
        private IEnumerable<(CardPlay play, ulong usedMask)> EnumeratePlaysWithLowestCard(
            ulong mask
        )
        {
            int lowestIndex = LowestIndex(mask);
            Card lowest = _hand[lowestIndex];
            List<int> jokerIndices = GetIndices(mask, card => card.IsJoker);

            if (lowest.IsJoker)
            {
                // ジョーカーだけが残っている。何枚かまとめて出す
                for (int jokerCount = 1; jokerCount <= jokerIndices.Count; jokerCount++)
                {
                    ulong usedMask = ToMask(jokerIndices.Take(jokerCount));
                    yield return (
                        CreatePlay(usedMask, PlayType.Group, Card.JokerStrength),
                        usedMask
                    );
                }

                yield break;
            }

            // 同じ数字の組（ジョーカーで補ってもよい）
            // 同じカードが複数ある場合は区別せず、カードごとに先頭から何枚使うかで列挙する（同じ組み合わせを何度も試さないように）
            // 一番弱いカードは、同じカードのまとまりの先頭にあるので、そのまとまりを 1 枚以上使う組み合わせだけを試す
            List<List<int>> sameCardIndexGroups = GetIndices(
                    mask,
                    card => !card.IsJoker && card.Rank == lowest.Rank
                )
                .GroupBy(index => _hand[index])
                .Select(group => group.ToList())
                .ToList();
            foreach (
                ulong groupMask in EnumerateSameCardMasks(
                    sameCardIndexGroups,
                    sameCardIndexGroups.Count - 1,
                    0
                )
            )
            {
                if ((groupMask & Bit(lowestIndex)) == 0)
                {
                    continue;
                }

                for (int jokerCount = 0; jokerCount <= jokerIndices.Count; jokerCount++)
                {
                    ulong usedMask = groupMask | ToMask(jokerIndices.Take(jokerCount));
                    yield return (CreatePlay(usedMask, PlayType.Group, (int)lowest.Rank), usedMask);
                }
            }

            // 一番弱いカードから始まるエンペラー（抜けている数字はジョーカーで補う）
            if (_settings.IsEmperorEnabled && !_settings.IsParityFieldEnabled)
            {
                foreach (
                    ulong emperorMask in EnumerateEmperorMasks(
                        mask,
                        (int)lowest.Rank + 1,
                        Bit(lowestIndex),
                        new List<CardSuit> { lowest.Suit },
                        jokerIndices,
                        usedJokerCount: 0
                    )
                )
                {
                    yield return (
                        CreatePlay(emperorMask, PlayType.Emperor, (int)lowest.Rank),
                        emperorMask
                    );
                }
            }

            if (!_settings.IsStairsEnabled || _settings.IsParityFieldEnabled)
            {
                yield break;
            }

            // 一番弱いカードから始まる階段（抜けている数字はジョーカーで補う）
            ulong stairsMask = Bit(lowestIndex);
            int usedJokerCount = 0;
            int length = 1;
            for (int rankValue = (int)lowest.Rank + 1; rankValue <= (int)CardRank.Two; rankValue++)
            {
                var card = new Card(lowest.Suit, (CardRank)rankValue);
                int index = FindIndex(mask, handCard => handCard == card, isInMask: true);
                if (index >= 0)
                {
                    stairsMask |= Bit(index);
                }
                else if (usedJokerCount < jokerIndices.Count)
                {
                    stairsMask |= Bit(jokerIndices[usedJokerCount]);
                    usedJokerCount++;
                }
                else
                {
                    break;
                }

                length++;
                if (length >= PlayAnalyzer.MinStairsCount)
                {
                    yield return (
                        CreatePlay(stairsMask, PlayType.Stairs, (int)lowest.Rank),
                        stairsMask
                    );
                }
            }
        }

        // エンペラーの残りの数字（rankValue 以降）に、スートが重ならないカードかジョーカーを 1 枚ずつ割り当てたビットを列挙する
        // usedMask: ここまでに使ったカード、usedSuits: ここまでに使ったスート（ジョーカーを除く）
        private IEnumerable<ulong> EnumerateEmperorMasks(
            ulong mask,
            int rankValue,
            ulong usedMask,
            List<CardSuit> usedSuits,
            List<int> jokerIndices,
            int usedJokerCount
        )
        {
            int usedCount = usedSuits.Count + usedJokerCount;
            if (usedCount == PlayAnalyzer.EmperorCardCount)
            {
                yield return usedMask;
                yield break;
            }

            if (rankValue > (int)CardRank.Two)
            {
                yield break;
            }

            foreach (
                int index in GetIndices(
                    mask,
                    card =>
                        !card.IsJoker
                        && (int)card.Rank == rankValue
                        && !usedSuits.Contains(card.Suit)
                )
            )
            {
                usedSuits.Add(_hand[index].Suit);
                foreach (
                    ulong result in EnumerateEmperorMasks(
                        mask,
                        rankValue + 1,
                        usedMask | Bit(index),
                        usedSuits,
                        jokerIndices,
                        usedJokerCount
                    )
                )
                {
                    yield return result;
                }

                usedSuits.RemoveAt(usedSuits.Count - 1);
            }

            if (usedJokerCount < jokerIndices.Count)
            {
                foreach (
                    ulong result in EnumerateEmperorMasks(
                        mask,
                        rankValue + 1,
                        usedMask | Bit(jokerIndices[usedJokerCount]),
                        usedSuits,
                        jokerIndices,
                        usedJokerCount + 1
                    )
                )
                {
                    yield return result;
                }
            }
        }

        private CardPlay CreatePlay(ulong usedMask, PlayType type, int strength)
        {
            return PlayAnalyzer
                .Analyze(GetCards(usedMask))
                .First(play => play.Type == type && play.Strength == strength);
        }

        private List<Card> GetCards(ulong mask)
        {
            return GetIndices(mask, card => true).Select(index => _hand[index]).ToList();
        }

        private List<int> GetIndices(ulong mask, Func<Card, bool> predicate)
        {
            return Enumerable
                .Range(0, _hand.Count)
                .Where(index => (mask & Bit(index)) != 0 && predicate(_hand[index]))
                .ToList();
        }

        // predicate に合うカードの位置のうち、mask に含まれる（isInMask が false なら含まれない）最初のもの（なければ -1）
        private int FindIndex(ulong mask, Func<Card, bool> predicate, bool isInMask)
        {
            for (int index = 0; index < _hand.Count; index++)
            {
                if (((mask & Bit(index)) != 0) == isInMask && predicate(_hand[index]))
                {
                    return index;
                }
            }

            return -1;
        }

        // 同じカードの位置のまとまりごとに、先頭から 0 枚〜全部を使う組み合わせのビットを返す
        // （groupIndex 以前のまとまりを決める。groupIndex が小さいまとまりほど早く切り替わる）
        private static IEnumerable<ulong> EnumerateSameCardMasks(
            List<List<int>> indexGroups,
            int groupIndex,
            ulong usedMask
        )
        {
            if (groupIndex < 0)
            {
                yield return usedMask;
                yield break;
            }

            ulong mask = usedMask;
            List<int> indices = indexGroups[groupIndex];
            for (int count = 0; count <= indices.Count; count++)
            {
                if (count > 0)
                {
                    mask |= Bit(indices[count - 1]);
                }

                foreach (ulong result in EnumerateSameCardMasks(indexGroups, groupIndex - 1, mask))
                {
                    yield return result;
                }
            }
        }

        private static ulong ToMask(IEnumerable<int> indices)
        {
            return indices.Aggregate(0UL, (mask, index) => mask | Bit(index));
        }

        private static int LowestIndex(ulong mask)
        {
            int index = 0;
            while ((mask & Bit(index)) == 0)
            {
                index++;
            }

            return index;
        }

        private static ulong Bit(int index)
        {
            return 1UL << index;
        }
    }
}
