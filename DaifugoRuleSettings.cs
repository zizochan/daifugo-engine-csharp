using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace Zizo.Daifugo
{
    // ゲームのルール設定（人数・山札・配る枚数・階段の有無・特殊ルールの有無・最初の手番の決め方など）
    // DaifugoGame.StartFirstGame() / StartNextGame() に渡す。作った後は変更できない
    // Default / Basic から With() で一部だけ変えて作る
    // ルールの判定だけを持ち、表示用の文章（ルール名など）は持たない（利用側で作る）
    // ルールの有無は With() に名前付き引数で渡して変える（例: Default.With(isRevolutionEnabled: false)）
    // ルールが増えると With() の引数も増えるため、引数は順番ではなく名前で指定する
    public sealed class DaifugoRuleSettings : IEquatable<DaifugoRuleSettings>
    {
        public const int DefaultPlayerCount = 4;
        public const int MinPlayerCount = 2;

        // カード交換で渡す枚数の既定値（大富豪 ⇔ 大貧民、富豪 ⇔ 貧民）
        public const int DefaultDaifugoExchangeCardCount = 2;
        public const int DefaultFugoExchangeCardCount = 1;

        // カード交換で渡す枚数の最小値（0 枚 = その身分どうしは交換しない）
        public const int MinExchangeCardCount = 0;

        // 1 人に配る枚数の既定値（0 = 山札を全て配る）
        public const int DealAllCards = 0;

        // 配った時の手札の枚数の上限（CPU が手札の分け方を探せるのは 64 枚まで。交換・7 渡しで増える分の余裕を残す。
        // 超えても CPU は動くが、手札の見積もりが簡易になる）
        public const int MaxInitialHandCardCount = 56;

        // GetHashCode() で使う値
        private const int HashSeed = 17;
        private const int HashMultiplier = 31;

        // 既定の設定（4 人、ジョーカー 1 枚、階段・特殊ルールあり（片縛り・階段革命・6 戻しと、ローカルルール（5 スキップ・7 渡し・9 リバース・10 捨て・Q ボンバー・数字縛り・下剋上・
        // 砂嵐・救急車・天変地異・エンペラー）はなし）、
        // パスしたら場が流れるまで出せない、
        // 1 ゲーム目は♦3 を持っているプレイヤーから、2 ゲーム目以降は大貧民から。
        // 特殊カードの数字は、8 切りは 8・砂嵐は 3・救急車は 9・天変地異は 3〜10・スペ 3 返しは♠3 など、ルール名どおり）
        public static readonly DaifugoRuleSettings Default = new DaifugoRuleSettings(
            DefaultPlayerCount,
            Deck.Create(),
            possibleCards: null,
            handCardCount: DealAllCards,
            isEightCutEnabled: true,
            isRevolutionEnabled: true,
            isSuitLockEnabled: true,
            isElevenBackEnabled: true,
            isStairsEnabled: true,
            isSpadeThreeReturnEnabled: true,
            isDaifugoFallEnabled: true,
            isForbiddenFinishEnabled: true,
            isPartialSuitLockEnabled: false,
            isPassLockoutEnabled: true,
            firstGameStart: DaifugoFirstGameStart.StartCardHolder,
            startCard: new Card(CardSuit.Diamond, CardRank.Three),
            nextGameStart: DaifugoNextGameStart.Daihinmin,
            isFiveSkipEnabled: false,
            isSevenPassEnabled: false,
            isNineReverseEnabled: false,
            isTenDiscardEnabled: false,
            isQueenBomberEnabled: false,
            isNumberLockEnabled: false,
            isGekokujoEnabled: false,
            isStairsRevolutionEnabled: false,
            isSixReturnEnabled: false,
            isSandstormEnabled: false,
            isAmbulanceEnabled: false,
            isCataclysmEnabled: false,
            isEmperorEnabled: false,
            daifugoExchangeCardCount: DefaultDaifugoExchangeCardCount,
            fugoExchangeCardCount: DefaultFugoExchangeCardCount,
            eightCutRanks: new[] { CardRank.Eight },
            elevenBackRanks: new[] { CardRank.Jack },
            sixReturnRanks: new[] { CardRank.Six },
            fiveSkipRanks: new[] { CardRank.Five },
            sevenPassRanks: new[] { CardRank.Seven },
            nineReverseRanks: new[] { CardRank.Nine },
            tenDiscardRanks: new[] { CardRank.Ten },
            queenBomberRanks: new[] { CardRank.Queen },
            sandstormRanks: new[] { CardRank.Three },
            ambulanceRanks: new[] { CardRank.Nine },
            cataclysmRanks: Card.NumberRanks.Where(rank => rank <= CardRank.Ten),
            spadeThreeReturnCards: new[] { new Card(CardSuit.Spade, CardRank.Three) }
        );

        // 基本ルールだけの設定（4 人、ジョーカー 1 枚、階段あり、特殊ルール全てなし、パスしても次の手番で出せる）
        // 最初の手番の決め方は Default と同じ
        public static readonly DaifugoRuleSettings Basic = Default.With(
            isPassLockoutEnabled: false,
            isEightCutEnabled: false,
            isRevolutionEnabled: false,
            isSuitLockEnabled: false,
            isElevenBackEnabled: false,
            isSpadeThreeReturnEnabled: false,
            isDaifugoFallEnabled: false,
            isForbiddenFinishEnabled: false
        );

        // 特殊カードの効果が起きる数字（ルールごと。並びは弱い順、重複なし）
        // 外から書き換えられないように、読み取り専用で持つ（Default などは全体で共有するため）
        private readonly ReadOnlyCollection<CardRank> _eightCutRanks;
        private readonly ReadOnlyCollection<CardRank> _elevenBackRanks;
        private readonly ReadOnlyCollection<CardRank> _sixReturnRanks;
        private readonly ReadOnlyCollection<CardRank> _fiveSkipRanks;
        private readonly ReadOnlyCollection<CardRank> _sevenPassRanks;
        private readonly ReadOnlyCollection<CardRank> _nineReverseRanks;
        private readonly ReadOnlyCollection<CardRank> _tenDiscardRanks;
        private readonly ReadOnlyCollection<CardRank> _queenBomberRanks;
        private readonly ReadOnlyCollection<CardRank> _sandstormRanks;
        private readonly ReadOnlyCollection<CardRank> _ambulanceRanks;
        private readonly ReadOnlyCollection<CardRank> _cataclysmRanks;

        // スペ 3 返しで、ジョーカー 1 枚に勝てるカード（弱い順、重複なし）
        private readonly ReadOnlyCollection<Card> _spadeThreeReturnCards;

        // 山札と、あり得るカード（PossibleCards と同じ場合は null）。並びは渡された順のまま持つ（配る前にシャッフルする）
        // これも外から書き換えられないように、読み取り専用で持つ
        private readonly ReadOnlyCollection<Card> _deckCards;
        private readonly ReadOnlyCollection<Card> _possibleCards;

        public int PlayerCount { get; }

        // 山札（このゲームで配るカード全て。同じカードが何枚あってもよい）。既定は Deck.Create()（52 枚＋ジョーカー 1 枚）
        // 利用側で自由に作って With(deck: ...) で渡す（DeckExtensions の Repeat / AddCards / RemoveCards / RemoveRandom や LINQ で作れる）
        public IReadOnlyList<Card> DeckCards => _deckCards;

        // あり得るカード（プレイヤーから見て、山札に入っている可能性のあるカード全て）。省略した場合は DeckCards と同じ
        // 山札から伏せて抜いたカードがある場合に、抜く前のカードを渡す。CPU はこれを元に、他のプレイヤーの手札を推測する
        // DeckCards を全て含んでいる必要がある。DaifugoPlayerView.Settings では DeckCards もこれと同じになる（抜いたカードは見えない）
        public IReadOnlyList<Card> PossibleCards => _possibleCards ?? _deckCards;

        // 1 人に配る枚数（DealAllCards（0）なら、山札を全て配る。割り切れない分は配り始めに近いプレイヤーが多く持つ）
        // 配らなかったカードは、そのゲームでは使わない（誰にも見えない）
        public int HandCardCount { get; }

        // 配るのに必要な山札の枚数（全員に 1 枚以上。HandCardCount が決まっている場合は、人数 × その枚数）
        // 山札はこの枚数以上にする必要がある。山札から伏せて抜ける枚数は DeckCards.Count - これ まで
        public int RequiredDeckCardCount => GetRequiredDeckCardCount(PlayerCount, HandCardCount);

        // あり得るカードの中で、一番強い数字・一番弱い数字（革命などで強さが逆でない時。数字のカードがなければ CardRank.None）
        // 禁止上がりの「一番強い数字」に使う
        public CardRank StrongestRank { get; }

        public CardRank WeakestRank { get; }

        // 階段（同じスートで連続する 3 枚以上）を出せるか
        public bool IsStairsEnabled { get; }

        // 8 切り: 8 を含む手を出すと場が流れ、出したプレイヤーから再開する（数字は EightCutRanks で変えられる）
        public bool IsEightCutEnabled { get; }

        // 革命: 同じ数字を 4 枚以上出すと、そのゲームの間カードの強さが逆になる（もう一度起こすと元に戻る）
        public bool IsRevolutionEnabled { get; }

        // 縛り: 場に続けて同じスートの手が出ると、場が流れるまでそのスートの手しか出せない
        public bool IsSuitLockEnabled { get; }

        // 片縛り（縛りが有効な時だけ使う）: 2 枚以上の手で、スートの一部だけが同じでも、同じスートで縛る
        // 縛られたスートを含んでいれば、残りのカードのスートは何でもよい（例: ♠♥ に ♠♦ を出すと♠縛り。次は♠を含む 2 枚）
        // なしの場合は、スートの組み合わせが全て同じ時だけ縛りになる（全縛り）
        public bool IsPartialSuitLockEnabled { get; }

        // パスしたら、場が流れるまで出せない（手番が回ってこない）。なしの場合は、パスしても次の手番で出せる
        public bool IsPassLockoutEnabled { get; }

        // 5 スキップ: 5 を含む手を出すと、出した 5 の枚数だけ、次のプレイヤーから順に飛ばす（飛ばされたプレイヤーはパスした扱い）（既定はなし。数字は FiveSkipRanks）
        public bool IsFiveSkipEnabled { get; }

        // 7 渡し: 7 を含む手を出すと、出した 7 の枚数だけ、手札から選んだカードを次のプレイヤーに渡す（既定はなし。数字は SevenPassRanks）
        public bool IsSevenPassEnabled { get; }

        // 9 リバース: 9 を含む手を出すと、場が流れるまで手番の回る向きが逆になる（逆の時に出すと元に戻る）（既定はなし。数字は NineReverseRanks）
        public bool IsNineReverseEnabled { get; }

        // 10 捨て: 10 を含む手を出すと、出した 10 の枚数だけ、手札から選んだカードを捨てる（既定はなし。数字は TenDiscardRanks）
        public bool IsTenDiscardEnabled { get; }

        // Q ボンバー: Q を含む手を出すと、出した Q の枚数だけ数字を指定し、全員がその数字のカードを全て捨てる（既定はなし。数字は QueenBomberRanks）
        public bool IsQueenBomberEnabled { get; }

        // 数字縛り: 場の手より 1 つだけ強い数字の手（同じ枚数）が続けて出ると、場が流れるまで、さらに 1 つ強い数字の手しか出せない（既定はなし）
        public bool IsNumberLockEnabled { get; }

        // 下剋上: 2 ゲーム目以降、前のゲームの大貧民が最初に上がると、その場でゲームが終わり、全員の順位が前のゲームと逆になる（既定はなし）
        public bool IsGekokujoEnabled { get; }

        // 階段革命（革命が有効な時だけ使う）: 4 枚以上の階段を出しても革命になる（既定はなし）
        public bool IsStairsRevolutionEnabled { get; }

        // 6 戻し: 11 バック中に 6 を含む手を出すと、11 バックが終わる（既定はなし。数字は SixReturnRanks）
        public bool IsSixReturnEnabled { get; }

        // 砂嵐: 3 を 3 枚出すと場が流れ、出したプレイヤーから再開する。場の 3 枚出しには、強さに関係なく出せる（既定はなし。数字は SandstormRanks）
        public bool IsSandstormEnabled { get; }

        // 救急車: 9 を 2 枚出すと場が流れ、出したプレイヤーから再開する（既定はなし。数字は AmbulanceRanks）
        public bool IsAmbulanceEnabled { get; }

        // 天変地異: 2 ゲーム目以降、配った時に大貧民の手札が 10 以下の数字だけ（ジョーカーなし。数字は CataclysmRanks）なら、
        // カード交換の代わりに大貧民と大富豪の手札を全て入れ替える（富豪と貧民の交換もしない）（既定はなし）
        public bool IsCataclysmEnabled { get; }

        // エンペラー: スートが全て違う、数字が連続する 4 枚（例: ♣6 ♥7 ♦8 ♠9）を出せる。エンペラーにはエンペラーでだけ返せる（既定はなし）
        public bool IsEmperorEnabled { get; }

        // 特殊カードの効果が起きる数字（ルールの有無とは別に持つ。ルールが有効な時だけ使う）
        // 1 つの数字に複数の効果を割り当ててもよく、その場合は全て起きる（組み合わせの整合は利用側の責任）
        // 空にしてもよい（その効果は起きない）。それぞれ、手にその数字を含むと起きる（ジョーカーで補った数字も含む）

        // 8 切りが起きる数字（既定は 8）。例えば 4 だけにすると 4 切りになる。禁止上がりの「8 切りの 8」もこの数字になる
        public IReadOnlyList<CardRank> EightCutRanks => _eightCutRanks;

        // 11 バックが起きる数字（既定は J）。複数の数字にしてもよい（例: 4・7・J のどれでもバック）
        public IReadOnlyList<CardRank> ElevenBackRanks => _elevenBackRanks;

        // 6 戻しが起きる数字（既定は 6）
        public IReadOnlyList<CardRank> SixReturnRanks => _sixReturnRanks;

        // 5 スキップが起きる数字（既定は 5）。飛ばす人数は、手の中のこの数字のカードの枚数（GetRankCount）
        public IReadOnlyList<CardRank> FiveSkipRanks => _fiveSkipRanks;

        // 7 渡しが起きる数字（既定は 7）。渡す枚数は、手の中のこの数字のカードの枚数
        public IReadOnlyList<CardRank> SevenPassRanks => _sevenPassRanks;

        // 9 リバースが起きる数字（既定は 9）
        public IReadOnlyList<CardRank> NineReverseRanks => _nineReverseRanks;

        // 10 捨てが起きる数字（既定は 10）。捨てる枚数は、手の中のこの数字のカードの枚数
        public IReadOnlyList<CardRank> TenDiscardRanks => _tenDiscardRanks;

        // Q ボンバーが起きる数字（既定は Q）。指定する数字の個数は、手の中のこの数字のカードの枚数
        public IReadOnlyList<CardRank> QueenBomberRanks => _queenBomberRanks;

        // 砂嵐が起きる数字（既定は 3）。この数字の 3 枚出しで砂嵐になる（ジョーカーで補ってもよい）
        public IReadOnlyList<CardRank> SandstormRanks => _sandstormRanks;

        // 救急車が起きる数字（既定は 9）。この数字の 2 枚出しで救急車になる（ジョーカーで補ってもよい）
        public IReadOnlyList<CardRank> AmbulanceRanks => _ambulanceRanks;

        // 天変地異が起きる数字（既定は 3〜10）。配った時の大貧民の手札が、この数字のカードだけ（ジョーカーなし）なら天変地異になる
        public IReadOnlyList<CardRank> CataclysmRanks => _cataclysmRanks;

        // スペ 3 返しで、場のジョーカー 1 枚の上に出せるカード（既定は♠3。ジョーカーは指定できない）
        // 禁止上がりの「スペ 3 返しの♠3」もこのカードになる
        public IReadOnlyList<Card> SpadeThreeReturnCards => _spadeThreeReturnCards;

        // カード交換で、大富豪と大貧民が渡し合う枚数（0 なら交換しない。既定は 2 枚）
        // 大貧民の手札がこれより少ない場合は、手札の枚数だけ渡し合う（富豪と貧民も同じ）
        public int DaifugoExchangeCardCount { get; }

        // カード交換で、富豪と貧民が渡し合う枚数（4 人以上の場合だけ。0 なら交換しない。既定は 1 枚）
        public int FugoExchangeCardCount { get; }

        // 1 ゲーム目の最初の手番の決め方
        public DaifugoFirstGameStart FirstGameStart { get; }

        // 最初の手番を決めるカード（FirstGameStart が StartCardHolder の時に使う。既定は♦3）
        // このカードを持っているプレイヤーから始める。誰も持っていない場合は、一番弱いカードを持っているプレイヤーから
        public Card StartCard { get; }

        // 2 ゲーム目以降の最初の手番の決め方
        public DaifugoNextGameStart NextGameStart { get; }

        // 11 バック: J を含む手を出すと、場が流れるまでカードの強さが逆になる（数字は ElevenBackRanks で変えられる。11 バック中に出しても変わらない）
        public bool IsElevenBackEnabled { get; }

        // スペ 3 返し: 場がジョーカー 1 枚の時に♠3 を 1 枚出せて、場が流れ、出したプレイヤーから再開する（カードは SpadeThreeReturnCards）
        public bool IsSpadeThreeReturnEnabled { get; }

        // 都落ち: 2 ゲーム目以降、前のゲームの大富豪以外が最初に上がると、大富豪はその場で抜けて最下位（大貧民）になる
        public bool IsDaifugoFallEnabled { get; }

        // 禁止上がり: 特殊なカード（ジョーカー・2（強さが逆の時は 3）・8 切りの数字（EightCutRanks））を含む手か、スペ 3 返し（SpadeThreeReturnCards）で上がると反則上がりになり、
        // 上がりと認められず最下位側の順位になる
        public bool IsForbiddenFinishEnabled { get; }

        private DaifugoRuleSettings(
            int playerCount,
            IEnumerable<Card> deckCards,
            IEnumerable<Card> possibleCards,
            int handCardCount,
            bool isEightCutEnabled,
            bool isRevolutionEnabled,
            bool isSuitLockEnabled,
            bool isElevenBackEnabled,
            bool isStairsEnabled,
            bool isSpadeThreeReturnEnabled,
            bool isDaifugoFallEnabled,
            bool isForbiddenFinishEnabled,
            bool isPartialSuitLockEnabled,
            bool isPassLockoutEnabled,
            DaifugoFirstGameStart firstGameStart,
            Card startCard,
            DaifugoNextGameStart nextGameStart,
            bool isFiveSkipEnabled,
            bool isSevenPassEnabled,
            bool isNineReverseEnabled,
            bool isTenDiscardEnabled,
            bool isQueenBomberEnabled,
            bool isNumberLockEnabled,
            bool isGekokujoEnabled,
            bool isStairsRevolutionEnabled,
            bool isSixReturnEnabled,
            bool isSandstormEnabled,
            bool isAmbulanceEnabled,
            bool isCataclysmEnabled,
            bool isEmperorEnabled,
            int daifugoExchangeCardCount,
            int fugoExchangeCardCount,
            IEnumerable<CardRank> eightCutRanks,
            IEnumerable<CardRank> elevenBackRanks,
            IEnumerable<CardRank> sixReturnRanks,
            IEnumerable<CardRank> fiveSkipRanks,
            IEnumerable<CardRank> sevenPassRanks,
            IEnumerable<CardRank> nineReverseRanks,
            IEnumerable<CardRank> tenDiscardRanks,
            IEnumerable<CardRank> queenBomberRanks,
            IEnumerable<CardRank> sandstormRanks,
            IEnumerable<CardRank> ambulanceRanks,
            IEnumerable<CardRank> cataclysmRanks,
            IEnumerable<Card> spadeThreeReturnCards
        )
        {
            if (playerCount < MinPlayerCount)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(playerCount),
                    playerCount,
                    "Too few players"
                );
            }

            List<Card> deck =
                deckCards?.ToList() ?? throw new ArgumentNullException(nameof(deckCards));
            List<Card> possible = possibleCards?.ToList();
            if (possible != null && !ContainsAllCards(possible, deck))
            {
                throw new ArgumentException(
                    "Possible cards must contain all cards in the deck",
                    nameof(possibleCards)
                );
            }

            if (handCardCount < DealAllCards)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(handCardCount),
                    handCardCount,
                    "Must be 0 or greater"
                );
            }

            // 全員に 1 枚以上（配る枚数を決めた場合はその枚数）配れる人数まで
            if (GetRequiredDeckCardCount(playerCount, handCardCount) > deck.Count)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(playerCount),
                    playerCount,
                    "Not enough cards in the deck for the players"
                );
            }

            int initialHandCardCount =
                handCardCount == DealAllCards
                    ? (deck.Count + playerCount - 1) / playerCount
                    : handCardCount;
            if (initialHandCardCount > MaxInitialHandCardCount)
            {
                throw new ArgumentException(
                    $"Too many cards in a hand (max {MaxInitialHandCardCount}): {initialHandCardCount}",
                    nameof(deckCards)
                );
            }

            // 交換で渡す枚数は 0 以上（手札より多い場合は、交換する時に手札の枚数までになる）
            ValidateExchangeCardCount(daifugoExchangeCardCount, nameof(daifugoExchangeCardCount));
            ValidateExchangeCardCount(fugoExchangeCardCount, nameof(fugoExchangeCardCount));

            PlayerCount = playerCount;
            _deckCards = deck.AsReadOnly();
            _possibleCards =
                possible == null || SameCards(possible, deck) ? null : possible.AsReadOnly();
            HandCardCount = handCardCount;
            List<CardRank> ranks = PossibleCards
                .Where(card => !card.IsJoker)
                .Select(card => card.Rank)
                .ToList();
            StrongestRank = ranks.Count > 0 ? ranks.Max() : CardRank.None;
            WeakestRank = ranks.Count > 0 ? ranks.Min() : CardRank.None;
            IsEightCutEnabled = isEightCutEnabled;
            IsRevolutionEnabled = isRevolutionEnabled;
            IsSuitLockEnabled = isSuitLockEnabled;
            IsElevenBackEnabled = isElevenBackEnabled;
            IsStairsEnabled = isStairsEnabled;
            IsSpadeThreeReturnEnabled = isSpadeThreeReturnEnabled;
            IsDaifugoFallEnabled = isDaifugoFallEnabled;
            IsForbiddenFinishEnabled = isForbiddenFinishEnabled;
            IsPartialSuitLockEnabled = isPartialSuitLockEnabled;
            IsPassLockoutEnabled = isPassLockoutEnabled;
            FirstGameStart = firstGameStart;
            StartCard = startCard;
            NextGameStart = nextGameStart;
            IsFiveSkipEnabled = isFiveSkipEnabled;
            IsSevenPassEnabled = isSevenPassEnabled;
            IsNineReverseEnabled = isNineReverseEnabled;
            IsTenDiscardEnabled = isTenDiscardEnabled;
            IsQueenBomberEnabled = isQueenBomberEnabled;
            IsNumberLockEnabled = isNumberLockEnabled;
            IsGekokujoEnabled = isGekokujoEnabled;
            IsStairsRevolutionEnabled = isStairsRevolutionEnabled;
            IsSixReturnEnabled = isSixReturnEnabled;
            IsSandstormEnabled = isSandstormEnabled;
            IsAmbulanceEnabled = isAmbulanceEnabled;
            IsCataclysmEnabled = isCataclysmEnabled;
            IsEmperorEnabled = isEmperorEnabled;
            DaifugoExchangeCardCount = daifugoExchangeCardCount;
            FugoExchangeCardCount = fugoExchangeCardCount;
            _eightCutRanks = NormalizeRanks(eightCutRanks, nameof(eightCutRanks));
            _elevenBackRanks = NormalizeRanks(elevenBackRanks, nameof(elevenBackRanks));
            _sixReturnRanks = NormalizeRanks(sixReturnRanks, nameof(sixReturnRanks));
            _fiveSkipRanks = NormalizeRanks(fiveSkipRanks, nameof(fiveSkipRanks));
            _sevenPassRanks = NormalizeRanks(sevenPassRanks, nameof(sevenPassRanks));
            _nineReverseRanks = NormalizeRanks(nineReverseRanks, nameof(nineReverseRanks));
            _tenDiscardRanks = NormalizeRanks(tenDiscardRanks, nameof(tenDiscardRanks));
            _queenBomberRanks = NormalizeRanks(queenBomberRanks, nameof(queenBomberRanks));
            _sandstormRanks = NormalizeRanks(sandstormRanks, nameof(sandstormRanks));
            _ambulanceRanks = NormalizeRanks(ambulanceRanks, nameof(ambulanceRanks));
            _cataclysmRanks = NormalizeRanks(cataclysmRanks, nameof(cataclysmRanks));
            _spadeThreeReturnCards = NormalizeNumberCards(
                spadeThreeReturnCards,
                nameof(spadeThreeReturnCards)
            );
        }

        private static int GetRequiredDeckCardCount(int playerCount, int handCardCount)
        {
            return handCardCount == DealAllCards ? playerCount : playerCount * handCardCount;
        }

        // 数字の並びを、弱い順・重複なしにする（3〜2 の数字だけ。CardRank.None などは ArgumentException）
        private static ReadOnlyCollection<CardRank> NormalizeRanks(
            IEnumerable<CardRank> ranks,
            string paramName
        )
        {
            if (ranks == null)
            {
                throw new ArgumentNullException(paramName);
            }

            CardRank[] normalized = ranks.Distinct().OrderBy(rank => rank).ToArray();
            if (normalized.Any(rank => !Card.IsNumberRank(rank)))
            {
                throw new ArgumentException("Ranks must be number ranks (3 to 2)", paramName);
            }

            return Array.AsReadOnly(normalized);
        }

        // カードの並びを、弱い順・重複なしにする（数字のカードだけ。ジョーカーは ArgumentException）
        private static ReadOnlyCollection<Card> NormalizeNumberCards(
            IEnumerable<Card> cards,
            string paramName
        )
        {
            if (cards == null)
            {
                throw new ArgumentNullException(paramName);
            }

            List<Card> normalized = cards.Distinct().ToList();
            if (normalized.Any(card => card.IsJoker))
            {
                throw new ArgumentException("Cards must not contain jokers", paramName);
            }

            normalized.Sort(Card.CompareByStrength);
            return normalized.AsReadOnly();
        }

        // container が cards を全て含んでいるか（同じカードは枚数も数える）
        private static bool ContainsAllCards(IEnumerable<Card> container, IEnumerable<Card> cards)
        {
            List<Card> remaining = container.ToList();
            return cards.All(card => remaining.Remove(card));
        }

        // 並び順を除いて同じカードか（同じカードは枚数も数える）
        private static bool SameCards(
            IReadOnlyCollection<Card> left,
            IReadOnlyCollection<Card> right
        )
        {
            return left.Count == right.Count && ContainsAllCards(left, right);
        }

        // 並び順によらない文字列（Equals / GetHashCode / ToString 用）
        private static string FormatCards(IEnumerable<Card> cards)
        {
            List<Card> sorted = cards.ToList();
            sorted.Sort(Card.CompareByStrength);
            return CardNotation.Format(sorted);
        }

        // 数字の並びの文字列（Equals / GetHashCode / ToString 用。例: "4 7 J"）
        private static string FormatRanks(IEnumerable<CardRank> ranks)
        {
            return string.Join(" ", ranks.Select(CardNotation.FormatRank));
        }

        // プレイヤーに見せる設定（山札を、あり得るカードと同じにする。伏せて抜いたカードが見えないように）
        internal DaifugoRuleSettings ForViewer()
        {
            return _possibleCards == null ? this : With(deck: _possibleCards);
        }

        private static void ValidateExchangeCardCount(int count, string paramName)
        {
            if (count < MinExchangeCardCount)
            {
                throw new ArgumentOutOfRangeException(
                    paramName,
                    count,
                    $"Must be {MinExchangeCardCount} or greater"
                );
            }
        }

        // 一部だけ変えた設定を作る（省略した項目は今の設定のまま）。引数は名前付きで指定する
        // eightCutRanks などの数字は、ルールの有無（isEightCutEnabled など）とは別に指定する（例: With(eightCutRanks: new[] { CardRank.Four }) で 4 切り）
        // spadeThreeReturnCards（スペ 3 返しのカード）・startCard（最初の手番を決めるカード）も同じ
        // deck: 山札を置き換える。possibleCards を省略した場合、あり得るカードは新しい山札と同じになる
        // possibleCards: あり得るカードを置き換える（山札を全て含むこと）
        public DaifugoRuleSettings With(
            int? playerCount = null,
            bool? isEightCutEnabled = null,
            bool? isRevolutionEnabled = null,
            bool? isSuitLockEnabled = null,
            bool? isElevenBackEnabled = null,
            bool? isStairsEnabled = null,
            bool? isSpadeThreeReturnEnabled = null,
            bool? isDaifugoFallEnabled = null,
            bool? isForbiddenFinishEnabled = null,
            bool? isPartialSuitLockEnabled = null,
            bool? isPassLockoutEnabled = null,
            DaifugoFirstGameStart? firstGameStart = null,
            Card? startCard = null,
            DaifugoNextGameStart? nextGameStart = null,
            bool? isFiveSkipEnabled = null,
            bool? isSevenPassEnabled = null,
            bool? isNineReverseEnabled = null,
            bool? isTenDiscardEnabled = null,
            bool? isQueenBomberEnabled = null,
            bool? isNumberLockEnabled = null,
            bool? isGekokujoEnabled = null,
            bool? isStairsRevolutionEnabled = null,
            bool? isSixReturnEnabled = null,
            bool? isSandstormEnabled = null,
            bool? isAmbulanceEnabled = null,
            bool? isCataclysmEnabled = null,
            bool? isEmperorEnabled = null,
            int? daifugoExchangeCardCount = null,
            int? fugoExchangeCardCount = null,
            IEnumerable<Card> deck = null,
            IEnumerable<Card> possibleCards = null,
            int? handCardCount = null,
            IEnumerable<CardRank> eightCutRanks = null,
            IEnumerable<CardRank> elevenBackRanks = null,
            IEnumerable<CardRank> sixReturnRanks = null,
            IEnumerable<CardRank> fiveSkipRanks = null,
            IEnumerable<CardRank> sevenPassRanks = null,
            IEnumerable<CardRank> nineReverseRanks = null,
            IEnumerable<CardRank> tenDiscardRanks = null,
            IEnumerable<CardRank> queenBomberRanks = null,
            IEnumerable<CardRank> sandstormRanks = null,
            IEnumerable<CardRank> ambulanceRanks = null,
            IEnumerable<CardRank> cataclysmRanks = null,
            IEnumerable<Card> spadeThreeReturnCards = null
        )
        {
            // 山札を変えた場合、あり得るカードは指定がなければ新しい山札と同じ
            return new DaifugoRuleSettings(
                playerCount ?? PlayerCount,
                deck ?? _deckCards,
                possibleCards ?? (deck != null ? null : _possibleCards),
                handCardCount: handCardCount ?? HandCardCount,
                isEightCutEnabled: isEightCutEnabled ?? IsEightCutEnabled,
                isRevolutionEnabled: isRevolutionEnabled ?? IsRevolutionEnabled,
                isSuitLockEnabled: isSuitLockEnabled ?? IsSuitLockEnabled,
                isElevenBackEnabled: isElevenBackEnabled ?? IsElevenBackEnabled,
                isStairsEnabled: isStairsEnabled ?? IsStairsEnabled,
                isSpadeThreeReturnEnabled: isSpadeThreeReturnEnabled ?? IsSpadeThreeReturnEnabled,
                isDaifugoFallEnabled: isDaifugoFallEnabled ?? IsDaifugoFallEnabled,
                isForbiddenFinishEnabled: isForbiddenFinishEnabled ?? IsForbiddenFinishEnabled,
                isPartialSuitLockEnabled: isPartialSuitLockEnabled ?? IsPartialSuitLockEnabled,
                isPassLockoutEnabled: isPassLockoutEnabled ?? IsPassLockoutEnabled,
                firstGameStart: firstGameStart ?? FirstGameStart,
                startCard: startCard ?? StartCard,
                nextGameStart: nextGameStart ?? NextGameStart,
                isFiveSkipEnabled: isFiveSkipEnabled ?? IsFiveSkipEnabled,
                isSevenPassEnabled: isSevenPassEnabled ?? IsSevenPassEnabled,
                isNineReverseEnabled: isNineReverseEnabled ?? IsNineReverseEnabled,
                isTenDiscardEnabled: isTenDiscardEnabled ?? IsTenDiscardEnabled,
                isQueenBomberEnabled: isQueenBomberEnabled ?? IsQueenBomberEnabled,
                isNumberLockEnabled: isNumberLockEnabled ?? IsNumberLockEnabled,
                isGekokujoEnabled: isGekokujoEnabled ?? IsGekokujoEnabled,
                isStairsRevolutionEnabled: isStairsRevolutionEnabled ?? IsStairsRevolutionEnabled,
                isSixReturnEnabled: isSixReturnEnabled ?? IsSixReturnEnabled,
                isSandstormEnabled: isSandstormEnabled ?? IsSandstormEnabled,
                isAmbulanceEnabled: isAmbulanceEnabled ?? IsAmbulanceEnabled,
                isCataclysmEnabled: isCataclysmEnabled ?? IsCataclysmEnabled,
                isEmperorEnabled: isEmperorEnabled ?? IsEmperorEnabled,
                daifugoExchangeCardCount: daifugoExchangeCardCount ?? DaifugoExchangeCardCount,
                fugoExchangeCardCount: fugoExchangeCardCount ?? FugoExchangeCardCount,
                eightCutRanks: eightCutRanks ?? _eightCutRanks,
                elevenBackRanks: elevenBackRanks ?? _elevenBackRanks,
                sixReturnRanks: sixReturnRanks ?? _sixReturnRanks,
                fiveSkipRanks: fiveSkipRanks ?? _fiveSkipRanks,
                sevenPassRanks: sevenPassRanks ?? _sevenPassRanks,
                nineReverseRanks: nineReverseRanks ?? _nineReverseRanks,
                tenDiscardRanks: tenDiscardRanks ?? _tenDiscardRanks,
                queenBomberRanks: queenBomberRanks ?? _queenBomberRanks,
                sandstormRanks: sandstormRanks ?? _sandstormRanks,
                ambulanceRanks: ambulanceRanks ?? _ambulanceRanks,
                cataclysmRanks: cataclysmRanks ?? _cataclysmRanks,
                spadeThreeReturnCards: spadeThreeReturnCards ?? _spadeThreeReturnCards
            );
        }

        // 全ての項目（名前と値）。ToString / Equals / GetHashCode で使う。項目を増やした時はここにも足す
        private (string Name, object Value)[] GetValues()
        {
            return new (string Name, object Value)[]
            {
                (nameof(PlayerCount), PlayerCount),
                (nameof(DeckCards), FormatCards(DeckCards)),
                (nameof(PossibleCards), FormatCards(PossibleCards)),
                (nameof(HandCardCount), HandCardCount),
                (nameof(FirstGameStart), FirstGameStart),
                (nameof(StartCard), StartCard),
                (nameof(NextGameStart), NextGameStart),
                (nameof(DaifugoExchangeCardCount), DaifugoExchangeCardCount),
                (nameof(FugoExchangeCardCount), FugoExchangeCardCount),
                (nameof(IsStairsEnabled), IsStairsEnabled),
                (nameof(IsPassLockoutEnabled), IsPassLockoutEnabled),
                (nameof(IsEightCutEnabled), IsEightCutEnabled),
                (nameof(IsRevolutionEnabled), IsRevolutionEnabled),
                (nameof(IsStairsRevolutionEnabled), IsStairsRevolutionEnabled),
                (nameof(IsSuitLockEnabled), IsSuitLockEnabled),
                (nameof(IsPartialSuitLockEnabled), IsPartialSuitLockEnabled),
                (nameof(IsElevenBackEnabled), IsElevenBackEnabled),
                (nameof(IsSixReturnEnabled), IsSixReturnEnabled),
                (nameof(IsSpadeThreeReturnEnabled), IsSpadeThreeReturnEnabled),
                (nameof(IsDaifugoFallEnabled), IsDaifugoFallEnabled),
                (nameof(IsForbiddenFinishEnabled), IsForbiddenFinishEnabled),
                (nameof(IsFiveSkipEnabled), IsFiveSkipEnabled),
                (nameof(IsSevenPassEnabled), IsSevenPassEnabled),
                (nameof(IsNineReverseEnabled), IsNineReverseEnabled),
                (nameof(IsTenDiscardEnabled), IsTenDiscardEnabled),
                (nameof(IsQueenBomberEnabled), IsQueenBomberEnabled),
                (nameof(IsNumberLockEnabled), IsNumberLockEnabled),
                (nameof(IsGekokujoEnabled), IsGekokujoEnabled),
                (nameof(IsSandstormEnabled), IsSandstormEnabled),
                (nameof(IsAmbulanceEnabled), IsAmbulanceEnabled),
                (nameof(IsCataclysmEnabled), IsCataclysmEnabled),
                (nameof(IsEmperorEnabled), IsEmperorEnabled),
                (nameof(EightCutRanks), FormatRanks(EightCutRanks)),
                (nameof(ElevenBackRanks), FormatRanks(ElevenBackRanks)),
                (nameof(SixReturnRanks), FormatRanks(SixReturnRanks)),
                (nameof(FiveSkipRanks), FormatRanks(FiveSkipRanks)),
                (nameof(SevenPassRanks), FormatRanks(SevenPassRanks)),
                (nameof(NineReverseRanks), FormatRanks(NineReverseRanks)),
                (nameof(TenDiscardRanks), FormatRanks(TenDiscardRanks)),
                (nameof(QueenBomberRanks), FormatRanks(QueenBomberRanks)),
                (nameof(SandstormRanks), FormatRanks(SandstormRanks)),
                (nameof(AmbulanceRanks), FormatRanks(AmbulanceRanks)),
                (nameof(CataclysmRanks), FormatRanks(CataclysmRanks)),
                (nameof(SpadeThreeReturnCards), FormatCards(SpadeThreeReturnCards)),
            };
        }

        // デバッグ用の文字列（項目名=値）。表示用の文章は利用側で作る
        public override string ToString()
        {
            return "DaifugoRuleSettings("
                + string.Join(", ", GetValues().Select(value => $"{value.Name}={value.Value}"))
                + ")";
        }

        // 全ての項目が同じなら等しい（保存した設定と比べる時などに使う）
        public bool Equals(DaifugoRuleSettings other)
        {
            if (ReferenceEquals(this, other))
            {
                return true;
            }

            return other != null
                && GetValues()
                    .Select(value => value.Value)
                    .SequenceEqual(other.GetValues().Select(value => value.Value));
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as DaifugoRuleSettings);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = HashSeed;
                foreach ((string _, object value) in GetValues())
                {
                    hash = hash * HashMultiplier + value.GetHashCode();
                }

                return hash;
            }
        }
    }
}
