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
        public const int DefaultFieldCount = 1;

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

        // 差の数字縛り（StepNumberLock）の差の既定値と範囲（一番離れた 3 と 2 の差まで）
        public const int DefaultStepNumberLockStep = 2;
        public const int MinStepNumberLockStep = 1;
        public const int MaxStepNumberLockStep = (int)CardRank.Two - (int)CardRank.Three;

        // 勝手に革命（RandomRevolutionStepPercent）の確率の上げ幅（%）の範囲
        public const int MinRandomRevolutionStepPercent = 0;
        public const int MaxRandomRevolutionStepPercent = 100;

        // GetHashCode() で使う値
        private const int HashSeed = 17;
        private const int HashMultiplier = 31;

        // 既定の設定（4 人、ジョーカー 2 枚、階段・特殊ルールあり（片縛り・階段革命・6 戻しと、ローカルルール（5 スキップ・7 渡し・9 リバース・10 捨て・Q ボンバー・数字縛り・差の数字縛り・下剋上・
        // 砂嵐・救急車・天変地異・エンペラー・4 止め・10 返し・7 カウンター・10 封じ・6 バリア）はなし）、
        // 手札の枚数を揃えて配る、パスしたら場が流れるまで出せない、
        // 1 ゲーム目は♦3 を持っているプレイヤーから、2 ゲーム目以降は大貧民から。
        // 特殊カードの数字は、8 切りは 8・砂嵐は 3・救急車は 9・天変地異は 3〜10・スペ 3 返しは♠3 など、ルール名どおり）
        public static readonly DaifugoRuleSettings Default = new DaifugoRuleSettings(
            DefaultPlayerCount,
            Deck.Create(),
            possibleCards: null,
            handCardCount: DealAllCards,
            isEvenDealEnabled: true,
            isEightCutEnabled: true,
            isRevolutionEnabled: true,
            isSuitLockEnabled: true,
            isElevenBackEnabled: true,
            isStairsEnabled: true,
            isSpadeThreeReturnEnabled: true,
            isDaifugoFallEnabled: true,
            isForbiddenFinishEnabled: true,
            isPartialSuitLockEnabled: false,
            isColorLockEnabled: false,
            isPassLockoutEnabled: true,
            isForcedPlayEnabled: false,
            fieldCount: DefaultFieldCount,
            isHandRotationEnabled: false,
            isParityFieldEnabled: false,
            randomRevolutionStepPercent: MinRandomRevolutionStepPercent,
            firstGameStart: DaifugoFirstGameStart.StartCardHolder,
            startCard: new Card(CardSuit.Diamond, CardRank.Three),
            nextGameStart: DaifugoNextGameStart.Daihinmin,
            isFiveSkipEnabled: false,
            isSevenPassEnabled: false,
            isNineReturnEnabled: false,
            isNineDemandEnabled: false,
            isPassAroundEnabled: false,
            isNineReverseEnabled: false,
            isTenDiscardEnabled: false,
            isQueenBomberEnabled: false,
            isNumberLockEnabled: false,
            isStepNumberLockEnabled: false,
            isGekokujoEnabled: false,
            isStairsRevolutionEnabled: false,
            isUprisingEnabled: false,
            isSixReturnEnabled: false,
            isSandstormEnabled: false,
            isAmbulanceEnabled: false,
            isCataclysmEnabled: false,
            isEmperorEnabled: false,
            isFourStopEnabled: false,
            isSevenCounterEnabled: false,
            isTenReturnEnabled: false,
            isTenSealEnabled: false,
            isSixBarrierEnabled: false,
            isAceRotationEnabled: false,
            isKingPickupEnabled: false,
            isFourBlastEnabled: false,
            isCardCountRankingEnabled: false,
            isDaifugoLeewayEnabled: false,
            isLuckySevenEnabled: false,
            isAssassinationEnabled: false,
            isQueenUnlockEnabled: false,
            isJokerClaimEnabled: false,
            daifugoExchangeCardCount: DefaultDaifugoExchangeCardCount,
            fugoExchangeCardCount: DefaultFugoExchangeCardCount,
            isExchangeReceiveFirstEnabled: false,
            isReverseExchangeEnabled: false,
            stepNumberLockSteps: new[] { DefaultStepNumberLockStep },
            eightCutRanks: new[] { CardRank.Eight },
            elevenBackRanks: new[] { CardRank.Jack },
            sixReturnRanks: new[] { CardRank.Six },
            fiveSkipRanks: new[] { CardRank.Five },
            sevenPassRanks: new[] { CardRank.Seven },
            nineReturnRanks: new[] { CardRank.Nine },
            nineDemandRanks: new[] { CardRank.Nine },
            passAroundRanks: new[] { CardRank.King },
            nineReverseRanks: new[] { CardRank.Nine },
            tenDiscardRanks: new[] { CardRank.Ten },
            queenBomberRanks: new[] { CardRank.Queen },
            sandstormRanks: new[] { CardRank.Three },
            ambulanceRanks: new[] { CardRank.Nine },
            cataclysmRanks: Card.NumberRanks.Where(rank => rank <= CardRank.Ten),
            fourStopRanks: new[] { CardRank.Four },
            tenSealRanks: new[] { CardRank.Ten },
            sixBarrierRanks: new[] { CardRank.Six },
            aceRotationRanks: new[] { CardRank.Ace },
            kingPickupRanks: new[] { CardRank.King },
            fourBlastRanks: new[] { CardRank.Four },
            luckySevenRanks: new[] { CardRank.Seven },
            queenUnlockRanks: new[] { CardRank.Queen },
            jokerClaimRanks: new[] { CardRank.Four },
            tenReturnRanks: new[] { CardRank.Ten },
            spadeThreeReturnCards: new[] { new Card(CardSuit.Spade, CardRank.Three) },
            sevenCounterCards: new[] { new Card(CardSuit.Diamond, CardRank.Seven) },
            fixedDealCards: Array.Empty<IReadOnlyList<Card>>(),
            unexchangeableCards: Array.Empty<Card>()
        );

        // 基本ルールだけの設定（4 人、ジョーカー 2 枚、階段あり、特殊ルール全てなし、パスしても次の手番で出せる）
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
        private readonly ReadOnlyCollection<CardRank> _nineReturnRanks;
        private readonly ReadOnlyCollection<CardRank> _nineDemandRanks;
        private readonly ReadOnlyCollection<CardRank> _passAroundRanks;
        private readonly ReadOnlyCollection<CardRank> _nineReverseRanks;
        private readonly ReadOnlyCollection<CardRank> _tenDiscardRanks;
        private readonly ReadOnlyCollection<CardRank> _queenBomberRanks;
        private readonly ReadOnlyCollection<CardRank> _sandstormRanks;
        private readonly ReadOnlyCollection<CardRank> _ambulanceRanks;
        private readonly ReadOnlyCollection<CardRank> _cataclysmRanks;
        private readonly ReadOnlyCollection<CardRank> _fourStopRanks;
        private readonly ReadOnlyCollection<CardRank> _tenSealRanks;
        private readonly ReadOnlyCollection<CardRank> _sixBarrierRanks;
        private readonly ReadOnlyCollection<CardRank> _aceRotationRanks;
        private readonly ReadOnlyCollection<CardRank> _kingPickupRanks;
        private readonly ReadOnlyCollection<CardRank> _fourBlastRanks;
        private readonly ReadOnlyCollection<CardRank> _luckySevenRanks;
        private readonly ReadOnlyCollection<CardRank> _queenUnlockRanks;
        private readonly ReadOnlyCollection<CardRank> _jokerClaimRanks;
        private readonly ReadOnlyCollection<CardRank> _tenReturnRanks;

        // WithoutPlayEffects() の結果（作るまでは null。設定は変更できないので、作った後は同じものを使う）
        private DaifugoRuleSettings _withoutPlayEffects;

        // 差の数字縛りの差（小さい順、重複なし）
        private readonly ReadOnlyCollection<int> _stepNumberLockSteps;

        // スペ 3 返しで、ジョーカーだけの手に勝てるカード（弱い順、重複なし）
        private readonly ReadOnlyCollection<Card> _spadeThreeReturnCards;

        // 7 カウンターで出せるカード（弱い順、重複なし）
        private readonly ReadOnlyCollection<Card> _sevenCounterCards;

        // 山札と、あり得るカード（PossibleCards と同じ場合は null）。並びは渡された順のまま持つ（配る前にシャッフルする）
        // これも外から書き換えられないように、読み取り専用で持つ
        private readonly ReadOnlyCollection<Card> _deckCards;
        private readonly ReadOnlyCollection<Card> _possibleCards;

        // プレイヤーごとの必ず配るカードと、カード交換で渡せないカード（弱い順、重複なし）
        private readonly ReadOnlyCollection<IReadOnlyList<Card>> _fixedDealCards;
        private readonly ReadOnlyCollection<Card> _unexchangeableCards;

        public int PlayerCount { get; }

        // 山札（同じカードが何枚あってもよい。IsEvenDealEnabled で配る前に抜くカードも含む）。既定は Deck.Create()（52 枚＋ジョーカー 2 枚）
        // 利用側で自由に作って With(deck: ...) で渡す（DeckExtensions の Repeat / AddCards / RemoveCards / RemoveRandom や LINQ で作れる）
        public IReadOnlyList<Card> DeckCards => _deckCards;

        // あり得るカード（プレイヤーから見て、山札に入っている可能性のあるカード全て）。省略した場合は DeckCards と同じ
        // 山札から伏せて抜いたカードがある場合に、抜く前のカードを渡す。CPU はこれを元に、他のプレイヤーの手札を推測する
        // DeckCards を全て含んでいる必要がある。DaifugoPlayerView.Settings では DeckCards もこれと同じになる（抜いたカードは見えない）
        public IReadOnlyList<Card> PossibleCards => _possibleCards ?? _deckCards;

        // 1 人に配る枚数（DealAllCards（0）なら、山札を全て配る。割り切れない分の扱いは IsEvenDealEnabled で決める）
        // 配らなかったカードは、そのゲームでは使わない（誰にも見えない）
        public int HandCardCount { get; }

        // 手札の枚数を揃える: 山札を全て配る時、人数で割って余る枚数のカードを、配る前にランダムに抜く（全員の手札が同じ枚数になる）
        // ジョーカーは抜かない。抜いたカードは、そのゲームでは使わない（誰にも見えない。CPU も知らないまま推測する）
        // 無効の場合は、割り切れない分は配り始めに近いプレイヤーが多く持つ。HandCardCount を決めた場合は元々揃うので、何もしない
        public bool IsEvenDealEnabled { get; }

        // IsEvenDealEnabled で、配る前に抜く枚数（抜かない場合は 0。ジョーカー以外のカードが足りない場合も、抜かずに 0）
        public int EvenDealRemovedCardCount { get; }

        // プレイヤーごとの、必ず配るカード（プレイヤー番号順。足りない人の分は、なしとして扱う。既定は全員なし）
        // 手札の枚数は変わらず、残りは今までどおりランダムに配る。山札に同じカードがそれより多くあれば、残りは誰に配られるか分からない
        // （例: ジョーカー 2 枚の山札で { なし, ジョーカー 1 枚, ジョーカー 1 枚 } なら、プレイヤー 0 にはジョーカーが配られない）
        // 山札に含まれていて、1 人分が手札の枚数以下である必要がある。IsEvenDealEnabled でも抜かない
        // DaifugoPlayerView.Settings では空になる（他のプレイヤーの手札が分からないように）
        public IReadOnlyList<IReadOnlyList<Card>> FixedDealCards => _fixedDealCards;

        // 配るのに必要な山札の枚数（全員に 1 枚以上。HandCardCount が決まっている場合は、人数 × その枚数）
        // 山札はこの枚数以上にする必要がある。山札から伏せて抜ける枚数は DeckCards.Count - これ まで
        public int RequiredDeckCardCount => GetRequiredDeckCardCount(PlayerCount, HandCardCount);

        // あり得るカードの中で、一番強い数字・一番弱い数字（革命などで強さが逆でない時。数字のカードがなければ CardRank.None）
        // 禁止上がりの「一番強い数字」に使う
        public CardRank StrongestRank { get; }

        public CardRank WeakestRank { get; }

        // 階段（同じスートで連続する 3 枚以上）を出せるか
        public bool IsStairsEnabled { get; }

        // 8 切り: 8 を出す（1 枚出し・複数枚出し。8 を含む階段は除く）と場が流れ、出したプレイヤーから再開する（数字は EightCutRanks で変えられる）
        public bool IsEightCutEnabled { get; }

        // 革命: 同じ数字を 4 枚以上出すと、そのゲームの間カードの強さが逆になる（もう一度起こすと元に戻る）
        public bool IsRevolutionEnabled { get; }

        // 縛り: 場に続けて同じスートの手が出ると、場が流れるまでそのスートの手しか出せない
        public bool IsSuitLockEnabled { get; }

        // 片縛り: 縛りに加えて、2 枚以上の手で、スートの一部だけが同じでも、同じスートで縛る
        // 縛られたスートを含んでいれば、残りのカードのスートは何でもよい（例: ♠♥ に ♠♦ を出すと♠縛り。次は♠を含む 2 枚）
        // スートの組み合わせが全て同じ時の縛りも含むので、縛り（IsSuitLockEnabled）が無効でも、これだけで使える
        // 片縛りがなく縛りだけの場合は、スートの組み合わせが全て同じ時だけ縛りになる（全縛り）
        public bool IsPartialSuitLockEnabled { get; }

        // 色縛り: 場に続けて同じ色（♠♣ が黒、♥♦ が赤）の手が出ると、場が流れるまでその色の手しか出せない（既定はなし）
        // 2 枚以上の手は、色の組み合わせが同じ時に縛る（例: ♠♥ に ♣♦ を出すと黒赤縛り。次は黒と赤を 1 枚ずつ含む 2 枚）
        // スートの縛りと一緒に使える（スートで縛られた時は、色縛りにはならない）
        public bool IsColorLockEnabled { get; }

        // パスしたら、場が流れるまで出せない（手番が回ってこない）。なしの場合は、パスしても次の手番で出せる
        public bool IsPassLockoutEnabled { get; }

        // パス禁止: 出せる手がある時はパスできず、必ず出す（既定はなし）
        // 出せる手がない時と、出せる手が全て反則上がりになる時（IsForbiddenFinishEnabled の場合）だけパスできる
        public bool IsForcedPlayEnabled { get; }

        // カードを出す場の数（既定は 1）。2 以上なら、手番のプレイヤーは好きな場を 1 つ選んで出す
        // ・縛り・11 バックや、8 切りなどで場が流れることは、場ごとに独立する。革命は全ての場に効く
        // ・場に出したカードが、出したプレイヤーの次の手番まで残っていたら、その場が流れる（1 周の間、誰も重ねなかった）
        // ・パスしても、次の手番でまた出せる（IsPassLockoutEnabled は使わない）
        // ・手番の向きが変わると「1 周」が決まらないので、9 リバース（IsNineReverseEnabled）とは一緒に使えない
        public int FieldCount { get; }

        // 手札の回し渡し: 場が流れるたびに、まだ上がっていないプレイヤー全員が、手札からランダムに選んだ 1 枚を次のプレイヤーに同時に渡す（既定はなし）
        // ・手札の枚数は変わらないので、渡して上がることはない。渡す向きは手番の回る向きと同じ
        // ・全員のパスでも、8 切りなどでも渡す。場が複数ある時は、どれかの場が流れたら渡す（同時に 2 つ以上流れても 1 回）。ゲームが終わる時は渡さない
        public bool IsHandRotationEnabled { get; }

        // 偶奇場: 奇数のカードしか出せない場と、偶数のカードしか出せない場が、場が流れるたびに入れ替わる（既定はなし。最初は奇数の場）
        // ・今の場は DaifugoGame.FieldParity で読む。ジョーカーだけの手は、どちらの場でも出せる
        // ・場が空の時に出せる手がなければパスでき、次のプレイヤーが代わりに出す。全員が出せなければ、場が流れた扱いで入れ替わる
        // ・スペ 3 返し・4 止め・10 返し・7 カウンターは、場に関係なく出せる
        // ・奇数と偶数が混ざる階段・エンペラーは、有効にしていても出せない。数字縛り（差が奇数のもの）が起きると、次の手はジョーカーしか出せない
        // ・場が複数ある時（FieldCount が 2 以上）とは一緒に使えない
        public bool IsParityFieldEnabled { get; }

        // 勝手に革命: 誰かがカードを出した時に、出したカードに関係なく、ランダムに革命が起きる（既定は 0 で、起きない）
        // 起きる確率（DaifugoGame.RandomRevolutionStepPercent）は 0% から始まり、手番（出す・パス）が進むたびに、この値（%。0〜100）だけ上がる。起きたら 0% に戻る
        // ・出した手そのものは起きる前の強さで判定し、出した後から強さが逆になる。革命中に起きたら元に戻る
        // ・革命（IsRevolutionEnabled）が無効でも起きる。革命になる手を出した時は、その革命の後に起きる（元に戻る）
        // ・パス・7 渡しなどで選ぶこと・4 止め・10 返し・7 カウンターでは起きない
        public int RandomRevolutionStepPercent { get; }

        // 5 スキップ: 5 を含む手を出すと、出した 5 の枚数だけ、次のプレイヤーから順に飛ばす（飛ばされたプレイヤーはパスした扱い）（既定はなし。数字は FiveSkipRanks）
        public bool IsFiveSkipEnabled { get; }

        // 7 渡し: 7 を含む手を出すと、出した 7 の枚数だけ、手札から選んだカードを次のプレイヤーに渡す（既定はなし。数字は SevenPassRanks）
        public bool IsSevenPassEnabled { get; }

        // 9 戻し: 9 を含む手を出すと、出した 9 の枚数だけ、手札から選んだカードを前のプレイヤー（手番の回る向きと逆の、まだ上がっていないプレイヤー）に渡す（既定はなし。数字は NineReturnRanks）
        public bool IsNineReturnEnabled { get; }

        // 9 もらい: 9 を含む手を出すと、出したプレイヤーが他のまだ上がっていないプレイヤーを 1 人と、数字（またはジョーカー）を 1 つ選ぶ（既定はなし。数字は NineDemandRanks）
        // 選ばれたプレイヤーは、その数字のカード（ジョーカーならジョーカー）を全て、出したプレイヤーに渡す（持っていなければ何も起きない）
        // ・出した 9 の枚数にかかわらず 1 回。出したプレイヤーが上がった場合は起きない。渡して手札がなくなったプレイヤーは上がる
        public bool IsNineDemandEnabled { get; }

        // K 牧師: K を含む手を出すと、まだ上がっていない全員が、出した K の枚数だけ手札から選んだカードを、同時に次のプレイヤーに渡す
        // （出したプレイヤーが出し切った場合は起きない。既定はなし。数字は PassAroundRanks）
        public bool IsPassAroundEnabled { get; }

        // 9 リバース: 9 を含む手を出すと、場が流れるまで手番の回る向きが逆になる（逆の時に出すと元に戻る）（既定はなし。数字は NineReverseRanks）
        public bool IsNineReverseEnabled { get; }

        // 10 捨て: 10 を含む手を出すと、出した 10 の枚数だけ、手札から選んだカードを捨てる（既定はなし。数字は TenDiscardRanks）
        public bool IsTenDiscardEnabled { get; }

        // Q ボンバー: Q を含む手を出すと、出した Q の枚数だけ数字を指定し、全員がその数字のカードを全て捨てる（既定はなし。数字は QueenBomberRanks）
        public bool IsQueenBomberEnabled { get; }

        // 数字縛り: 場の手より 1 つだけ強い数字の手（同じ枚数）が続けて出ると、場が流れるまで、さらに 1 つ強い数字の手しか出せない（既定はなし）
        public bool IsNumberLockEnabled { get; }

        // 差の数字縛り（2 数字縛りなど）: 場の手よりちょうど StepNumberLockSteps のどれか（既定は 2）だけ強い数字の手（同じ枚数）が続けて出ると、
        // 場が流れるまで、さらに同じ差だけ強い数字の手しか出せない（既定はなし。数字縛りとは別のルールで、両方有効にしてもよい）
        public bool IsStepNumberLockEnabled { get; }

        // 差の数字縛りになる差（既定は 2 だけ。それぞれ MinStepNumberLockStep〜MaxStepNumberLockStep）
        // 複数の差にすると、どの差でも縛りになる（例: 1・2・3）。縛られた後は、縛りになった時の差のまま続く。空なら縛りにならない
        public IReadOnlyList<int> StepNumberLockSteps => _stepNumberLockSteps;

        // 下剋上: 2 ゲーム目以降、前のゲームの大貧民が最初に上がると、その場でゲームが終わり、全員の順位が前のゲームと逆になる（既定はなし）
        public bool IsGekokujoEnabled { get; }

        // 階段革命: 4 枚以上の階段を出すと革命になる（既定はなし）。革命（IsRevolutionEnabled）が無効でも使える（階段が無効なら起きない）
        public bool IsStairsRevolutionEnabled { get; }

        // 一揆: 2 ゲーム目以降、前のゲームの大貧民は、同じ数字の 3 枚以上で革命を起こせる（既定はなし）
        // 革命（IsRevolutionEnabled）が無効でも使える。大貧民が革命になる 4 枚以上を出した時は、革命として起きる（一揆は起きない）
        public bool IsUprisingEnabled { get; }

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

        // 4 止め: 誰かが 8 切りをした時、手番に関係なく、出た 8（8 切りの数字。EightCutRanks）の枚数の 2 倍の 4 を出せる（既定はなし。数字は FourStopRanks）
        // 出すと、8 切りの代わりに 4 を出したプレイヤーが場を流し、そのプレイヤーから再開する。4 はジョーカーで補ってよい
        public bool IsFourStopEnabled { get; }

        // 7 カウンター: 誰かが 8 切りをした時、手番に関係なく♦7 を 1 枚出せる（既定はなし。カードは SevenCounterCards）
        // 出すと 8 切りが取り消され（場は流れない）、8 を出したプレイヤーの次のプレイヤーから続ける
        public bool IsSevenCounterEnabled { get; }

        // 10 返し: 誰かが 8 切りをした時、手番に関係なく、出た 8（8 切りの数字。EightCutRanks）と同じスートの 10 を同じ枚数出せる
        // （既定はなし。数字は TenReturnRanks）。出すと 4 止めと同じく、8 切りの代わりに 10 を出したプレイヤーが場を流し、そのプレイヤーから再開する
        // 10 はジョーカーで補ってよい（8 の代わりのジョーカーは、どのスートの 10 でもよい）
        public bool IsTenReturnEnabled { get; }

        // 10 封じ: 10 を含む手を出すと、場が流れるまで、一番強い数字（StrongestRank。強さが逆の時は WeakestRank）とジョーカーを含む手を出せなくなる
        // （既定はなし。数字は TenSealRanks）。封じられる数字は判定する時の強さの向きで決まるので、途中で革命が起きると入れ替わる
        public bool IsTenSealEnabled { get; }

        // 6 バリア: 6 を含む手を出すと、場が流れるまで、その後に出した手の効果（特殊カードの効果）が起きなくなる（既定はなし。数字は SixBarrierRanks）
        // 起きなくなるのは 8 切り・革命（階段革命）・11 バック・6 戻し・スペ 3 返し・砂嵐・救急車・10 封じ・5 スキップ・7 渡し・9 リバース・10 捨て・Q ボンバー・A 回し・K 拾い
        // （スペ 3 返し・砂嵐は、強さに関係なく出せることも含む。8 切りが起きないので 4 止め・10 返し・7 カウンターもない）
        // 縛り・数字縛り（手の並びで決まるルール）と、勝手に革命は起きる。6 バリアになった手そのものの効果は起きる
        // 6 バリア中は、どのカードで上がっても反則上がりにならない（禁止上がりの判定を全て外す）
        public bool IsSixBarrierEnabled { get; }

        // A 回し: A を含む手を出すと、まだ上がっていないプレイヤー全員が、手札からランダムに選んだカードを次のプレイヤーに同時に渡す（既定はなし。数字は AceRotationRanks）
        // ・渡す枚数は出した A の枚数（手札がそれより少なければ全部）。渡す向きは手番の回る向きと同じ
        // ・A で上がったプレイヤーは渡し合いに入らない。ゲームが終わる時は渡さない
        // ・渡したカードは DaifugoActionResult.RotatedCards で読む（手札の回し渡しと同じ。同じ手番で両方起きた場合は、A 回しが先）
        public bool IsAceRotationEnabled { get; }

        // K 拾い: K を含む手を出すと、出したプレイヤー以外のまだ上がっていないプレイヤーが、捨て札からランダムにカードを取る（既定はなし。数字は KingPickupRanks）
        // ・捨て札は、場に出たカード（DaifugoGame.PlayedCards）のうち、今の場にないもの。K 拾いの数字のカードは取らない（効果が何度も続かないように。ジョーカーは取れる）
        // ・取る枚数は出した K の枚数。出したプレイヤーの次から手番の回る順に取り、捨て札がなくなったらそこで終わる
        // ・取ったカードは DaifugoActionResult.PickedCards で読む。ゲームが終わる時は取らない（A 回しと同じ時に起き、A 回しの後に取る）
        public bool IsKingPickupEnabled { get; }

        // 4 爆破: 4 を含む手で場を取る（その手が場の一番上のまま場が流れる）と、出した 4 の枚数だけ、手札から選んだカードを捨てる（既定はなし。数字は FourBlastRanks）
        // ・場の流れ方は問わない（全員のパス・8 切りなど・4 止め）。出したプレイヤーが上がっていた時と、ゲームが終わった時は起きない
        // ・場が流れた後（手札の回し渡しの後）、そのプレイヤーが次に出す前に選ぶ（DaifugoChoiceKind.BlastCards）。手札が足りなければ全て捨てて上がる
        // ・6 バリア中に出した手では起きない。捨てたカードは、場に出たカード（DaifugoGame.PlayedCards）に加わる
        public bool IsFourBlastEnabled { get; }

        // 残り枚数で順位: 誰かが上がった時点でゲームが終わり、残りのプレイヤーは手札の枚数が少ない順に順位が付く（既定はなし）
        // ・枚数が同じなら、残りのカードが弱い方が上（一番強いカードから順に比べる。終わった時点の強さで、逆なら弱い数字が強い。ジョーカーは最強）
        // ・それも同じなら、上がったプレイヤーの次から席順（手番の向きに関係なく、プレイヤー番号の順）
        // ・同時に複数人が上がった場合（Q ボンバーなど）は、上がった全員の順位を付けてから終わる
        // ・下剋上が起きた場合は下剋上の順位になる。都落ち・反則上がり・リタイアしたプレイヤーは、これまで通り残りのプレイヤーより下
        // ・反則上がり・リタイアでは終わらない
        public bool IsCardCountRankingEnabled { get; }

        // 大富豪の余裕: 2 ゲーム目以降、前のゲームの大富豪は、そのゲームの最初の手番で必ずパスする（既定はなし）
        // ・最初に出すプレイヤーの時も、場が空のままパスし、次のプレイヤーが代わりに出す
        // ・5 スキップで飛ばされた時も、最初の手番が終わった扱いになる。パスしたら出せないルールでは、場が流れるまで出せない
        public bool IsDaifugoLeewayEnabled { get; }

        // ラッキーセブン: 7 をちょうど 3 枚出すと、残りの手札を全て捨てて、その場で上がる（既定はなし。数字は LuckySevenRanks。ジョーカーで補ってよい）
        // ・捨てたカードは、場に出たカード（DaifugoGame.PlayedCards）に加わる。手札が残らないので、7 渡し・10 捨て・Q ボンバーは起きない
        // ・反則上がりになるのは、出した 3 枚で手札がなくなる時に、普通の上がりと同じく禁止のカードで上がった場合だけ
        public bool IsLuckySevenEnabled { get; }

        // 暗殺: 一番強い数字（StrongestRank。強さが逆の時は WeakestRank）の同じ数字の組の上に、一番弱い数字の同じ枚数の組を出せる（既定はなし）
        // ・普通は 2 に 3、強さが逆の時は 3 に 2。ジョーカーで補ってよい（ジョーカーだけの手は含まない）。場は流れない
        // ・縛り・10 封じ・偶奇場は守る。数字縛り中と 6 バリア中は起きない（DaifugoRules.CausesAssassination）
        public bool IsAssassinationEnabled { get; }

        // Q 解き: 縛り（スート・色・数字）がある時に Q を含む手を出すと、出した後は縛りがなくなる（既定はなし。数字は QueenUnlockRanks）
        // ・Q を出す時は、今の縛りを守る。Q を出したことで新しく縛りになる場合も、縛りにならない。10 封じは解かない
        public bool IsQueenUnlockEnabled { get; }

        // ジョーカー請求: 4 を含む手を出すと、次のプレイヤー（手番の回る順で次の、まだ上がっていないプレイヤー）は、ジョーカーを持っていれば
        // 出した 4 の枚数まで、出したプレイヤーに渡す（既定はなし。数字は JokerClaimRanks）
        // ・出したプレイヤーが上がった場合・ゲームが終わる場合は起きない。A 回し・K 拾いより先に渡す
        public bool IsJokerClaimEnabled { get; }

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

        // 9 戻しが起きる数字（既定は 9）
        public IReadOnlyList<CardRank> NineReturnRanks => _nineReturnRanks;

        // 9 もらいが起きる数字（既定は 9）
        public IReadOnlyList<CardRank> NineDemandRanks => _nineDemandRanks;

        // K 牧師が起きる数字（既定は K）
        public IReadOnlyList<CardRank> PassAroundRanks => _passAroundRanks;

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

        // 4 止めで出す数字（既定は 4）。この数字の、出た 8 の枚数の 2 倍の枚数出しで 4 止めになる（ジョーカーで補ってもよい）
        public IReadOnlyList<CardRank> FourStopRanks => _fourStopRanks;

        // 10 封じが起きる数字（既定は 10）
        public IReadOnlyList<CardRank> TenSealRanks => _tenSealRanks;

        // 6 バリアが起きる数字（既定は 6）
        public IReadOnlyList<CardRank> SixBarrierRanks => _sixBarrierRanks;

        // A 回しが起きる数字（既定は A）。渡す枚数は、手の中のこの数字のカードの枚数
        public IReadOnlyList<CardRank> AceRotationRanks => _aceRotationRanks;

        // K 拾いが起きる数字（既定は K）。取る枚数は、手の中のこの数字のカードの枚数。この数字のカードは捨て札から取らない
        public IReadOnlyList<CardRank> KingPickupRanks => _kingPickupRanks;

        // 4 爆破が起きる数字（既定は 4）。捨てる枚数は、場を取った手の中のこの数字のカードの枚数
        public IReadOnlyList<CardRank> FourBlastRanks => _fourBlastRanks;

        // ラッキーセブンが起きる数字（既定は 7）。この数字のちょうど 3 枚出しでラッキーセブンになる（ジョーカーで補ってもよい）
        public IReadOnlyList<CardRank> LuckySevenRanks => _luckySevenRanks;

        // Q 解きが起きる数字（既定は Q）。この数字を含む手で縛りが解ける（ジョーカーで補った数字も含む）
        public IReadOnlyList<CardRank> QueenUnlockRanks => _queenUnlockRanks;

        // ジョーカー請求が起きる数字（既定は 4）。この数字の枚数だけジョーカーを請求する（ジョーカーで補った数字も含む）
        public IReadOnlyList<CardRank> JokerClaimRanks => _jokerClaimRanks;

        // 10 返しで出す数字（既定は 10）。出た 8 と同じスートの、この数字を同じ枚数出すと 10 返しになる（ジョーカーで補ってもよい）
        public IReadOnlyList<CardRank> TenReturnRanks => _tenReturnRanks;

        // スペ 3 返しで、場のジョーカーだけの手の上に同じ枚数出せるカード（既定は♠3。ジョーカーは指定できない）
        // 禁止上がりの「スペ 3 返しの♠3」もこのカードになる
        public IReadOnlyList<Card> SpadeThreeReturnCards => _spadeThreeReturnCards;

        // 7 カウンターで出せるカード（既定は♦7。どれか 1 枚を出す。ジョーカーは指定できない）
        public IReadOnlyList<Card> SevenCounterCards => _sevenCounterCards;

        // カード交換で、大富豪と大貧民が渡し合う枚数（0 なら交換しない。既定は 2 枚）
        // 大貧民の手札がこれより少ない場合は、手札の枚数だけ渡し合う（富豪と貧民も同じ）
        public int DaifugoExchangeCardCount { get; }

        // カード交換で、富豪と貧民が渡し合う枚数（4 人以上の場合だけ。0 なら交換しない。既定は 1 枚）
        public int FugoExchangeCardCount { get; }

        // カード交換で、大富豪・富豪が、先にカードを受け取ってから、渡すカードを選ぶか（既定はなし）
        // なしの場合は、元の手札から渡すカードを選んだ後に、同時に交換する（選ぶ時は、何を受け取るかが分からない）
        // ありの場合は、受け取ったカードも選べる（そのまま渡し返してもよい）
        public bool IsExchangeReceiveFirstEnabled { get; }

        // 逆のカード交換: カード交換の役割を、身分の上下で逆にする（既定はなし）
        // 大富豪・富豪が一番強いカードを自動で渡し、大貧民・貧民が渡すカードを選ぶ。枚数・先に受け取るかの設定も、逆にした役割で使う
        // 天変地異・最初の手番の決め方は変わらない
        public bool IsReverseExchangeEnabled { get; }

        // カード交換で渡せないカード（既定はなし）。強いカードを自動で渡すプレイヤーは、これを飛ばして渡す
        // 渡せるカードが足りない場合は、渡せる枚数だけ渡し合う。天変地異・7 渡しには関係ない
        public IReadOnlyList<Card> UnexchangeableCards => _unexchangeableCards;

        // 1 ゲーム目の最初の手番の決め方
        public DaifugoFirstGameStart FirstGameStart { get; }

        // 最初の手番を決めるカード（FirstGameStart が StartCardHolder の時に使う。既定は♦3）
        // このカードを持っているプレイヤーから始める。誰も持っていない場合は、一番弱いカードを持っているプレイヤーから
        public Card StartCard { get; }

        // 2 ゲーム目以降の最初の手番の決め方
        public DaifugoNextGameStart NextGameStart { get; }

        // 11 バック: J を含む手を出すと、場が流れるまでカードの強さが逆になる（数字は ElevenBackRanks で変えられる。11 バック中に出しても変わらない）
        public bool IsElevenBackEnabled { get; }

        // スペ 3 返し: 場がジョーカーだけの手の時に♠3 を同じ枚数出せて、場が流れ、出したプレイヤーから再開する（カードは SpadeThreeReturnCards）
        // 普通の山札では♠3 は 1 枚なので、ジョーカー 1 枚に♠3 を 1 枚出す時だけ起きる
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
            bool isEvenDealEnabled,
            bool isEightCutEnabled,
            bool isRevolutionEnabled,
            bool isSuitLockEnabled,
            bool isElevenBackEnabled,
            bool isStairsEnabled,
            bool isSpadeThreeReturnEnabled,
            bool isDaifugoFallEnabled,
            bool isForbiddenFinishEnabled,
            bool isPartialSuitLockEnabled,
            bool isColorLockEnabled,
            bool isPassLockoutEnabled,
            bool isForcedPlayEnabled,
            int fieldCount,
            bool isHandRotationEnabled,
            bool isParityFieldEnabled,
            int randomRevolutionStepPercent,
            DaifugoFirstGameStart firstGameStart,
            Card startCard,
            DaifugoNextGameStart nextGameStart,
            bool isFiveSkipEnabled,
            bool isSevenPassEnabled,
            bool isNineReturnEnabled,
            bool isNineDemandEnabled,
            bool isPassAroundEnabled,
            bool isNineReverseEnabled,
            bool isTenDiscardEnabled,
            bool isQueenBomberEnabled,
            bool isNumberLockEnabled,
            bool isStepNumberLockEnabled,
            bool isGekokujoEnabled,
            bool isStairsRevolutionEnabled,
            bool isUprisingEnabled,
            bool isSixReturnEnabled,
            bool isSandstormEnabled,
            bool isAmbulanceEnabled,
            bool isCataclysmEnabled,
            bool isEmperorEnabled,
            bool isFourStopEnabled,
            bool isSevenCounterEnabled,
            bool isTenReturnEnabled,
            bool isTenSealEnabled,
            bool isSixBarrierEnabled,
            bool isAceRotationEnabled,
            bool isKingPickupEnabled,
            bool isFourBlastEnabled,
            bool isCardCountRankingEnabled,
            bool isDaifugoLeewayEnabled,
            bool isLuckySevenEnabled,
            bool isAssassinationEnabled,
            bool isQueenUnlockEnabled,
            bool isJokerClaimEnabled,
            int daifugoExchangeCardCount,
            int fugoExchangeCardCount,
            bool isExchangeReceiveFirstEnabled,
            bool isReverseExchangeEnabled,
            IEnumerable<int> stepNumberLockSteps,
            IEnumerable<CardRank> eightCutRanks,
            IEnumerable<CardRank> elevenBackRanks,
            IEnumerable<CardRank> sixReturnRanks,
            IEnumerable<CardRank> fiveSkipRanks,
            IEnumerable<CardRank> sevenPassRanks,
            IEnumerable<CardRank> nineReturnRanks,
            IEnumerable<CardRank> nineDemandRanks,
            IEnumerable<CardRank> passAroundRanks,
            IEnumerable<CardRank> nineReverseRanks,
            IEnumerable<CardRank> tenDiscardRanks,
            IEnumerable<CardRank> queenBomberRanks,
            IEnumerable<CardRank> sandstormRanks,
            IEnumerable<CardRank> ambulanceRanks,
            IEnumerable<CardRank> cataclysmRanks,
            IEnumerable<CardRank> fourStopRanks,
            IEnumerable<CardRank> tenSealRanks,
            IEnumerable<CardRank> sixBarrierRanks,
            IEnumerable<CardRank> aceRotationRanks,
            IEnumerable<CardRank> kingPickupRanks,
            IEnumerable<CardRank> fourBlastRanks,
            IEnumerable<CardRank> luckySevenRanks,
            IEnumerable<CardRank> queenUnlockRanks,
            IEnumerable<CardRank> jokerClaimRanks,
            IEnumerable<CardRank> tenReturnRanks,
            IEnumerable<Card> spadeThreeReturnCards,
            IEnumerable<Card> sevenCounterCards,
            IEnumerable<IReadOnlyList<Card>> fixedDealCards,
            IEnumerable<Card> unexchangeableCards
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

            if (fieldCount < DefaultFieldCount)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(fieldCount),
                    fieldCount,
                    $"Must be {DefaultFieldCount} or greater"
                );
            }

            if (fieldCount > DefaultFieldCount && isNineReverseEnabled)
            {
                throw new ArgumentException(
                    "Nine reverse cannot be used with multiple fields",
                    nameof(isNineReverseEnabled)
                );
            }

            if (fieldCount > DefaultFieldCount && isParityFieldEnabled)
            {
                throw new ArgumentException(
                    "Parity field cannot be used with multiple fields",
                    nameof(isParityFieldEnabled)
                );
            }

            if (
                randomRevolutionStepPercent < MinRandomRevolutionStepPercent
                || randomRevolutionStepPercent > MaxRandomRevolutionStepPercent
            )
            {
                throw new ArgumentOutOfRangeException(
                    nameof(randomRevolutionStepPercent),
                    randomRevolutionStepPercent,
                    $"Must be {MinRandomRevolutionStepPercent} to {MaxRandomRevolutionStepPercent}"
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

            ReadOnlyCollection<IReadOnlyList<Card>> fixedCards = CopyFixedDealCards(fixedDealCards);
            List<Card> allFixedCards = fixedCards.SelectMany(cards => cards).ToList();
            if (fixedCards.Count > playerCount || !ContainsAllCards(deck, allFixedCards))
            {
                throw new ArgumentException(
                    "Fixed deal cards must be in the deck, for at most as many players as in the game",
                    nameof(fixedDealCards)
                );
            }

            int evenDealRemovedCardCount =
                isEvenDealEnabled && handCardCount == DealAllCards
                    ? GetEvenDealRemovedCardCount(deck, allFixedCards, playerCount)
                    : 0;
            int initialHandCardCount =
                handCardCount == DealAllCards
                    ? (deck.Count - evenDealRemovedCardCount + playerCount - 1) / playerCount
                    : handCardCount;
            if (initialHandCardCount > MaxInitialHandCardCount)
            {
                throw new ArgumentException(
                    $"Too many cards in a hand (max {MaxInitialHandCardCount}): {initialHandCardCount}",
                    nameof(deckCards)
                );
            }

            // 山札を全て配って割り切れない場合は、少ない方の枚数に収まるようにする
            int minHandCardCount =
                handCardCount == DealAllCards ? deck.Count / playerCount : handCardCount;
            if (fixedCards.Any(cards => cards.Count > minHandCardCount))
            {
                throw new ArgumentException(
                    $"Too many fixed deal cards for a player (max {minHandCardCount})",
                    nameof(fixedDealCards)
                );
            }

            // 交換で渡す枚数は 0 以上（手札より多い場合は、交換する時に手札の枚数までになる）
            ValidateExchangeCardCount(daifugoExchangeCardCount, nameof(daifugoExchangeCardCount));
            ValidateExchangeCardCount(fugoExchangeCardCount, nameof(fugoExchangeCardCount));

            PlayerCount = playerCount;
            _deckCards = deck.AsReadOnly();
            _possibleCards =
                possible == null || SameCards(possible, deck) ? null : possible.AsReadOnly();
            _fixedDealCards = fixedCards;
            HandCardCount = handCardCount;
            IsEvenDealEnabled = isEvenDealEnabled;
            EvenDealRemovedCardCount = evenDealRemovedCardCount;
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
            IsColorLockEnabled = isColorLockEnabled;
            IsPassLockoutEnabled = isPassLockoutEnabled;
            IsForcedPlayEnabled = isForcedPlayEnabled;
            FieldCount = fieldCount;
            IsHandRotationEnabled = isHandRotationEnabled;
            IsParityFieldEnabled = isParityFieldEnabled;
            RandomRevolutionStepPercent = randomRevolutionStepPercent;
            FirstGameStart = firstGameStart;
            StartCard = startCard;
            NextGameStart = nextGameStart;
            IsFiveSkipEnabled = isFiveSkipEnabled;
            IsSevenPassEnabled = isSevenPassEnabled;
            IsNineReturnEnabled = isNineReturnEnabled;
            IsNineDemandEnabled = isNineDemandEnabled;
            IsPassAroundEnabled = isPassAroundEnabled;
            IsNineReverseEnabled = isNineReverseEnabled;
            IsTenDiscardEnabled = isTenDiscardEnabled;
            IsQueenBomberEnabled = isQueenBomberEnabled;
            IsNumberLockEnabled = isNumberLockEnabled;
            IsStepNumberLockEnabled = isStepNumberLockEnabled;
            _stepNumberLockSteps = NormalizeSteps(stepNumberLockSteps, nameof(stepNumberLockSteps));
            IsGekokujoEnabled = isGekokujoEnabled;
            IsStairsRevolutionEnabled = isStairsRevolutionEnabled;
            IsUprisingEnabled = isUprisingEnabled;
            IsSixReturnEnabled = isSixReturnEnabled;
            IsSandstormEnabled = isSandstormEnabled;
            IsAmbulanceEnabled = isAmbulanceEnabled;
            IsCataclysmEnabled = isCataclysmEnabled;
            IsEmperorEnabled = isEmperorEnabled;
            IsFourStopEnabled = isFourStopEnabled;
            IsSevenCounterEnabled = isSevenCounterEnabled;
            IsTenReturnEnabled = isTenReturnEnabled;
            IsTenSealEnabled = isTenSealEnabled;
            IsSixBarrierEnabled = isSixBarrierEnabled;
            IsAceRotationEnabled = isAceRotationEnabled;
            IsKingPickupEnabled = isKingPickupEnabled;
            IsFourBlastEnabled = isFourBlastEnabled;
            IsCardCountRankingEnabled = isCardCountRankingEnabled;
            IsDaifugoLeewayEnabled = isDaifugoLeewayEnabled;
            IsLuckySevenEnabled = isLuckySevenEnabled;
            IsAssassinationEnabled = isAssassinationEnabled;
            IsQueenUnlockEnabled = isQueenUnlockEnabled;
            IsJokerClaimEnabled = isJokerClaimEnabled;
            DaifugoExchangeCardCount = daifugoExchangeCardCount;
            FugoExchangeCardCount = fugoExchangeCardCount;
            IsExchangeReceiveFirstEnabled = isExchangeReceiveFirstEnabled;
            IsReverseExchangeEnabled = isReverseExchangeEnabled;
            _eightCutRanks = NormalizeRanks(eightCutRanks, nameof(eightCutRanks));
            _elevenBackRanks = NormalizeRanks(elevenBackRanks, nameof(elevenBackRanks));
            _sixReturnRanks = NormalizeRanks(sixReturnRanks, nameof(sixReturnRanks));
            _fiveSkipRanks = NormalizeRanks(fiveSkipRanks, nameof(fiveSkipRanks));
            _sevenPassRanks = NormalizeRanks(sevenPassRanks, nameof(sevenPassRanks));
            _nineReturnRanks = NormalizeRanks(nineReturnRanks, nameof(nineReturnRanks));
            _nineDemandRanks = NormalizeRanks(nineDemandRanks, nameof(nineDemandRanks));
            _passAroundRanks = NormalizeRanks(passAroundRanks, nameof(passAroundRanks));
            _nineReverseRanks = NormalizeRanks(nineReverseRanks, nameof(nineReverseRanks));
            _tenDiscardRanks = NormalizeRanks(tenDiscardRanks, nameof(tenDiscardRanks));
            _queenBomberRanks = NormalizeRanks(queenBomberRanks, nameof(queenBomberRanks));
            _sandstormRanks = NormalizeRanks(sandstormRanks, nameof(sandstormRanks));
            _ambulanceRanks = NormalizeRanks(ambulanceRanks, nameof(ambulanceRanks));
            _cataclysmRanks = NormalizeRanks(cataclysmRanks, nameof(cataclysmRanks));
            _fourStopRanks = NormalizeRanks(fourStopRanks, nameof(fourStopRanks));
            _tenSealRanks = NormalizeRanks(tenSealRanks, nameof(tenSealRanks));
            _sixBarrierRanks = NormalizeRanks(sixBarrierRanks, nameof(sixBarrierRanks));
            _aceRotationRanks = NormalizeRanks(aceRotationRanks, nameof(aceRotationRanks));
            _kingPickupRanks = NormalizeRanks(kingPickupRanks, nameof(kingPickupRanks));
            _fourBlastRanks = NormalizeRanks(fourBlastRanks, nameof(fourBlastRanks));
            _luckySevenRanks = NormalizeRanks(luckySevenRanks, nameof(luckySevenRanks));
            _queenUnlockRanks = NormalizeRanks(queenUnlockRanks, nameof(queenUnlockRanks));
            _jokerClaimRanks = NormalizeRanks(jokerClaimRanks, nameof(jokerClaimRanks));
            _tenReturnRanks = NormalizeRanks(tenReturnRanks, nameof(tenReturnRanks));
            _spadeThreeReturnCards = NormalizeNumberCards(
                spadeThreeReturnCards,
                nameof(spadeThreeReturnCards)
            );
            _sevenCounterCards = NormalizeNumberCards(sevenCounterCards, nameof(sevenCounterCards));
            _unexchangeableCards = (
                unexchangeableCards ?? throw new ArgumentNullException(nameof(unexchangeableCards))
            )
                .Distinct()
                .OrderBy(card => card, Comparer<Card>.Create(Card.CompareByStrength))
                .ToList()
                .AsReadOnly();
        }

        // 外から書き換えられないように、中のカードも写して持つ
        private static ReadOnlyCollection<IReadOnlyList<Card>> CopyFixedDealCards(
            IEnumerable<IReadOnlyList<Card>> fixedDealCards
        )
        {
            if (fixedDealCards == null)
            {
                throw new ArgumentNullException(nameof(fixedDealCards));
            }

            return fixedDealCards
                .Select(cards =>
                    (IReadOnlyList<Card>)
                        (
                            cards?.ToList()
                            ?? throw new ArgumentException(
                                "Cards must not be null",
                                nameof(fixedDealCards)
                            )
                        ).AsReadOnly()
                )
                .ToList()
                .AsReadOnly();
        }

        private static int GetRequiredDeckCardCount(int playerCount, int handCardCount)
        {
            return handCardCount == DealAllCards ? playerCount : playerCount * handCardCount;
        }

        // 人数で割って余る枚数（ジョーカーと必ず配るカード以外のカードが足りず、抜いても揃えられない場合は 0）
        private static int GetEvenDealRemovedCardCount(
            IReadOnlyList<Card> deck,
            IReadOnlyList<Card> fixedCards,
            int playerCount
        )
        {
            int remainder = deck.Count % playerCount;
            return deck.RemoveCards(fixedCards).Count(card => !card.IsJoker) >= remainder
                ? remainder
                : 0;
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

        // 差の数字縛りの差の並びを、小さい順・重複なしにする
        private static ReadOnlyCollection<int> NormalizeSteps(
            IEnumerable<int> steps,
            string paramName
        )
        {
            if (steps == null)
            {
                throw new ArgumentNullException(paramName);
            }

            int[] normalized = steps.Distinct().OrderBy(step => step).ToArray();
            foreach (int step in normalized)
            {
                if (step < MinStepNumberLockStep || step > MaxStepNumberLockStep)
                {
                    throw new ArgumentOutOfRangeException(
                        paramName,
                        step,
                        $"Must be {MinStepNumberLockStep} to {MaxStepNumberLockStep}"
                    );
                }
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

        // 6 バリア中に、出した手の効果を判定するための設定（特殊カードの効果のルールを全てなしにしたもの。初めて使う時に作って覚えておく）
        // 縛り・数字縛り・勝手に革命など、特殊カードの効果でないルールは変えない
        internal DaifugoRuleSettings WithoutPlayEffects()
        {
            return _withoutPlayEffects ??= With(
                isEightCutEnabled: false,
                isRevolutionEnabled: false,
                isStairsRevolutionEnabled: false,
                isUprisingEnabled: false,
                isElevenBackEnabled: false,
                isSixReturnEnabled: false,
                isSpadeThreeReturnEnabled: false,
                isSandstormEnabled: false,
                isAmbulanceEnabled: false,
                isTenSealEnabled: false,
                isSixBarrierEnabled: false,
                isFiveSkipEnabled: false,
                isSevenPassEnabled: false,
                isNineReturnEnabled: false,
                isNineDemandEnabled: false,
                isPassAroundEnabled: false,
                isNineReverseEnabled: false,
                isTenDiscardEnabled: false,
                isQueenBomberEnabled: false,
                isAceRotationEnabled: false,
                isKingPickupEnabled: false,
                isFourBlastEnabled: false,
                isLuckySevenEnabled: false,
                isAssassinationEnabled: false,
                isQueenUnlockEnabled: false,
                isJokerClaimEnabled: false
            );
        }

        // プレイヤーに見せる設定（山札を、あり得るカードと同じにする。伏せて抜いたカードが見えないように）
        // 必ず配るカード（FixedDealCards）は、他のプレイヤーの手札が分かってしまうので空にする
        internal DaifugoRuleSettings ForViewer()
        {
            return _possibleCards == null && _fixedDealCards.Count == 0
                ? this
                : With(deck: PossibleCards, fixedDealCards: Array.Empty<IReadOnlyList<Card>>());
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
        // spadeThreeReturnCards（スペ 3 返しのカード）・sevenCounterCards（7 カウンターのカード）・startCard（最初の手番を決めるカード）も同じ
        // deck: 山札を置き換える。possibleCards を省略した場合、あり得るカードは新しい山札と同じになる
        // possibleCards: あり得るカードを置き換える（山札を全て含むこと）
        // fixedDealCards: プレイヤーごとの必ず配るカード（人数・山札を後で変えて合わなくなると例外になるので、それらを決めた後に指定する）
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
            bool? isColorLockEnabled = null,
            bool? isPassLockoutEnabled = null,
            bool? isForcedPlayEnabled = null,
            int? fieldCount = null,
            bool? isHandRotationEnabled = null,
            bool? isParityFieldEnabled = null,
            int? randomRevolutionStepPercent = null,
            DaifugoFirstGameStart? firstGameStart = null,
            Card? startCard = null,
            DaifugoNextGameStart? nextGameStart = null,
            bool? isFiveSkipEnabled = null,
            bool? isSevenPassEnabled = null,
            bool? isNineReturnEnabled = null,
            bool? isNineDemandEnabled = null,
            bool? isPassAroundEnabled = null,
            bool? isNineReverseEnabled = null,
            bool? isTenDiscardEnabled = null,
            bool? isQueenBomberEnabled = null,
            bool? isNumberLockEnabled = null,
            bool? isStepNumberLockEnabled = null,
            bool? isGekokujoEnabled = null,
            bool? isStairsRevolutionEnabled = null,
            bool? isUprisingEnabled = null,
            bool? isSixReturnEnabled = null,
            bool? isSandstormEnabled = null,
            bool? isAmbulanceEnabled = null,
            bool? isCataclysmEnabled = null,
            bool? isEmperorEnabled = null,
            bool? isFourStopEnabled = null,
            bool? isSevenCounterEnabled = null,
            bool? isTenReturnEnabled = null,
            bool? isTenSealEnabled = null,
            bool? isSixBarrierEnabled = null,
            bool? isAceRotationEnabled = null,
            bool? isKingPickupEnabled = null,
            bool? isFourBlastEnabled = null,
            bool? isCardCountRankingEnabled = null,
            bool? isDaifugoLeewayEnabled = null,
            bool? isLuckySevenEnabled = null,
            bool? isAssassinationEnabled = null,
            bool? isQueenUnlockEnabled = null,
            bool? isJokerClaimEnabled = null,
            int? daifugoExchangeCardCount = null,
            int? fugoExchangeCardCount = null,
            bool? isExchangeReceiveFirstEnabled = null,
            bool? isReverseExchangeEnabled = null,
            IEnumerable<int> stepNumberLockSteps = null,
            IEnumerable<Card> deck = null,
            IEnumerable<Card> possibleCards = null,
            int? handCardCount = null,
            bool? isEvenDealEnabled = null,
            IEnumerable<CardRank> eightCutRanks = null,
            IEnumerable<CardRank> elevenBackRanks = null,
            IEnumerable<CardRank> sixReturnRanks = null,
            IEnumerable<CardRank> fiveSkipRanks = null,
            IEnumerable<CardRank> sevenPassRanks = null,
            IEnumerable<CardRank> nineReturnRanks = null,
            IEnumerable<CardRank> nineDemandRanks = null,
            IEnumerable<CardRank> passAroundRanks = null,
            IEnumerable<CardRank> nineReverseRanks = null,
            IEnumerable<CardRank> tenDiscardRanks = null,
            IEnumerable<CardRank> queenBomberRanks = null,
            IEnumerable<CardRank> sandstormRanks = null,
            IEnumerable<CardRank> ambulanceRanks = null,
            IEnumerable<CardRank> cataclysmRanks = null,
            IEnumerable<CardRank> fourStopRanks = null,
            IEnumerable<CardRank> tenSealRanks = null,
            IEnumerable<CardRank> sixBarrierRanks = null,
            IEnumerable<CardRank> aceRotationRanks = null,
            IEnumerable<CardRank> kingPickupRanks = null,
            IEnumerable<CardRank> fourBlastRanks = null,
            IEnumerable<CardRank> luckySevenRanks = null,
            IEnumerable<CardRank> queenUnlockRanks = null,
            IEnumerable<CardRank> jokerClaimRanks = null,
            IEnumerable<CardRank> tenReturnRanks = null,
            IEnumerable<Card> spadeThreeReturnCards = null,
            IEnumerable<Card> sevenCounterCards = null,
            IEnumerable<IReadOnlyList<Card>> fixedDealCards = null,
            IEnumerable<Card> unexchangeableCards = null
        )
        {
            // 山札を変えた場合、あり得るカードは指定がなければ新しい山札と同じ
            return new DaifugoRuleSettings(
                playerCount ?? PlayerCount,
                deck ?? _deckCards,
                possibleCards ?? (deck != null ? null : _possibleCards),
                handCardCount: handCardCount ?? HandCardCount,
                isEvenDealEnabled: isEvenDealEnabled ?? IsEvenDealEnabled,
                isEightCutEnabled: isEightCutEnabled ?? IsEightCutEnabled,
                isRevolutionEnabled: isRevolutionEnabled ?? IsRevolutionEnabled,
                isSuitLockEnabled: isSuitLockEnabled ?? IsSuitLockEnabled,
                isElevenBackEnabled: isElevenBackEnabled ?? IsElevenBackEnabled,
                isStairsEnabled: isStairsEnabled ?? IsStairsEnabled,
                isSpadeThreeReturnEnabled: isSpadeThreeReturnEnabled ?? IsSpadeThreeReturnEnabled,
                isDaifugoFallEnabled: isDaifugoFallEnabled ?? IsDaifugoFallEnabled,
                isForbiddenFinishEnabled: isForbiddenFinishEnabled ?? IsForbiddenFinishEnabled,
                isPartialSuitLockEnabled: isPartialSuitLockEnabled ?? IsPartialSuitLockEnabled,
                isColorLockEnabled: isColorLockEnabled ?? IsColorLockEnabled,
                isPassLockoutEnabled: isPassLockoutEnabled ?? IsPassLockoutEnabled,
                isForcedPlayEnabled: isForcedPlayEnabled ?? IsForcedPlayEnabled,
                fieldCount: fieldCount ?? FieldCount,
                isHandRotationEnabled: isHandRotationEnabled ?? IsHandRotationEnabled,
                isParityFieldEnabled: isParityFieldEnabled ?? IsParityFieldEnabled,
                randomRevolutionStepPercent: randomRevolutionStepPercent
                    ?? RandomRevolutionStepPercent,
                firstGameStart: firstGameStart ?? FirstGameStart,
                startCard: startCard ?? StartCard,
                nextGameStart: nextGameStart ?? NextGameStart,
                isFiveSkipEnabled: isFiveSkipEnabled ?? IsFiveSkipEnabled,
                isSevenPassEnabled: isSevenPassEnabled ?? IsSevenPassEnabled,
                isNineReturnEnabled: isNineReturnEnabled ?? IsNineReturnEnabled,
                isNineDemandEnabled: isNineDemandEnabled ?? IsNineDemandEnabled,
                isPassAroundEnabled: isPassAroundEnabled ?? IsPassAroundEnabled,
                isNineReverseEnabled: isNineReverseEnabled ?? IsNineReverseEnabled,
                isTenDiscardEnabled: isTenDiscardEnabled ?? IsTenDiscardEnabled,
                isQueenBomberEnabled: isQueenBomberEnabled ?? IsQueenBomberEnabled,
                isNumberLockEnabled: isNumberLockEnabled ?? IsNumberLockEnabled,
                isStepNumberLockEnabled: isStepNumberLockEnabled ?? IsStepNumberLockEnabled,
                isGekokujoEnabled: isGekokujoEnabled ?? IsGekokujoEnabled,
                isStairsRevolutionEnabled: isStairsRevolutionEnabled ?? IsStairsRevolutionEnabled,
                isUprisingEnabled: isUprisingEnabled ?? IsUprisingEnabled,
                isSixReturnEnabled: isSixReturnEnabled ?? IsSixReturnEnabled,
                isSandstormEnabled: isSandstormEnabled ?? IsSandstormEnabled,
                isAmbulanceEnabled: isAmbulanceEnabled ?? IsAmbulanceEnabled,
                isCataclysmEnabled: isCataclysmEnabled ?? IsCataclysmEnabled,
                isEmperorEnabled: isEmperorEnabled ?? IsEmperorEnabled,
                isFourStopEnabled: isFourStopEnabled ?? IsFourStopEnabled,
                isSevenCounterEnabled: isSevenCounterEnabled ?? IsSevenCounterEnabled,
                isTenReturnEnabled: isTenReturnEnabled ?? IsTenReturnEnabled,
                isTenSealEnabled: isTenSealEnabled ?? IsTenSealEnabled,
                isSixBarrierEnabled: isSixBarrierEnabled ?? IsSixBarrierEnabled,
                isAceRotationEnabled: isAceRotationEnabled ?? IsAceRotationEnabled,
                isKingPickupEnabled: isKingPickupEnabled ?? IsKingPickupEnabled,
                isFourBlastEnabled: isFourBlastEnabled ?? IsFourBlastEnabled,
                isCardCountRankingEnabled: isCardCountRankingEnabled ?? IsCardCountRankingEnabled,
                isDaifugoLeewayEnabled: isDaifugoLeewayEnabled ?? IsDaifugoLeewayEnabled,
                isLuckySevenEnabled: isLuckySevenEnabled ?? IsLuckySevenEnabled,
                isAssassinationEnabled: isAssassinationEnabled ?? IsAssassinationEnabled,
                isQueenUnlockEnabled: isQueenUnlockEnabled ?? IsQueenUnlockEnabled,
                isJokerClaimEnabled: isJokerClaimEnabled ?? IsJokerClaimEnabled,
                daifugoExchangeCardCount: daifugoExchangeCardCount ?? DaifugoExchangeCardCount,
                fugoExchangeCardCount: fugoExchangeCardCount ?? FugoExchangeCardCount,
                isExchangeReceiveFirstEnabled: isExchangeReceiveFirstEnabled
                    ?? IsExchangeReceiveFirstEnabled,
                isReverseExchangeEnabled: isReverseExchangeEnabled ?? IsReverseExchangeEnabled,
                stepNumberLockSteps: stepNumberLockSteps ?? _stepNumberLockSteps,
                eightCutRanks: eightCutRanks ?? _eightCutRanks,
                elevenBackRanks: elevenBackRanks ?? _elevenBackRanks,
                sixReturnRanks: sixReturnRanks ?? _sixReturnRanks,
                fiveSkipRanks: fiveSkipRanks ?? _fiveSkipRanks,
                sevenPassRanks: sevenPassRanks ?? _sevenPassRanks,
                nineReturnRanks: nineReturnRanks ?? _nineReturnRanks,
                nineDemandRanks: nineDemandRanks ?? _nineDemandRanks,
                passAroundRanks: passAroundRanks ?? _passAroundRanks,
                nineReverseRanks: nineReverseRanks ?? _nineReverseRanks,
                tenDiscardRanks: tenDiscardRanks ?? _tenDiscardRanks,
                queenBomberRanks: queenBomberRanks ?? _queenBomberRanks,
                sandstormRanks: sandstormRanks ?? _sandstormRanks,
                ambulanceRanks: ambulanceRanks ?? _ambulanceRanks,
                cataclysmRanks: cataclysmRanks ?? _cataclysmRanks,
                fourStopRanks: fourStopRanks ?? _fourStopRanks,
                tenSealRanks: tenSealRanks ?? _tenSealRanks,
                sixBarrierRanks: sixBarrierRanks ?? _sixBarrierRanks,
                aceRotationRanks: aceRotationRanks ?? _aceRotationRanks,
                kingPickupRanks: kingPickupRanks ?? _kingPickupRanks,
                fourBlastRanks: fourBlastRanks ?? _fourBlastRanks,
                luckySevenRanks: luckySevenRanks ?? _luckySevenRanks,
                queenUnlockRanks: queenUnlockRanks ?? _queenUnlockRanks,
                jokerClaimRanks: jokerClaimRanks ?? _jokerClaimRanks,
                tenReturnRanks: tenReturnRanks ?? _tenReturnRanks,
                spadeThreeReturnCards: spadeThreeReturnCards ?? _spadeThreeReturnCards,
                sevenCounterCards: sevenCounterCards ?? _sevenCounterCards,
                fixedDealCards: fixedDealCards ?? _fixedDealCards,
                unexchangeableCards: unexchangeableCards ?? _unexchangeableCards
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
                (nameof(IsEvenDealEnabled), IsEvenDealEnabled),
                (nameof(FirstGameStart), FirstGameStart),
                (nameof(StartCard), StartCard),
                (nameof(NextGameStart), NextGameStart),
                (nameof(DaifugoExchangeCardCount), DaifugoExchangeCardCount),
                (nameof(FugoExchangeCardCount), FugoExchangeCardCount),
                (nameof(IsExchangeReceiveFirstEnabled), IsExchangeReceiveFirstEnabled),
                (nameof(IsReverseExchangeEnabled), IsReverseExchangeEnabled),
                (nameof(IsStairsEnabled), IsStairsEnabled),
                (nameof(IsPassLockoutEnabled), IsPassLockoutEnabled),
                (nameof(IsForcedPlayEnabled), IsForcedPlayEnabled),
                (nameof(FieldCount), FieldCount),
                (nameof(IsHandRotationEnabled), IsHandRotationEnabled),
                (nameof(IsParityFieldEnabled), IsParityFieldEnabled),
                (nameof(RandomRevolutionStepPercent), RandomRevolutionStepPercent),
                (nameof(IsEightCutEnabled), IsEightCutEnabled),
                (nameof(IsRevolutionEnabled), IsRevolutionEnabled),
                (nameof(IsStairsRevolutionEnabled), IsStairsRevolutionEnabled),
                (nameof(IsUprisingEnabled), IsUprisingEnabled),
                (nameof(IsSuitLockEnabled), IsSuitLockEnabled),
                (nameof(IsPartialSuitLockEnabled), IsPartialSuitLockEnabled),
                (nameof(IsColorLockEnabled), IsColorLockEnabled),
                (nameof(IsElevenBackEnabled), IsElevenBackEnabled),
                (nameof(IsSixReturnEnabled), IsSixReturnEnabled),
                (nameof(IsSpadeThreeReturnEnabled), IsSpadeThreeReturnEnabled),
                (nameof(IsDaifugoFallEnabled), IsDaifugoFallEnabled),
                (nameof(IsForbiddenFinishEnabled), IsForbiddenFinishEnabled),
                (nameof(IsFiveSkipEnabled), IsFiveSkipEnabled),
                (nameof(IsSevenPassEnabled), IsSevenPassEnabled),
                (nameof(IsNineReturnEnabled), IsNineReturnEnabled),
                (nameof(IsNineDemandEnabled), IsNineDemandEnabled),
                (nameof(IsPassAroundEnabled), IsPassAroundEnabled),
                (nameof(IsNineReverseEnabled), IsNineReverseEnabled),
                (nameof(IsTenDiscardEnabled), IsTenDiscardEnabled),
                (nameof(IsQueenBomberEnabled), IsQueenBomberEnabled),
                (nameof(IsNumberLockEnabled), IsNumberLockEnabled),
                (nameof(IsStepNumberLockEnabled), IsStepNumberLockEnabled),
                (nameof(StepNumberLockSteps), string.Join(" ", StepNumberLockSteps)),
                (nameof(IsGekokujoEnabled), IsGekokujoEnabled),
                (nameof(IsSandstormEnabled), IsSandstormEnabled),
                (nameof(IsAmbulanceEnabled), IsAmbulanceEnabled),
                (nameof(IsCataclysmEnabled), IsCataclysmEnabled),
                (nameof(IsEmperorEnabled), IsEmperorEnabled),
                (nameof(IsFourStopEnabled), IsFourStopEnabled),
                (nameof(IsSevenCounterEnabled), IsSevenCounterEnabled),
                (nameof(IsTenReturnEnabled), IsTenReturnEnabled),
                (nameof(IsTenSealEnabled), IsTenSealEnabled),
                (nameof(IsSixBarrierEnabled), IsSixBarrierEnabled),
                (nameof(IsAceRotationEnabled), IsAceRotationEnabled),
                (nameof(IsKingPickupEnabled), IsKingPickupEnabled),
                (nameof(IsFourBlastEnabled), IsFourBlastEnabled),
                (nameof(IsCardCountRankingEnabled), IsCardCountRankingEnabled),
                (nameof(IsDaifugoLeewayEnabled), IsDaifugoLeewayEnabled),
                (nameof(IsLuckySevenEnabled), IsLuckySevenEnabled),
                (nameof(IsAssassinationEnabled), IsAssassinationEnabled),
                (nameof(IsQueenUnlockEnabled), IsQueenUnlockEnabled),
                (nameof(IsJokerClaimEnabled), IsJokerClaimEnabled),
                (nameof(EightCutRanks), FormatRanks(EightCutRanks)),
                (nameof(ElevenBackRanks), FormatRanks(ElevenBackRanks)),
                (nameof(SixReturnRanks), FormatRanks(SixReturnRanks)),
                (nameof(FiveSkipRanks), FormatRanks(FiveSkipRanks)),
                (nameof(SevenPassRanks), FormatRanks(SevenPassRanks)),
                (nameof(NineReturnRanks), FormatRanks(NineReturnRanks)),
                (nameof(NineDemandRanks), FormatRanks(NineDemandRanks)),
                (nameof(PassAroundRanks), FormatRanks(PassAroundRanks)),
                (nameof(NineReverseRanks), FormatRanks(NineReverseRanks)),
                (nameof(TenDiscardRanks), FormatRanks(TenDiscardRanks)),
                (nameof(QueenBomberRanks), FormatRanks(QueenBomberRanks)),
                (nameof(SandstormRanks), FormatRanks(SandstormRanks)),
                (nameof(AmbulanceRanks), FormatRanks(AmbulanceRanks)),
                (nameof(CataclysmRanks), FormatRanks(CataclysmRanks)),
                (nameof(FourStopRanks), FormatRanks(FourStopRanks)),
                (nameof(TenSealRanks), FormatRanks(TenSealRanks)),
                (nameof(SixBarrierRanks), FormatRanks(SixBarrierRanks)),
                (nameof(AceRotationRanks), FormatRanks(AceRotationRanks)),
                (nameof(KingPickupRanks), FormatRanks(KingPickupRanks)),
                (nameof(FourBlastRanks), FormatRanks(FourBlastRanks)),
                (nameof(LuckySevenRanks), FormatRanks(LuckySevenRanks)),
                (nameof(QueenUnlockRanks), FormatRanks(QueenUnlockRanks)),
                (nameof(JokerClaimRanks), FormatRanks(JokerClaimRanks)),
                (nameof(TenReturnRanks), FormatRanks(TenReturnRanks)),
                (nameof(SpadeThreeReturnCards), FormatCards(SpadeThreeReturnCards)),
                (nameof(SevenCounterCards), FormatCards(SevenCounterCards)),
                (nameof(FixedDealCards), string.Join(" / ", FixedDealCards.Select(FormatCards))),
                (nameof(UnexchangeableCards), FormatCards(UnexchangeableCards)),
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
