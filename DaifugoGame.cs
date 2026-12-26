using System;
using System.Collections.Generic;
using System.Linq;

namespace Zizo.Daifugo
{
    // 1 ゲーム（配ってから全員の順位が決まるまで）の進行を管理する
    // 状態を読むプロパティ（手札・上がった順など）は読み取り専用で返す（書き換えはルールを通した操作でだけ行う）
    // プレイヤー番号は 0 〜 PlayerCount - 1 で、手番は番号の順（最後の次は 0）に回る
    public sealed class DaifugoGame
    {
        public const int NoPlayer = -1;
        public const int NoField = -1;

        private const int MaxRandomRevolutionPercent = 100;

        // 手札の回し渡しで、全員が渡す枚数
        private const int HandRotationCardCount = 1;

        private readonly List<List<Card>> _hands;
        private readonly bool[] _isFinished;
        private readonly List<int> _finishOrder = new List<int>();
        private readonly List<int> _forbiddenFinishPlayers = new List<int>();
        private readonly List<int> _retiredPlayers = new List<int>();

        // 反則上がり・リタイアで抜けたプレイヤー（抜けた順。先に抜けたプレイヤーから最下位になる）
        private readonly List<int> _droppedPlayers = new List<int>();
        private readonly List<int> _passedPlayers = new List<int>();
        private readonly List<Card> _playedCards = new List<Card>();
        private readonly List<DaifugoExchangeRequest> _pendingExchanges =
            new List<DaifugoExchangeRequest>();
        private readonly List<DaifugoExchangeRecord> _exchangeRecords =
            new List<DaifugoExchangeRecord>();
        private readonly List<DaifugoActionResult> _history = new List<DaifugoActionResult>();
        private readonly DaifugoField[] _fields;

        // 手札の回し渡しで渡すカードと、勝手に革命が起きるかを決める乱数（どちらも無効なら使わない。null のこともある）
        private readonly IRandomSource _random;
        private int _consecutivePassCount;
        private int _startPlayerAfterExchange = NoPlayer;

        // 大富豪の余裕で、最初の手番で必ずパスするプレイヤー（いない・パスし終わったら NoPlayer）
        private int _leewayPlayer = NoPlayer;

        // カード交換の後に、このカードを持っているプレイヤーから始める（なければ null）
        private Card? _startCardAfterExchange;

        // 最初の手番を決めるカードを複数のプレイヤーが持っている時に、探し始めるプレイヤー
        private int _startTieBreakPlayer;

        // カードを出した後、選ぶのを待っている間の、手番の続き（なければ null）
        private PendingTurn _pendingTurn;

        // 4 爆破で、場が流れた後にカードを捨てるプレイヤーと、捨てる枚数・場の番号（場が流れた順。手番を終える時に 1 人ずつ選ぶ）
        private readonly List<(int Player, int Count, int Field)> _pendingBlasts =
            new List<(int Player, int Count, int Field)>();

        public int PlayerCount => _hands.Count;

        // このゲームのルール設定
        public DaifugoRuleSettings Settings { get; }

        public DaifugoPhase Phase { get; private set; }

        // 手番のプレイヤー（Playing 以外は NoPlayer）
        public int CurrentPlayer { get; private set; } = NoPlayer;

        // カードを出す場（番号順。数は DaifugoRuleSettings.FieldCount）
        public IReadOnlyList<DaifugoField> Fields => Array.AsReadOnly(_fields);

        // 革命中か（カードの強さが逆になっている）。場が流れても続き、ゲームが終わるまで続く。場が複数ある時は、全ての場に効く
        public bool IsRevolution { get; private set; }

        // 次にカードを出した時に、勝手に革命が起きる確率（%）。0 から始まり、手番が進むたびに上がって、起きたら 0 に戻る
        // （上げ幅は DaifugoRuleSettings.RandomRevolutionStepPercent。無効なら 0 のまま）
        public int RandomRevolutionPercent { get; private set; }

        // 以下の IsSixBarrier までと PlayContext は、最初の場（Fields[0]）の状態。場が 1 つの時に使う（複数ある時は Fields と GetPlayContext() を使う）

        // 場に出ているカード（場が空なら null）
        public CardPlay FieldPlay => _fields[0].Play;

        // 場に最後にカードを出したプレイヤー（場が空なら NoPlayer）
        public int FieldPlayer => _fields[0].Player;

        // 11 バック中か（場が流れるまで、カードの強さが逆になっている）
        public bool IsElevenBack => _fields[0].IsElevenBack;

        // 今、カードの強さが逆になっているか（革命と 11 バックが両方起きていると、元に戻る）
        public bool IsStrengthReversed => IsRevolution != IsElevenBack;

        // 縛られているスート（縛られていなければ空）。場が流れると解除される
        public IReadOnlyList<CardSuit> LockedSuits => _fields[0].LockedSuits;

        public bool IsSuitLocked => LockedSuits.Count > 0;

        // 色縛りで縛られている色の組み合わせ（縛られていなければ空）。場が流れると解除される
        public IReadOnlyList<CardColor> LockedColors => _fields[0].LockedColors;

        public bool IsColorLocked => LockedColors.Count > 0;

        // 数字縛りで、場の手が表す数字（縛られていなければ null）。場が流れると解除される
        public CardRank? LockedRank => _fields[0].LockedRank;

        // 数字縛りの差（次に出せるのは、LockedRank よりこの差だけ強い数字。縛られていなければ 0）
        // 数字縛りは 1、差の数字縛りは DaifugoRuleSettings.StepNumberLockSteps のうち、縛りになった時の差
        public int LockedRankStep => _fields[0].LockedRankStep;

        public bool IsNumberLocked => LockedRank != null;

        // 10 封じ中か（場が流れるまで、一番強い数字（強さが逆の時は一番弱い数字）とジョーカーを含む手を出せない）
        public bool IsTenSealed => _fields[0].IsTenSealed;

        // 6 バリア中か（場が流れるまで、出した手の特殊カードの効果が起きない）
        public bool IsSixBarrier => _fields[0].IsSixBarrier;

        // 偶奇場（DaifugoRuleSettings.IsParityFieldEnabled）で、今の場に出せるカードが奇数か偶数か。場が流れるたびに入れ替わる
        // 偶奇場でない時と、ゲームが終わった後は null
        public DaifugoParity? FieldParity { get; private set; }

        // 9 リバースで、手番の回る向きが逆になっているか（番号の大きい順に回る）。場が流れると元に戻る
        public bool IsTurnOrderReversed { get; private set; }

        // カードを出した後に、選ぶのを待っていること（7 渡し・9 戻し・10 捨て・Q ボンバー・K 牧師・4 止め / 7 カウンター・4 爆破。なければ null）
        // 選ぶまで Play() / Pass() はできず、GiveCards() / ReturnCards() / DiscardCards() / BombRanks() / DemandCards() / PassAroundCards() / CounterEightCut() / BlastCards()（または ResolveChoice()）で選ぶ
        // 選ぶのは PendingChoice.Player（4 止め / 7 カウンターでは、手番のプレイヤー（CurrentPlayer）と違う）
        // 4 爆破は、場が流れた後に、場を取ったプレイヤーが選ぶ（カードを出した時だけでなく、パスした結果でも待つことがある）
        public DaifugoPendingChoice PendingChoice { get; private set; }

        // 今の場の状況（DaifugoRules で出せるかを判定する時に渡す）
        public DaifugoPlayContext PlayContext => GetPlayContext(0);

        // 場が流れてからパスしたプレイヤー（パスした順。パスの後に出したプレイヤーは除く）。場が流れると空になる
        // DaifugoRuleSettings.IsPassLockoutEnabled の場合、ここにいるプレイヤーには場が流れるまで手番が回らない
        // 場が複数ある時は、パスしても次の手番でまた出せるので、いつも空
        public IReadOnlyList<int> PassedPlayers => _passedPlayers.AsReadOnly();

        // 上がった順のプレイヤー番号（先頭が 1 位）
        public IReadOnlyList<int> FinishOrder => _finishOrder.AsReadOnly();

        // このゲームで場に出たカード（出した順）。CPU が残りのカードを数える時などに使う
        // K 拾いで手札に戻ったカードは除く
        public IReadOnlyList<Card> PlayedCards => _playedCards.AsReadOnly();

        // 前のゲームの結果（1 ゲーム目は null）
        public DaifugoGameResult PreviousResult { get; }

        // 都落ちしたプレイヤー（いなければ NoPlayer）。上がった扱いで手番は回らず、ゲームが終わると最下位になる
        public int FallenPlayer { get; private set; } = NoPlayer;

        // 反則上がり（禁止のカードで上がった）したプレイヤー（反則した順）。上がった扱いで手番は回らず、
        // ゲームが終わると、先に反則したプレイヤーから最下位・その 1 つ上…の順位になる（都落ちしたプレイヤーより下）
        public IReadOnlyList<int> ForbiddenFinishPlayers => _forbiddenFinishPlayers.AsReadOnly();

        // リタイアしたプレイヤー（リタイアした順）。手札は残したまま抜けて、手番は回らない。順位の付け方は反則上がりと同じ
        // （反則上がりとリタイアの両方がある場合は、合わせて先に抜けたプレイヤーから最下位になる）
        public IReadOnlyList<int> RetiredPlayers => _retiredPlayers.AsReadOnly();

        // カード交換で、まだ渡していない分
        public IReadOnlyList<DaifugoExchangeRequest> PendingExchanges =>
            _pendingExchanges.AsReadOnly();

        // カード交換で渡したカード（渡した順。まだ交換していない分は含まない）
        public IReadOnlyList<DaifugoExchangeRecord> ExchangeRecords =>
            _exchangeRecords.AsReadOnly();

        // 天変地異で、カード交換の代わりに大貧民と大富豪の手札を全て入れ替えたか
        // 入れ替えたカードは ExchangeRecords に入る（大貧民 → 大富豪、大富豪 → 大貧民の順）
        public bool IsCataclysm { get; private set; }

        // このゲームで行われた操作の結果（Play / Pass / GiveCards / ReturnCards / DiscardCards / BombRanks / DemandCards / PassAroundCards / CounterEightCut / BlastCards / ResolveChoice / Retire の戻り値。行われた順）
        // カード交換（ExchangeRecords）は含まない。他のプレイヤーに見せる場合は DaifugoPlayerView.History を使う
        public IReadOnlyList<DaifugoActionResult> History => _history.AsReadOnly();

        private DaifugoGame(
            List<List<Card>> hands,
            DaifugoRuleSettings settings,
            DaifugoGameResult previousResult,
            IRandomSource random
        )
        {
            if (random == null && RequiresRandom(settings))
            {
                throw new ArgumentNullException(nameof(random));
            }

            _random = random;
            _hands = hands;
            Settings = settings;
            _isFinished = new bool[hands.Count];
            _fields = Enumerable
                .Range(0, settings.FieldCount)
                .Select(_ => new DaifugoField())
                .ToArray();
            FieldParity = settings.IsParityFieldEnabled ? DaifugoParity.Odd : (DaifugoParity?)null;
            PreviousResult = previousResult;
            foreach (List<Card> hand in _hands)
            {
                hand.Sort(Card.CompareByStrength);
            }
        }

        // ゲームの途中で乱数を使う設定か
        private static bool RequiresRandom(DaifugoRuleSettings settings)
        {
            return settings.IsHandRotationEnabled
                || settings.IsAceRotationEnabled
                || settings.IsKingPickupEnabled
                || settings.RandomRevolutionStepPercent > 0;
        }

        // 複製（Clone() 用）。手札・場・履歴など、全ての状態を写す（中身を変えない型は同じものを使う）
        private DaifugoGame(DaifugoGame source)
        {
            _hands = source._hands.Select(hand => hand.ToList()).ToList();
            _isFinished = (bool[])source._isFinished.Clone();
            _finishOrder.AddRange(source._finishOrder);
            _forbiddenFinishPlayers.AddRange(source._forbiddenFinishPlayers);
            _retiredPlayers.AddRange(source._retiredPlayers);
            _droppedPlayers.AddRange(source._droppedPlayers);
            _passedPlayers.AddRange(source._passedPlayers);
            _playedCards.AddRange(source._playedCards);
            _pendingExchanges.AddRange(source._pendingExchanges);
            _exchangeRecords.AddRange(source._exchangeRecords);
            _history.AddRange(source._history);
            _fields = source._fields.Select(field => field.Clone()).ToArray();
            _random = source._random;
            _consecutivePassCount = source._consecutivePassCount;
            _startPlayerAfterExchange = source._startPlayerAfterExchange;
            _leewayPlayer = source._leewayPlayer;
            _startCardAfterExchange = source._startCardAfterExchange;
            _startTieBreakPlayer = source._startTieBreakPlayer;
            _pendingTurn = source._pendingTurn?.Clone();
            _pendingBlasts.AddRange(source._pendingBlasts);
            Settings = source.Settings;
            Phase = source.Phase;
            CurrentPlayer = source.CurrentPlayer;
            IsRevolution = source.IsRevolution;
            RandomRevolutionPercent = source.RandomRevolutionPercent;
            IsTurnOrderReversed = source.IsTurnOrderReversed;
            FieldParity = source.FieldParity;
            PendingChoice = source.PendingChoice;
            PreviousResult = source.PreviousResult;
            FallenPlayer = source.FallenPlayer;
            IsCataclysm = source.IsCataclysm;
        }

        // 今の状態をそのまま写した、別のゲームを作る。複製を進めても元のゲームは変わらない
        // 先読み（手を試す）や、待った（操作の前に複製しておき、戻す時に使う）などに使う
        // 乱数源（IRandomSource）は元のゲームと同じものを使うので、手札の回し渡しで渡すカードや、勝手に革命が起きるかは、元のゲームと同じになるとは限らない
        public DaifugoGame Clone()
        {
            return new DaifugoGame(this);
        }

        // 1 ゲーム目を始める。シャッフルして全員に配り、♦3 を持っているプレイヤーから始める
        // 人数以外は既定値（DaifugoRuleSettings.Default と同じ）
        public static DaifugoGame StartFirstGame(int playerCount, IRandomSource random)
        {
            ValidatePlayerCount(playerCount);
            return StartFirstGame(
                DaifugoRuleSettings.Default.With(playerCount: playerCount),
                random
            );
        }

        // ルール設定を指定して 1 ゲーム目を始める。最初の手番は DaifugoRuleSettings.FirstGameStart で決める
        // 最初の手番を決めるカードを誰も持っていない場合（山札にない・配られなかった）は、一番弱いカードを持っているプレイヤーから始める
        // 同じカードを複数のプレイヤーが持っている場合（同じカードが山札に複数ある）は、その中からランダムに決める
        public static DaifugoGame StartFirstGame(DaifugoRuleSettings settings, IRandomSource random)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            List<List<Card>> hands = Deal(settings, random);
            var game = new DaifugoGame(hands, settings, previousResult: null, random);
            Card? startCard = GetStartCard(settings);
            if (startCard == null)
            {
                game.StartPlaying(random.Next(game.PlayerCount));
                return game;
            }

            game.DecideStartTieBreak(startCard.Value, random);
            game.StartPlaying(game.FindStartCardHolder(startCard.Value));
            return game;
        }

        // 最初の手番を決めるカード（カードで決めない場合は null）
        private static Card? GetStartCard(DaifugoRuleSettings settings)
        {
            switch (settings.FirstGameStart)
            {
                case DaifugoFirstGameStart.StartCardHolder:
                    return settings.StartCard;
                case DaifugoFirstGameStart.Random:
                    return null;
                default:
                    throw new InvalidOperationException(
                        $"Invalid first game start: {settings.FirstGameStart}"
                    );
            }
        }

        // 2 ゲーム目以降を始める。シャッフルして全員に配り、前のゲームの身分でカード交換をする
        // 身分が上のプレイヤーが、元の手札から渡すカードを GiveExchangeCards() で選ぶと、身分が下のプレイヤーの強いカードと同時に交換する
        // （DaifugoRuleSettings.IsExchangeReceiveFirstEnabled なら、ここで先に強いカードを受け取り、その後に選ぶ）
        // DaifugoRuleSettings.IsReverseExchangeEnabled なら、身分の上下を逆にして交換する（身分が下のプレイヤーが選び、上のプレイヤーが強いカードを渡す）
        // 天変地異が起きた場合は、カード交換をせずに Playing になる（IsCataclysm）
        // 交換が全て終わったら、DaifugoRuleSettings.NextGameStart で決めたプレイヤー（既定は大貧民）から始める
        // 交換する枚数は DaifugoRuleSettings.DaifugoExchangeCardCount / FugoExchangeCardCount（0 ならその身分どうしは交換しない）
        // 設定の人数は、前のゲームの人数と同じにする（前のゲームと同じ設定で続ける場合は、前のゲームの Settings を渡す）
        public static DaifugoGame StartNextGame(
            DaifugoGameResult previousResult,
            DaifugoRuleSettings settings,
            IRandomSource random
        )
        {
            if (previousResult == null)
            {
                throw new ArgumentNullException(nameof(previousResult));
            }

            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            if (settings.PlayerCount != previousResult.PlayerCount)
            {
                throw new ArgumentException(
                    $"Player count differs from the previous game (previous game: {previousResult.PlayerCount}, settings: {settings.PlayerCount})",
                    nameof(settings)
                );
            }

            List<List<Card>> hands = Deal(settings, random);
            var game = new DaifugoGame(hands, settings, previousResult, random);
            game.StartExchange(random);
            return game;
        }

        // 配る手札を指定して始める（テストやデバッグ用）。カード交換はしない。ルールは DaifugoRuleSettings.Default
        public static DaifugoGame FromHands(
            IReadOnlyList<IReadOnlyList<Card>> hands,
            int startPlayer
        )
        {
            return FromHands(hands, startPlayer, settings: null);
        }

        // ルール設定を指定して、配る手札を指定して始める（テストやデバッグ用）。カード交換はしない
        // 設定の人数は使わず、手札の数になる（それ以外の設定はそのまま使う）
        // 山札・あり得るカードも設定のまま（CPU はあり得るカードから他のプレイヤーの手札を推測する。手札と合っているかは確かめない）
        // settings が null の場合は DaifugoRuleSettings.Default を使う
        // previousResult を渡すと、前のゲームの結果として使う（都落ちの判定など。カード交換はしない）
        // random は、手札の回し渡し（DaifugoRuleSettings.IsHandRotationEnabled）・A 回し（IsAceRotationEnabled）・K 拾い（IsKingPickupEnabled）・勝手に革命（RandomRevolutionStepPercent）のどれかが有効な時だけ必要
        public static DaifugoGame FromHands(
            IReadOnlyList<IReadOnlyList<Card>> hands,
            int startPlayer,
            DaifugoRuleSettings settings,
            DaifugoGameResult previousResult = null,
            IRandomSource random = null
        )
        {
            if (hands == null)
            {
                throw new ArgumentNullException(nameof(hands));
            }

            if (previousResult != null && previousResult.PlayerCount != hands.Count)
            {
                throw new ArgumentException(
                    $"Player count differs from the previous game (previous game: {previousResult.PlayerCount}, hands: {hands.Count})",
                    nameof(previousResult)
                );
            }

            ValidatePlayerCount(hands.Count);
            if (startPlayer < 0 || startPlayer >= hands.Count)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(startPlayer),
                    startPlayer,
                    "Player index is out of range"
                );
            }

            var game = new DaifugoGame(
                hands.Select(hand => hand.ToList()).ToList(),
                (settings ?? DaifugoRuleSettings.Default).With(playerCount: hands.Count),
                previousResult,
                random
            );
            game.StartPlaying(startPlayer);
            return game;
        }

        // field 番の場の今の状況（DaifugoRules で出せるかを判定する時に渡す）
        public DaifugoPlayContext GetPlayContext(int field)
        {
            ValidateField(field);
            DaifugoField state = _fields[field];
            return new DaifugoPlayContext(
                Settings,
                state.Play,
                IsRevolution != state.IsElevenBack,
                state.LockedSuits,
                state.LockedRank,
                state.LockedRankStep,
                FieldParity,
                state.IsTenSealed,
                state.IsSixBarrier,
                state.LockedColors
            );
        }

        // プレイヤーの手札（弱い順）
        public IReadOnlyList<Card> GetHand(int player)
        {
            ValidatePlayer(player);
            return _hands[player].AsReadOnly();
        }

        // プレイヤーの手札を cards に差し替える（テストやデバッグ用。チートや、途中の局面を作る場合など）
        // 手番・場などの他の状態は変えない。山札・あり得るカードと合っているかは確かめない
        // 上がったプレイヤーの手札は差し替えられない（InvalidOperationException）。cards が空の場合は ArgumentException
        public void SetHand(int player, IReadOnlyList<Card> cards)
        {
            ValidatePlayer(player);
            if (cards == null)
            {
                throw new ArgumentNullException(nameof(cards));
            }

            if (cards.Count == 0)
            {
                throw new ArgumentException("Hand must not be empty", nameof(cards));
            }

            if (_isFinished[player])
            {
                throw new InvalidOperationException($"Player {player} has already finished");
            }

            _hands[player].Clear();
            _hands[player].AddRange(cards);
            _hands[player].Sort(Card.CompareByStrength);
        }

        // 手番を player に変える（テストやデバッグ用。チートで好きなプレイヤーから始める場合など）
        // 場・パスしたプレイヤーなどの他の状態は変えない
        // Playing でない場合・選ぶのを待っている場合（PendingChoice）・上がったプレイヤーの場合は InvalidOperationException
        public void SetCurrentPlayer(int player)
        {
            ValidatePlayer(player);
            if (Phase != DaifugoPhase.Playing)
            {
                throw new InvalidOperationException("Game is not in the playing phase");
            }

            if (PendingChoice != null)
            {
                throw new InvalidOperationException("A pending choice must be resolved first");
            }

            if (_isFinished[player])
            {
                throw new InvalidOperationException($"Player {player} has already finished");
            }

            CurrentPlayer = player;
        }

        // 上がったか（都落ち・反則上がり・リタイアで抜けたプレイヤーも true）
        public bool IsFinished(int player)
        {
            ValidatePlayer(player);
            return _isFinished[player];
        }

        // まだ上がっていないプレイヤーの数
        public int ActivePlayerCount => _isFinished.Count(isFinished => !isFinished);

        // ゲームの結果（Finished になる前は null）
        public DaifugoGameResult GetResult()
        {
            return Phase == DaifugoPhase.Finished ? new DaifugoGameResult(_finishOrder) : null;
        }

        // プレイヤーが今、field 番の場に出せる手（手番でない・選ぶのを待っている場合は空）
        // 場が複数ある時、自分が最後に出した場には重ねられない（8 切りなどで続けて出す時に、もう一方の場に自分のカードが残っていることがある）
        public IReadOnlyList<CardPlay> GetLegalPlays(int player, int field = 0)
        {
            ValidatePlayer(player);
            ValidateField(field);
            if (!CanPlayOn(player, field))
            {
                return new List<CardPlay>();
            }

            return DaifugoRules.GetLegalPlays(_hands[player], GetPlayContext(field));
        }

        // 禁止上がりが有効で、play を出すと禁止のカードで上がる（反則上がりになる）か
        public bool IsForbiddenFinish(int player, CardPlay play, int field = 0)
        {
            ValidatePlayer(player);
            if (play == null)
            {
                throw new ArgumentNullException(nameof(play));
            }

            return play.Count == _hands[player].Count
                && DaifugoRules.IsForbiddenFinishPlay(play, GetPlayContext(field));
        }

        // 禁止上がりが有効で、play を field 番の場に出すと残りの手札が禁止のカードだけになる（後で反則上がりになる）か
        // 11 バックは場が流れると戻るので、革命の状態だけで判定する
        // ラッキーセブンになる手は、残りの手札を捨てて上がるので false
        public bool LeavesOnlyForbiddenCards(int player, CardPlay play, int field = 0)
        {
            ValidatePlayer(player);
            ValidateField(field);
            DaifugoRuleSettings effectSettings = _fields[field].IsSixBarrier
                ? Settings.WithoutPlayEffects()
                : Settings;
            if (play != null && DaifugoRules.CausesLuckySeven(play, effectSettings))
            {
                return false;
            }

            return DaifugoRules.LeavesOnlyForbiddenCards(
                _hands[player],
                play,
                IsRevolution,
                Settings
            );
        }

        // 選んだカードを今出せる場合は、その出し方を返す（出せない場合は null）
        // 出し方が複数ある場合は FindPlays() の先頭（Group を優先し、今の強さの向きで一番強いもの）
        public CardPlay FindPlay(int player, IReadOnlyList<Card> cards, int field = 0)
        {
            return FindPlays(player, cards, field).FirstOrDefault();
        }

        // 選んだカードを今出せる出し方を全て返す（出せない場合は空。並び順は DaifugoRules.FindPlays() と同じ）
        // ジョーカーの補い方が違うものは別の出し方になるので、プレイヤーに補い方を選ばせる場合に使う
        public IReadOnlyList<CardPlay> FindPlays(
            int player,
            IReadOnlyList<Card> cards,
            int field = 0
        )
        {
            ValidatePlayer(player);
            ValidateField(field);
            if (
                !CanPlayOn(player, field)
                || cards == null
                || cards.Count == 0
                || !DaifugoRules.ContainsAll(_hands[player], cards)
            )
            {
                return Array.Empty<CardPlay>();
            }

            return DaifugoRules.FindPlays(cards, GetPlayContext(field));
        }

        // パスできるか（自分の手番で、場にカードが出ている時だけ。場が空の時は必ず出す。場が複数ある時は、全て空の時だけ必ず出す）
        // 偶奇場では、場が空でも、出せる手が 1 つもない時はパスできる（反則上がりになる手しかない時は、出さなければならない）
        // パス禁止（DaifugoRuleSettings.IsForcedPlayEnabled）の場合は、反則上がりにならずに出せる手がない時だけ
        // 大富豪の余裕で必ずパスする手番（IsPassRequired()）は、場が空でもパスできる
        public bool CanPass(int player)
        {
            ValidatePlayer(player);
            if (!CanAct(player))
            {
                return false;
            }

            if (IsPassRequired(player))
            {
                return true;
            }

            if (_fields.All(field => field.IsEmpty))
            {
                return FieldParity != null && GetLegalPlays(player).Count == 0;
            }

            return !Settings.IsForcedPlayEnabled
                || Enumerable
                    .Range(0, _fields.Length)
                    .All(field =>
                        GetLegalPlays(player, field)
                            .All(play => IsForbiddenFinish(player, play, field))
                    );
        }

        // 大富豪の余裕で、player がまだ最初の手番を終えていないか（true なら、手番が来ても出せる手はなく、パスするしかない）
        public bool IsPassRequired(int player)
        {
            ValidatePlayer(player);
            return player == _leewayPlayer;
        }

        // カードを field 番の場に出す。出せない場合は InvalidOperationException
        public DaifugoActionResult Play(int player, IReadOnlyList<Card> cards, int field = 0)
        {
            CardPlay play = FindPlay(player, cards, field);
            if (play == null)
            {
                throw new InvalidOperationException(
                    $"Player {player} cannot play these cards: {CardNotation.Format(cards ?? Array.Empty<Card>())}"
                );
            }

            return Play(player, play, field);
        }

        // GetLegalPlays() / FindPlay() で得た出し方でカードを出す。出せない場合は InvalidOperationException
        // 禁止のカードで上がった場合（反則上がり）は、上がりと認めず、抜けてゲームの最後に最下位側の順位になる
        // 7 渡し・9 戻し・10 捨て・Q ボンバーが起きた場合は、結果の PendingChoice で選ぶことを返し、選び終わるまで手番は進まない
        // 8 切りを 4 止め・10 返し・7 カウンターで返せるプレイヤーがいる場合も、そのプレイヤーが選び終わるまで手番は進まない（7 渡しなどの後に選ぶ）
        public DaifugoActionResult Play(int player, CardPlay play, int field = 0)
        {
            ValidatePlayer(player);
            ValidateField(field);
            if (play == null)
            {
                throw new ArgumentNullException(nameof(play));
            }

            if (!CanAct(player))
            {
                throw new InvalidOperationException(
                    PendingChoice != null
                        ? $"Waiting for player {PendingChoice.Player} to choose: {PendingChoice}"
                        : $"It is not player {player}'s turn"
                );
            }

            DaifugoField state = _fields[field];
            DaifugoPlayContext context = GetPlayContext(field);
            if (
                !CanPlayOn(player, field)
                || !DaifugoRules.ContainsAll(_hands[player], play.Cards)
                || !DaifugoRules.CanBeat(play, context)
            )
            {
                throw new InvalidOperationException($"Player {player} cannot play {play}");
            }

            // 反則上がりは、出す前の場と強さで判定する
            bool isForbiddenFinish = IsForbiddenFinish(player, play, field);

            foreach (Card card in play.Cards)
            {
                _hands[player].Remove(card);
            }

            // 起きたこと（起きた順）
            var events = new List<DaifugoActionEvent>();

            // 6 バリア中は、特殊カードの効果のルールを全てなしにした設定で効果を判定する（縛り・数字縛り・勝手に革命は起きる）
            DaifugoRuleSettings effectSettings = state.IsSixBarrier
                ? Settings.WithoutPlayEffects()
                : Settings;

            // スペ 3 返し・縛り・場が流れるかは、場に出ている手と比べるので、場を入れ替える前に判定する
            bool isSpadeThreeReturn = DaifugoRules.CausesSpadeThreeReturn(
                play,
                state.Play,
                effectSettings
            );
            bool isAssassination = DaifugoRules.CausesAssassination(play, context);
            bool clearsField = DaifugoRules.CausesFieldClear(play, state.Play, effectSettings);
            bool clearsFieldWithoutEightCut = DaifugoRules.CausesFieldClearWithoutEightCut(
                play,
                state.Play,
                effectSettings
            );
            bool wasLocked =
                state.LockedSuits.Count > 0
                || state.LockedColors.Count > 0
                || state.LockedRank != null;
            if (DaifugoRules.HasSuitLock(Settings) && state.LockedSuits.Count == 0)
            {
                state.SetLockedSuits(DaifugoRules.GetNewSuitLock(play, context));
                if (state.LockedSuits.Count > 0)
                {
                    events.Add(DaifugoActionEvent.SuitLockStarted);
                }
            }

            // 色縛りは、スートで縛られていない時だけ始まる（スートの縛りの方が厳しいので、同時には縛らない）
            if (
                Settings.IsColorLockEnabled
                && state.LockedColors.Count == 0
                && state.LockedSuits.Count == 0
            )
            {
                state.SetLockedColors(DaifugoRules.GetNewColorLock(play, context));
                if (state.LockedColors.Count > 0)
                {
                    events.Add(DaifugoActionEvent.ColorLockStarted);
                }
            }

            // 数字縛り中は、出した手の数字（ジョーカーだけの手は、縛られた数字から差だけ強い数字）で縛り直す（差は変わらない）
            // ジョーカーだけの手で、差だけ強い数字がない（2 で縛られている時など）場合は、縛られた数字のまま
            if (state.LockedRank != null)
            {
                state.LockedRank = play.IsJokerOnly
                    ? DaifugoRules.GetNextRank(
                        state.LockedRank.Value,
                        context.IsStrengthReversed,
                        state.LockedRankStep
                    ) ?? state.LockedRank
                    : play.LowestRank;
            }
            else
            {
                // 数字縛りと差の数字縛り（差に 1 を含む場合）の両方に当てはまる時は、数字縛りとして扱う
                if (Settings.IsNumberLockEnabled)
                {
                    StartNumberLock(
                        state,
                        play,
                        context,
                        DaifugoRules.NumberLockStep,
                        DaifugoActionEvent.NumberLockStarted,
                        events
                    );
                }

                if (Settings.IsStepNumberLockEnabled && state.LockedRank == null)
                {
                    // 場の手との差は 1 つに決まるので、縛りになる差は多くても 1 つ
                    foreach (int step in Settings.StepNumberLockSteps)
                    {
                        StartNumberLock(
                            state,
                            play,
                            context,
                            step,
                            DaifugoActionEvent.StepNumberLockStarted,
                            events
                        );
                    }
                }
            }

            // Q 解き: 出した後は縛りがなくなる（この手で新しく縛りになる場合も、縛りにしない）
            if (DaifugoRules.CausesQueenUnlock(play, effectSettings))
            {
                state.SetLockedSuits(Array.Empty<CardSuit>());
                state.SetLockedColors(Array.Empty<CardColor>());
                state.LockedRank = null;
                state.LockedRankStep = 0;
                events.RemoveAll(IsLockStartEvent);
                if (wasLocked)
                {
                    events.Add(DaifugoActionEvent.QueenUnlock);
                }
            }

            _playedCards.AddRange(play.Cards);
            state.Play = play;
            state.AddCards(play.Cards);
            state.Player = player;
            state.FourBlastCount = DaifugoRules.GetFourBlastCardCount(play, effectSettings);
            _consecutivePassCount = 0;
            _passedPlayers.Remove(player);

            if (isSpadeThreeReturn)
            {
                events.Add(DaifugoActionEvent.SpadeThreeReturn);
            }

            if (isAssassination)
            {
                events.Add(DaifugoActionEvent.Assassination);
            }

            if (DaifugoRules.CausesEightCut(play, effectSettings))
            {
                events.Add(DaifugoActionEvent.EightCut);
            }

            if (DaifugoRules.CausesSandstorm(play, effectSettings))
            {
                events.Add(DaifugoActionEvent.Sandstorm);
            }

            if (DaifugoRules.CausesAmbulance(play, effectSettings))
            {
                events.Add(DaifugoActionEvent.Ambulance);
            }

            // 革命・一揆は、出した手そのものは革命前の強さで判定し、出した後から強さが逆になる
            if (DaifugoRules.CausesRevolution(play, effectSettings))
            {
                IsRevolution = !IsRevolution;
                events.Add(DaifugoActionEvent.RevolutionToggled);
            }
            else if (
                DaifugoRules.CausesUprising(play, effectSettings, PreviousResult?.Titles[player])
            )
            {
                IsRevolution = !IsRevolution;
                events.Add(DaifugoActionEvent.Uprising);
            }

            // 勝手に革命は、出したカードに関係なく起きる（出したカードの革命と同時に起きたら、元に戻る）
            if (RollRandomRevolution())
            {
                IsRevolution = !IsRevolution;
                events.Add(DaifugoActionEvent.RandomRevolution);
            }

            // 11 バックも、出した後から場が流れるまで強さが逆になる（11 バック中に J を出しても変わらない）
            // 6 戻し: 11 バック中に 6 を含む手を出すと、出した後から 11 バックが終わる（J と 6 を両方含む手でも終わる）
            if (state.IsElevenBack)
            {
                if (DaifugoRules.CausesSixReturn(play, effectSettings))
                {
                    state.IsElevenBack = false;
                    events.Add(DaifugoActionEvent.SixReturn);
                }
            }
            else if (DaifugoRules.CausesElevenBack(play, effectSettings))
            {
                state.IsElevenBack = true;
                events.Add(DaifugoActionEvent.ElevenBackStarted);
            }

            // 10 封じも、出した後から場が流れるまで続く（10 封じ中に 10 を出しても変わらない）
            if (!state.IsTenSealed && DaifugoRules.CausesTenSeal(play, effectSettings))
            {
                state.IsTenSealed = true;
                events.Add(DaifugoActionEvent.TenSealStarted);
            }

            // 6 バリアも、出した後から場が流れるまで続く（6 バリア中に 6 を出しても変わらない）
            if (!state.IsSixBarrier && DaifugoRules.CausesSixBarrier(play, Settings))
            {
                state.IsSixBarrier = true;
                events.Add(DaifugoActionEvent.SixBarrierStarted);
            }

            // 9 リバースは、出した後から場が流れるまで手番の回る向きが逆になる（もう一度出すと元に戻る）
            if (
                effectSettings.IsNineReverseEnabled
                && DaifugoRules.GetRankCount(play, Settings.NineReverseRanks) > 0
            )
            {
                IsTurnOrderReversed = !IsTurnOrderReversed;
                events.Add(DaifugoActionEvent.NineReverse);
            }

            // 8 切りなどで場が流れる場合、同時に始まった縛り・数字縛り・11 バック（6 戻し）・10 封じ・6 バリアは起きなかったことにする
            // （7 渡しなどで選ぶのを待つ場合も、先に除いておく。7 カウンターで場が流れなくなった時のために、除いたものを覚えておく）
            List<DaifugoActionEvent> removedFieldStartEvents = clearsField
                ? RemoveFieldStartEvents(events)
                : new List<DaifugoActionEvent>();

            // ラッキーセブン: 残りの手札を全て捨てる（手札がなくなるので、この後の 7 渡しなどは起きず、手番の終わりで上がる）
            List<Card> discardedHandCards = null;
            if (DaifugoRules.CausesLuckySeven(play, effectSettings))
            {
                discardedHandCards = _hands[player].ToList();
                _hands[player].Clear();
                _playedCards.AddRange(discardedHandCards);
                events.Add(DaifugoActionEvent.LuckySeven);
            }

            var turn = new PendingTurn(
                player,
                field,
                play,
                isForbiddenFinish,
                clearsField,
                clearsFieldWithoutEightCut,
                fiveSkipCount: effectSettings.IsFiveSkipEnabled
                    ? DaifugoRules.GetRankCount(play, Settings.FiveSkipRanks)
                    : 0,
                aceRotationCount: DaifugoRules.GetAceRotationCardCount(play, effectSettings),
                kingPickupCount: DaifugoRules.GetKingPickupCardCount(play, effectSettings),
                jokerClaimCount: DaifugoRules.GetJokerClaimCardCount(play, effectSettings),
                passAroundCount: DaifugoRules.GetPassAroundCardCount(play, effectSettings),
                removedFieldStartEvents
            );

            // 7 渡し・9 戻し・10 捨て・Q ボンバー・9 もらいは、手札が残っている時だけ、この順に選ぶ
            if (_hands[player].Count > 0)
            {
                AddChoice(
                    turn,
                    DaifugoChoiceKind.GiveCards,
                    effectSettings.IsSevenPassEnabled,
                    play,
                    Settings.SevenPassRanks,
                    events,
                    DaifugoActionEvent.SevenPass
                );
                AddChoice(
                    turn,
                    DaifugoChoiceKind.ReturnCards,
                    effectSettings.IsNineReturnEnabled,
                    play,
                    Settings.NineReturnRanks,
                    events,
                    DaifugoActionEvent.NineReturn
                );
                AddChoice(
                    turn,
                    DaifugoChoiceKind.DiscardCards,
                    effectSettings.IsTenDiscardEnabled,
                    play,
                    Settings.TenDiscardRanks,
                    events,
                    DaifugoActionEvent.TenDiscard
                );
                AddChoice(
                    turn,
                    DaifugoChoiceKind.BombRanks,
                    effectSettings.IsQueenBomberEnabled,
                    play,
                    Settings.QueenBomberRanks,
                    events,
                    DaifugoActionEvent.QueenBomber
                );
                AddChoice(
                    turn,
                    DaifugoChoiceKind.DemandCards,
                    effectSettings.IsNineDemandEnabled,
                    play,
                    Settings.NineDemandRanks,
                    events,
                    DaifugoActionEvent.NineDemand
                );
            }

            _pendingTurn = turn;
            return ContinueTurn(
                new TurnResult(player, play, events) { DiscardedHandCards = discardedHandCards }
            );
        }

        // 選ぶのを待っていること（PendingChoice）に、選んだものを渡す。種類に応じて GiveCards() / ReturnCards() / DiscardCards() / BombRanks() / DemandCards() / PassAroundCards() / CounterEightCut() / BlastCards() と同じことをする
        // CPU（IDaifugoCpuStrategy.ChoosePendingChoice()）が選んだものをそのまま渡せる
        // 選ぶのを待っていない場合・選べない場合は InvalidOperationException
        public DaifugoActionResult ResolveChoice(int player, DaifugoChoiceAnswer answer)
        {
            ValidatePlayer(player);
            if (answer == null)
            {
                throw new ArgumentNullException(nameof(answer));
            }

            if (PendingChoice == null)
            {
                throw new InvalidOperationException("No choice is pending");
            }

            switch (PendingChoice.Kind)
            {
                case DaifugoChoiceKind.GiveCards:
                    return GiveCards(player, answer.Cards);
                case DaifugoChoiceKind.ReturnCards:
                    return ReturnCards(player, answer.Cards);
                case DaifugoChoiceKind.PassAroundCards:
                    return PassAroundCards(player, answer.Cards);
                case DaifugoChoiceKind.DiscardCards:
                    return DiscardCards(player, answer.Cards);
                case DaifugoChoiceKind.BombRanks:
                    return BombRanks(player, answer.Ranks);
                case DaifugoChoiceKind.DemandCards:
                    if (answer.Ranks.Count != 1)
                    {
                        throw new InvalidOperationException(
                            $"Player {player} must choose one rank to demand"
                        );
                    }

                    return DemandCards(player, answer.Target, answer.Ranks[0]);
                case DaifugoChoiceKind.EightCutCounter:
                    return CounterEightCut(player, answer.Cards);
                case DaifugoChoiceKind.BlastCards:
                    return BlastCards(player, answer.Cards);
                default:
                    throw new InvalidOperationException(
                        $"Unsupported choice kind: {PendingChoice.Kind}"
                    );
            }
        }

        // 7 渡し: 次のプレイヤーに渡すカードを、手札から PendingChoice.Count 枚選ぶ。選べない場合は InvalidOperationException
        public DaifugoActionResult GiveCards(int player, IReadOnlyList<Card> cards)
        {
            return TransferChosenCards(player, cards, DaifugoChoiceKind.GiveCards);
        }

        // 9 戻し: 前のプレイヤーに渡すカードを、手札から PendingChoice.Count 枚選ぶ。選べない場合は InvalidOperationException
        public DaifugoActionResult ReturnCards(int player, IReadOnlyList<Card> cards)
        {
            return TransferChosenCards(player, cards, DaifugoChoiceKind.ReturnCards);
        }

        // K 牧師: 次のプレイヤーに渡すカードを、手札から PendingChoice.Count 枚選ぶ（選ぶのは PendingChoice.Player）。選べない場合は InvalidOperationException
        // 全員が選び終わるまで、カードは手札に残る（選んだカードは、選んだプレイヤーにしか見えない）
        public DaifugoActionResult PassAroundCards(int player, IReadOnlyList<Card> cards)
        {
            DaifugoPendingChoice choice = ValidateCardChoice(
                player,
                cards,
                DaifugoChoiceKind.PassAroundCards
            );
            _pendingTurn.PassAroundSelections.Add((player, cards.ToList()));
            _pendingTurn.PassAroundPlayers.Dequeue();
            PendingChoice = null;
            return ContinueTurn(
                new TurnResult(player, null, new List<DaifugoActionEvent>())
                {
                    ResolvedChoice = choice,
                    ChosenCards = cards.ToList(),
                }
            );
        }

        // 7 渡し・9 戻し: 選んだカードを、PendingChoice.Receiver に渡す
        private DaifugoActionResult TransferChosenCards(
            int player,
            IReadOnlyList<Card> cards,
            DaifugoChoiceKind kind
        )
        {
            DaifugoPendingChoice choice = ValidateCardChoice(player, cards, kind);
            foreach (Card card in cards)
            {
                _hands[player].Remove(card);
                _hands[choice.Receiver].Add(card);
            }

            _hands[choice.Receiver].Sort(Card.CompareByStrength);
            return ResolveChoice(
                new TurnResult(player, null, new List<DaifugoActionEvent>())
                {
                    ResolvedChoice = choice,
                    ChosenCards = cards.ToList(),
                }
            );
        }

        // 10 捨て: 捨てるカードを、手札から PendingChoice.Count 枚選ぶ。選べない場合は InvalidOperationException
        // 捨てたカードは、場に出たカード（PlayedCards）に加わる
        public DaifugoActionResult DiscardCards(int player, IReadOnlyList<Card> cards)
        {
            ValidateCardChoice(player, cards, DaifugoChoiceKind.DiscardCards);
            foreach (Card card in cards)
            {
                _hands[player].Remove(card);
            }

            _playedCards.AddRange(cards);
            return ResolveChoice(
                new TurnResult(player, null, new List<DaifugoActionEvent>())
                {
                    ResolvedChoice = PendingChoice,
                    ChosenCards = cards.ToList(),
                }
            );
        }

        // 4 爆破: 場を取ったプレイヤーが、捨てるカードを手札から PendingChoice.Count 枚選ぶ。選べない場合は InvalidOperationException
        // 捨てたカードは、場に出たカード（PlayedCards）に加わる。手札がなくなったら上がり、次のプレイヤーが出す
        public DaifugoActionResult BlastCards(int player, IReadOnlyList<Card> cards)
        {
            DaifugoPendingChoice choice = ValidateCardChoice(
                player,
                cards,
                DaifugoChoiceKind.BlastCards
            );
            foreach (Card card in cards)
            {
                _hands[player].Remove(card);
            }

            _playedCards.AddRange(cards);
            PendingChoice = null;
            var result = new TurnResult(player, null, new List<DaifugoActionEvent>())
            {
                Field = choice.Field,
                ResolvedChoice = choice,
                ChosenCards = cards.ToList(),
            };
            if (_hands[player].Count == 0)
            {
                if (FinishEmptyHands(player, Array.Empty<int>(), result))
                {
                    return Record(result.ToActionResult(NoPlayer, null));
                }

                if (ActivePlayerCount <= 1)
                {
                    EndGameWithLastPlayer(result);
                    return Record(result.ToActionResult(NoPlayer, null));
                }

                // 場は流れた後なので、次のプレイヤーが出す（場が複数ある時は、次のプレイヤーに手番を回す）
                CurrentPlayer = HasMultipleFields
                    ? AdvanceTurn(player, result.ClearedFields)
                    : GetNextActivePlayer(player);
            }

            return EndTurn(result);
        }

        // Q ボンバー: 全員が捨てる数字を、PendingChoice.Count 個（重ならないように）選ぶ。選べない場合は InvalidOperationException
        // まだ上がっていないプレイヤー全員が、その数字のカードを全て捨てる（捨てたカードは PlayedCards に加わる）
        // 手札がなくなったプレイヤーは上がる（選んだプレイヤーから、手番の回る順に）
        public DaifugoActionResult BombRanks(int player, IReadOnlyList<CardRank> ranks)
        {
            ValidatePlayer(player);
            if (ranks == null)
            {
                throw new ArgumentNullException(nameof(ranks));
            }

            DaifugoPendingChoice choice = PendingChoice;
            if (
                choice == null
                || choice.Kind != DaifugoChoiceKind.BombRanks
                || choice.Player != player
            )
            {
                throw new InvalidOperationException($"Player {player} has no ranks to choose");
            }

            if (
                ranks.Count != choice.Count
                || ranks.Distinct().Count() != ranks.Count
                || ranks.Any(rank => !Card.IsNumberRank(rank))
            )
            {
                throw new InvalidOperationException(
                    $"Player {player} must choose {choice.Count} distinct ranks: {string.Join(",", ranks)}"
                );
            }

            var bombedCards = new List<IReadOnlyList<Card>>();
            for (int target = 0; target < PlayerCount; target++)
            {
                List<Card> removed = _isFinished[target]
                    ? new List<Card>()
                    : _hands[target]
                        .Where(card => !card.IsJoker && ranks.Contains(card.Rank))
                        .ToList();
                foreach (Card card in removed)
                {
                    _hands[target].Remove(card);
                }

                _playedCards.AddRange(removed);
                bombedCards.Add(removed);
            }

            return ResolveChoice(
                new TurnResult(player, null, new List<DaifugoActionEvent>())
                {
                    ResolvedChoice = choice,
                    ChosenRanks = ranks.ToList(),
                    BombedCards = bombedCards,
                }
            );
        }

        // 9 もらい: カードをもらう相手（GetDemandTargets() のプレイヤー）と、もらう数字（ジョーカーなら CardRank.None）を選ぶ。選べない場合は InvalidOperationException
        // 相手は、その数字のカード（ジョーカーならジョーカー）を全て、選んだプレイヤーに渡す（持っていなければ何も渡さない）。渡したものは結果の DemandRecord
        // 渡して手札がなくなった相手は、手番の終わりに上がる
        public DaifugoActionResult DemandCards(int player, int target, CardRank rank)
        {
            ValidatePlayer(player);
            DaifugoPendingChoice choice = PendingChoice;
            if (
                choice == null
                || choice.Kind != DaifugoChoiceKind.DemandCards
                || choice.Player != player
            )
            {
                throw new InvalidOperationException($"Player {player} has nothing to demand");
            }

            if (!GetDemandTargets(player).Contains(target))
            {
                throw new InvalidOperationException(
                    $"Player {player} cannot demand cards from player {target}"
                );
            }

            if (rank != CardRank.None && !Card.IsNumberRank(rank))
            {
                throw new InvalidOperationException($"Player {player} cannot demand rank {rank}");
            }

            List<Card> cards = _hands[target]
                .Where(card =>
                    rank == CardRank.None ? card.IsJoker : !card.IsJoker && card.Rank == rank
                )
                .ToList();
            foreach (Card card in cards)
            {
                _hands[target].Remove(card);
            }

            _hands[player].AddRange(cards);
            _hands[player].Sort(Card.CompareByStrength);
            return ResolveChoice(
                new TurnResult(player, null, new List<DaifugoActionEvent>())
                {
                    ResolvedChoice = choice,
                    ChosenRanks = new List<CardRank> { rank },
                    DemandRecord = new DaifugoExchangeRecord(target, player, cards),
                }
            );
        }

        // 9 もらいで、player がカードをもらう相手に選べるプレイヤー（player 以外の、まだ上がっていなくて手札が残っているプレイヤー。番号順）
        public IReadOnlyList<int> GetDemandTargets(int player)
        {
            ValidatePlayer(player);
            return Enumerable
                .Range(0, PlayerCount)
                .Where(target =>
                    target != player && !_isFinished[target] && _hands[target].Count > 0
                )
                .ToList()
                .AsReadOnly();
        }

        // 4 止め・10 返し・7 カウンター: 8 切りを返すカードを出す（cards が空なら出さない）。出せない場合は InvalidOperationException
        // ・4 止め: 4 止めをしたプレイヤーが場を流し、そこから再開する（上がった場合は、その次のプレイヤーから）
        // ・10 返し: 4 止めと同じく、10 返しをしたプレイヤーが場を流し、そこから再開する
        // ・7 カウンター: 8 切りを取り消して場を流さず、8 を出したプレイヤーの次のプレイヤーから続ける
        // 出さない場合は、次に返せるプレイヤー（手番の回る順）が選ぶ。誰も出さなければ、8 切りで場が流れる
        // 出したカードは、場に出たカード（PlayedCards）に加わる
        public DaifugoActionResult CounterEightCut(int player, IReadOnlyList<Card> cards)
        {
            ValidatePlayer(player);
            if (cards == null)
            {
                throw new ArgumentNullException(nameof(cards));
            }

            DaifugoPendingChoice choice = PendingChoice;
            if (
                choice == null
                || choice.Kind != DaifugoChoiceKind.EightCutCounter
                || choice.Player != player
            )
            {
                throw new InvalidOperationException(
                    $"Player {player} cannot counter the eight cut"
                );
            }

            PendingTurn turn = _pendingTurn;
            if (cards.Count == 0)
            {
                turn.CounterPlayers.Dequeue();
                PendingChoice = null;
                return ContinueTurn(
                    new TurnResult(player, null, new List<DaifugoActionEvent>())
                    {
                        ResolvedChoice = choice,
                        ChosenCards = new List<Card>(),
                    }
                );
            }

            CardPlay counter = DaifugoRules.ContainsAll(_hands[player], cards)
                ? DaifugoRules.FindEightCutCounter(cards, turn.Play, Settings)
                : null;
            if (counter == null)
            {
                throw new InvalidOperationException(
                    $"Player {player} cannot counter the eight cut with these cards: {CardNotation.Format(cards)}"
                );
            }

            // 出したカードで手札がなくなる場合、禁止のカードを含んでいれば反則上がりになる
            if (
                counter.Count == _hands[player].Count
                && DaifugoRules.IsForbiddenFinishPlay(counter, GetPlayContext(turn.Field))
            )
            {
                turn.ForbiddenFinishPlayers.Add(player);
            }

            foreach (Card card in counter.Cards)
            {
                _hands[player].Remove(card);
            }

            _playedCards.AddRange(counter.Cards);
            turn.CounterPlayers.Clear();
            PendingChoice = null;

            var events = new List<DaifugoActionEvent>();
            bool isFourStop = DaifugoRules.IsFourStop(counter, turn.Play, Settings);
            if (isFourStop || DaifugoRules.IsTenReturn(counter, turn.Play, Settings))
            {
                // 4 止め・10 返しをしたプレイヤーが場を流す（場を流した後、そのプレイヤーから再開する）
                _fields[turn.Field].Play = counter;
                _fields[turn.Field].AddCards(counter.Cards);
                _fields[turn.Field].Player = player;
                _fields[turn.Field].FourBlastCount = DaifugoRules.GetFourBlastCardCount(
                    counter,
                    Settings
                );
                events.Add(isFourStop ? DaifugoActionEvent.FourStop : DaifugoActionEvent.TenReturn);
            }
            else
            {
                // 8 切りを取り消す（スペ 3 返し・砂嵐・救急車でもある場合は、そちらで場が流れる）
                turn.ClearsField = turn.ClearsFieldWithoutEightCut;
                events.Add(DaifugoActionEvent.SevenCounter);
                if (!turn.ClearsField)
                {
                    events.AddRange(turn.RemovedFieldStartEvents);
                }
            }

            return ContinueTurn(
                new TurnResult(player, null, events)
                {
                    ResolvedChoice = choice,
                    ChosenCards = counter.Cards.ToList(),
                }
            );
        }

        // 4 止め・10 返し・7 カウンターで、player が今出せる手（player が選ぶのを待っている時だけ。それ以外は空）
        public IReadOnlyList<CardPlay> GetEightCutCounters(int player)
        {
            ValidatePlayer(player);
            if (
                PendingChoice == null
                || PendingChoice.Kind != DaifugoChoiceKind.EightCutCounter
                || PendingChoice.Player != player
            )
            {
                return Array.Empty<CardPlay>();
            }

            return DaifugoRules.GetEightCutCounters(_hands[player], _pendingTurn.Play, Settings);
        }

        // パスする。パスできない場合は InvalidOperationException
        // 場に出したプレイヤー以外の全員が続けてパスすると、場が流れる
        // （パスしたら出せないルールでは、場に出したプレイヤー以外の全員がパスし終わると、場が流れる）
        // 次は場に出したプレイヤーから（そのプレイヤーが上がっていた場合は、その次のプレイヤーから）
        // 偶奇場で、場が空の時にパスした場合は、次のプレイヤーが代わりに出す（PassLead() を参照）
        // 場が複数ある時は、次のプレイヤーに手番が回るだけ（場が流れるのは AdvanceTurn() を参照）
        public DaifugoActionResult Pass(int player)
        {
            if (!CanPass(player))
            {
                throw new InvalidOperationException($"Player {player} cannot pass");
            }

            RaiseRandomRevolutionPercent();
            var result = new TurnResult(player, null, new List<DaifugoActionEvent>());
            if (IsPassRequired(player))
            {
                _leewayPlayer = NoPlayer;
                result.Events.Add(DaifugoActionEvent.DaifugoLeeway);
            }

            if (HasMultipleFields)
            {
                CurrentPlayer = AdvanceTurn(player, result.ClearedFields);
            }
            else if (FieldPlay == null)
            {
                MarkPassed(player);
                CurrentPlayer = PassLead(player, result.ClearedFields);
            }
            else
            {
                MarkPassed(player);
                CurrentPlayer = AreAllRespondersDone()
                    ? ClearFieldAndGetLeader(0, result.ClearedFields)
                    : GetNextResponder(player);
            }

            return EndTurn(result);
        }

        // リタイアする（時間切れや切断などで、途中で抜ける場合に使う）。手札を残したまま抜けて、ゲームが終わると最下位側の順位になる
        // 残りのプレイヤーで続け、残りが 1 人になったらゲームが終わる。上がりには数えないので、都落ち・下剋上のきっかけにならない
        // （下剋上が起きた場合は、リタイアしたプレイヤーも含めて、順位が前のゲームと逆になる）
        // できるのは、手番のプレイヤー（選ぶのを待っている間は、選ぶプレイヤー）だけ。それ以外は InvalidOperationException
        // 選ぶのを待っている間にリタイアすると、残りは選ばず（4 止め・10 返し・7 カウンターは出さず、K 牧師では渡しも受け取りもせず）に手番の続きが進む
        public DaifugoActionResult Retire(int player)
        {
            ValidatePlayer(player);
            if (Phase != DaifugoPhase.Playing || player != (PendingChoice?.Player ?? CurrentPlayer))
            {
                throw new InvalidOperationException($"Player {player} cannot retire now");
            }

            _isFinished[player] = true;
            _retiredPlayers.Add(player);
            if (IsPassRequired(player))
            {
                _leewayPlayer = NoPlayer;
            }

            _droppedPlayers.Add(player);
            var result = new TurnResult(
                player,
                null,
                new List<DaifugoActionEvent> { DaifugoActionEvent.PlayerRetired }
            );
            // 4 爆破は手番の外（場が流れた後）で選ぶので、選ばずにそのまま次のプレイヤーに回す
            if (PendingChoice?.Kind == DaifugoChoiceKind.BlastCards)
            {
                PendingChoice = null;
            }

            if (PendingChoice != null)
            {
                if (PendingChoice.Kind == DaifugoChoiceKind.EightCutCounter)
                {
                    _pendingTurn.CounterPlayers.Dequeue();
                }
                else if (PendingChoice.Kind == DaifugoChoiceKind.PassAroundCards)
                {
                    _pendingTurn.PassAroundPlayers.Dequeue();
                }
                else
                {
                    _pendingTurn.Choices.Clear();
                }

                PendingChoice = null;
                return ContinueTurn(result);
            }

            if (ActivePlayerCount <= 1)
            {
                EndGameWithLastPlayer(result);
                return Record(result.ToActionResult(NoPlayer, null));
            }

            if (HasMultipleFields)
            {
                CurrentPlayer = AdvanceTurn(player, result.ClearedFields);
            }
            else if (FieldPlay == null)
            {
                CurrentPlayer = PassLead(player, result.ClearedFields);
            }
            else if (AreAllRespondersDone())
            {
                CurrentPlayer = ClearFieldAndGetLeader(0, result.ClearedFields);
            }
            else
            {
                CurrentPlayer = GetNextResponder(player);
            }

            return EndTurn(result);
        }

        // カード交換で、身分が上のプレイヤー（逆のカード交換なら下のプレイヤー）が渡すカードを選ぶ。渡せない場合は InvalidOperationException
        // 選ぶと、相手の一番強いカードと交換する（先に受け取っている場合は、渡すだけ）
        // 全ての交換が終わると、Playing になる
        public void GiveExchangeCards(int player, IReadOnlyList<Card> cards)
        {
            ValidatePlayer(player);
            if (cards == null)
            {
                throw new ArgumentNullException(nameof(cards));
            }

            DaifugoExchangeRequest request = FindPendingExchange(player);
            if (Phase != DaifugoPhase.Exchanging || request == null)
            {
                throw new InvalidOperationException(
                    $"Player {player} has no cards to give in the exchange"
                );
            }

            if (
                cards.Count != request.CardCount
                || !DaifugoRules.ContainsAll(GetExchangeableCards(player), cards)
            )
            {
                throw new InvalidOperationException(
                    $"Player {player} must choose {request.CardCount} exchangeable cards from the hand: {CardNotation.Format(cards)}"
                );
            }

            // cards が GetHand() の戻り値だと、受け取った時に中身が変わるので、先に写しておく
            List<Card> chosenCards = cards.ToList();
            if (!Settings.IsExchangeReceiveFirstEnabled)
            {
                TransferStrongestCards(request.Receiver, request.Giver, request.CardCount);
            }

            _pendingExchanges.Remove(request);
            TransferCards(request.Giver, request.Receiver, chosenCards);
            if (_pendingExchanges.Count == 0)
            {
                StartPlayingAfterExchange();
            }
        }

        // プレイヤーがまだ渡していない交換（なければ null）
        public DaifugoExchangeRequest FindPendingExchange(int player)
        {
            return _pendingExchanges.FirstOrDefault(request => request.Giver == player);
        }

        private static void ValidatePlayerCount(int playerCount)
        {
            if (playerCount < DaifugoRuleSettings.MinPlayerCount)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(playerCount),
                    playerCount,
                    "Too few players"
                );
            }
        }

        private void ValidatePlayer(int player)
        {
            if (player < 0 || player >= PlayerCount)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(player),
                    player,
                    "Player index is out of range"
                );
            }
        }

        // 山札をシャッフルして 1 枚ずつ配る。配り始めはランダムに決める
        // 人数で割り切れない分は、DaifugoRuleSettings.IsEvenDealEnabled なら配る前に抜き、無効なら配り始めに近いプレイヤーが多く持つ
        // DaifugoRuleSettings.HandCardCount が決まっている場合は、その枚数ずつ配り、残りは使わない
        // 必ず配るカード（DaifugoRuleSettings.FixedDealCards）がある人には、それを先に配り、残りの枚数をランダムに配る
        private static List<List<Card>> Deal(DaifugoRuleSettings settings, IRandomSource random)
        {
            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }

            int playerCount = settings.PlayerCount;
            List<Card> deck = RemoveEvenDealCards(settings, random);
            int deckCardCount = deck.Count;
            deck = deck.RemoveCards(settings.FixedDealCards.SelectMany(cards => cards));
            Deck.Shuffle(deck, random);
            var hands = new List<List<Card>>();
            for (int player = 0; player < playerCount; player++)
            {
                hands.Add(new List<Card>());
            }

            int dealStartPlayer = random.Next(playerCount);
            int dealCount =
                settings.HandCardCount == DaifugoRuleSettings.DealAllCards
                    ? deckCardCount
                    : settings.HandCardCount * playerCount;
            int deckIndex = 0;
            for (int index = 0; index < dealCount; index++)
            {
                int player = (dealStartPlayer + index) % playerCount;
                List<Card> hand = hands[player];
                bool hasFixedCard =
                    player < settings.FixedDealCards.Count
                    && hand.Count < settings.FixedDealCards[player].Count;
                hand.Add(
                    hasFixedCard ? settings.FixedDealCards[player][hand.Count] : deck[deckIndex++]
                );
            }

            return hands;
        }

        // 手札の枚数を揃えるために、ジョーカーと必ず配るカード以外からランダムに抜いた山札を作る（抜かない場合は山札のまま。乱数も使わない）
        private static List<Card> RemoveEvenDealCards(
            DaifugoRuleSettings settings,
            IRandomSource random
        )
        {
            int removedCardCount = settings.EvenDealRemovedCardCount;
            if (removedCardCount == 0)
            {
                return settings.DeckCards.ToList();
            }

            List<Card> fixedCards = settings.FixedDealCards.SelectMany(cards => cards).ToList();
            List<Card> others = settings.DeckCards.RemoveCards(fixedCards);
            return others
                .Where(card => !card.IsJoker)
                .RemoveRandom(removedCardCount, random)
                .AddCards(others.Where(card => card.IsJoker))
                .AddCards(fixedCards);
        }

        private void StartExchange(IRandomSource random)
        {
            Phase = DaifugoPhase.Exchanging;
            DecideStartAfterExchange(random);

            if (TryCataclysm())
            {
                StartPlayingAfterExchange();
                return;
            }

            AddExchange(
                DaifugoTitle.Daifugo,
                DaifugoTitle.Daihinmin,
                Settings.DaifugoExchangeCardCount
            );
            AddExchange(DaifugoTitle.Fugo, DaifugoTitle.Hinmin, Settings.FugoExchangeCardCount);

            if (_pendingExchanges.Count == 0)
            {
                StartPlayingAfterExchange();
            }
        }

        // カード交換の後に始めるプレイヤーを決める（カードで決める場合は、交換が終わってから持っているプレイヤーを探す）
        private void DecideStartAfterExchange(IRandomSource random)
        {
            switch (Settings.NextGameStart)
            {
                case DaifugoNextGameStart.Daihinmin:
                    _startPlayerAfterExchange = PreviousResult.FindPlayer(DaifugoTitle.Daihinmin);
                    break;
                case DaifugoNextGameStart.Daifugo:
                    _startPlayerAfterExchange = PreviousResult.FindPlayer(DaifugoTitle.Daifugo);
                    break;
                case DaifugoNextGameStart.Random:
                    _startPlayerAfterExchange = random.Next(PlayerCount);
                    break;
                case DaifugoNextGameStart.SameAsFirstGame:
                    _startCardAfterExchange = GetStartCard(Settings);
                    if (_startCardAfterExchange == null)
                    {
                        _startPlayerAfterExchange = random.Next(PlayerCount);
                    }
                    else
                    {
                        DecideStartTieBreak(_startCardAfterExchange.Value, random);
                    }

                    break;
                default:
                    throw new InvalidOperationException(
                        $"Invalid next game start: {Settings.NextGameStart}"
                    );
            }
        }

        private void StartPlayingAfterExchange()
        {
            StartPlaying(
                _startCardAfterExchange == null
                    ? _startPlayerAfterExchange
                    : FindStartCardHolder(_startCardAfterExchange.Value)
            );
        }

        // 天変地異: 大貧民の手札が天変地異の数字（CataclysmRanks、既定は 3〜10）だけ（ジョーカーなし）なら、
        // 大貧民と大富豪の手札を全て入れ替える。入れ替えたら true
        private bool TryCataclysm()
        {
            if (!Settings.IsCataclysmEnabled)
            {
                return false;
            }

            int daihinminPlayer = PreviousResult.FindPlayer(DaifugoTitle.Daihinmin);
            int daifugoPlayer = PreviousResult.FindPlayer(DaifugoTitle.Daifugo);
            if (
                daihinminPlayer == NoPlayer
                || daifugoPlayer == NoPlayer
                || !DaifugoRules.CausesCataclysm(_hands[daihinminPlayer], Settings)
            )
            {
                return false;
            }

            List<Card> daihinminHand = _hands[daihinminPlayer].ToList();
            List<Card> daifugoHand = _hands[daifugoPlayer].ToList();
            TransferCards(daihinminPlayer, daifugoPlayer, daihinminHand);
            TransferCards(daifugoPlayer, daihinminPlayer, daifugoHand);
            IsCataclysm = true;
            return true;
        }

        // 渡すカードを選ぶプレイヤー（身分が上。逆のカード交換なら下）の分を待ちに入れる
        // 先に受け取るルールなら、もう片方のプレイヤーの強いカードをここで渡す
        private void AddExchange(DaifugoTitle richTitle, DaifugoTitle poorTitle, int cardCount)
        {
            int richPlayer = PreviousResult.FindPlayer(richTitle);
            int poorPlayer = PreviousResult.FindPlayer(poorTitle);
            if (richPlayer == NoPlayer || poorPlayer == NoPlayer)
            {
                return;
            }

            int chooser = Settings.IsReverseExchangeEnabled ? poorPlayer : richPlayer;
            int strongestGiver = Settings.IsReverseExchangeEnabled ? richPlayer : poorPlayer;

            // 渡せるカードより多くは渡せない（人数が多くて手札が少ない場合など）
            cardCount = Math.Min(cardCount, GetExchangeableCards(strongestGiver).Count);
            if (!Settings.IsExchangeReceiveFirstEnabled)
            {
                cardCount = Math.Min(cardCount, GetExchangeableCards(chooser).Count);
            }

            if (cardCount == 0)
            {
                return;
            }

            if (Settings.IsExchangeReceiveFirstEnabled)
            {
                TransferStrongestCards(strongestGiver, chooser, cardCount);
            }

            _pendingExchanges.Add(new DaifugoExchangeRequest(chooser, strongestGiver, cardCount));
        }

        // player の手札のうち、カード交換で渡せるカード
        private IReadOnlyList<Card> GetExchangeableCards(int player)
        {
            return DaifugoRules.GetExchangeableCards(_hands[player], Settings);
        }

        // giver の一番強いカード（渡せるものだけ）を cardCount 枚、receiver に渡す
        private void TransferStrongestCards(int giver, int receiver, int cardCount)
        {
            TransferCards(
                giver,
                receiver,
                DaifugoRules.GetStrongestCards(GetExchangeableCards(giver), cardCount)
            );
        }

        private void TransferCards(int giver, int receiver, IReadOnlyList<Card> cards)
        {
            List<Card> transferredCards = cards.ToList();
            foreach (Card card in transferredCards)
            {
                _hands[giver].Remove(card);
                _hands[receiver].Add(card);
            }

            _hands[receiver].Sort(Card.CompareByStrength);
            _exchangeRecords.Add(new DaifugoExchangeRecord(giver, receiver, transferredCards));
        }

        private void StartPlaying(int startPlayer)
        {
            Phase = DaifugoPhase.Playing;
            CurrentPlayer = startPlayer;
            if (Settings.IsDaifugoLeewayEnabled && PreviousResult != null)
            {
                _leewayPlayer = PreviousResult.FindPlayer(DaifugoTitle.Daifugo);
            }
        }

        private void Finish(int player)
        {
            _isFinished[player] = true;
            _finishOrder.Add(player);
        }

        // 都落ち: 前のゲームの大富豪以外が最初に上がったら、大富豪を抜けさせる。抜けさせたプレイヤーを返す（いなければ NoPlayer）
        private int TryFallDaifugo(int finishedPlayer)
        {
            if (
                !Settings.IsDaifugoFallEnabled
                || PreviousResult == null
                || FallenPlayer != NoPlayer
                || _finishOrder.Count != 1
            )
            {
                return NoPlayer;
            }

            int daifugoPlayer = PreviousResult.FindPlayer(DaifugoTitle.Daifugo);
            if (
                daifugoPlayer == NoPlayer
                || daifugoPlayer == finishedPlayer
                || _isFinished[daifugoPlayer]
            )
            {
                return NoPlayer;
            }

            // 上がった扱いにして手番を回さない。順位はゲームが終わった時に最下位として付ける
            _isFinished[daifugoPlayer] = true;
            FallenPlayer = daifugoPlayer;
            return daifugoPlayer;
        }

        // 残りが 1 人以下になったので、残ったプレイヤーの順位を付けてゲームを終える
        private void EndGameWithLastPlayer(TurnResult result)
        {
            result.LastPlacePlayer = Array.FindIndex(_isFinished, isFinished => !isFinished);
            if (result.LastPlacePlayer != NoPlayer)
            {
                Finish(result.LastPlacePlayer);
            }

            // ゲームが終わると場は片付くので、同時に始まった縛り・11 バックは起きなかったことにする
            EndGame();
            RemoveFieldStartEvents(result.Events);
            result.Events.Add(DaifugoActionEvent.GameOver);
        }

        private void EndGame()
        {
            // 最後まで残ったプレイヤーの下に、都落ちしたプレイヤー、反則上がり・リタイアしたプレイヤー（後に抜けた順）が並ぶ
            if (FallenPlayer != NoPlayer)
            {
                _finishOrder.Add(FallenPlayer);
            }

            for (int index = _droppedPlayers.Count - 1; index >= 0; index--)
            {
                _finishOrder.Add(_droppedPlayers[index]);
            }

            Phase = DaifugoPhase.Finished;
            CurrentPlayer = NoPlayer;
            ClearAllFields();
        }

        // play が場の手より step だけ強い数字なら、その差で縛る（context は play を出す前の場）
        private static void StartNumberLock(
            DaifugoField field,
            CardPlay play,
            DaifugoPlayContext context,
            int step,
            DaifugoActionEvent startEvent,
            List<DaifugoActionEvent> events
        )
        {
            CardRank? lockedRank = DaifugoRules.GetNewNumberLock(play, context, step);
            if (lockedRank == null)
            {
                return;
            }

            field.LockedRank = lockedRank;
            field.LockedRankStep = step;
            events.Add(startEvent);
        }

        private void ClearField(int field)
        {
            // 4 爆破: 場を取ったプレイヤーが上がっていなければ、手番を終える時にカードを捨てる
            int fieldPlayer = _fields[field].Player;
            if (_fields[field].FourBlastCount > 0 && !_isFinished[fieldPlayer])
            {
                _pendingBlasts.Add((fieldPlayer, _fields[field].FourBlastCount, field));
            }

            _fields[field].Clear();
            IsTurnOrderReversed = false;
            _consecutivePassCount = 0;
            _passedPlayers.Clear();
            if (FieldParity != null)
            {
                FieldParity =
                    FieldParity == DaifugoParity.Odd ? DaifugoParity.Even : DaifugoParity.Odd;
            }
        }

        // ゲームが終わった時に、全ての場を片付ける
        private void ClearAllFields()
        {
            for (int field = 0; field < _fields.Length; field++)
            {
                ClearField(field);
            }

            _pendingBlasts.Clear();
            FieldParity = null;
        }

        // 場が空の時に、player が出さずに抜けた（偶奇場で出せずにパスした・リタイアした）後、代わりに出すプレイヤーを返す
        // 全員がパスしていたら、場が流れた扱いにして奇数・偶数を入れ替え、最初に出せなかったプレイヤーに戻る
        private int PassLead(int player, List<int> clearedFields)
        {
            int candidate = player;
            for (int count = 0; count < PlayerCount; count++)
            {
                candidate = GetNextActivePlayer(candidate);
                if (!_passedPlayers.Contains(candidate))
                {
                    return candidate;
                }
            }

            ClearField(0);
            clearedFields.Add(0);
            return GetNextActivePlayer(player);
        }

        // field 番の場を流し（clearedFields に加える）、次に出すプレイヤー（場に出したプレイヤー。上がっていた場合は、その次のプレイヤー）を返す
        // 次のプレイヤーは、流れる前の手番の向きで決める
        private int ClearFieldAndGetLeader(int field, List<int> clearedFields)
        {
            int fieldPlayer = _fields[field].Player;
            bool isFinished = _isFinished[fieldPlayer];
            int leader =
                isFinished && !HasMultipleFields ? GetNextActivePlayer(fieldPlayer) : fieldPlayer;
            ClearField(field);
            clearedFields.Add(field);
            return isFinished && HasMultipleFields
                ? AdvanceTurn(fieldPlayer, clearedFields)
                : leader;
        }

        private bool HasMultipleFields => _fields.Length > 1;

        // 場が複数ある時に、player の次のプレイヤーに手番を回す（次のプレイヤーを返す）
        // 手番が回ってきたプレイヤーのカードが残っている場は、1 周の間、誰も重ねなかったので流す（clearedFields に加える）
        // 上がったプレイヤーのカードが残っている場も、そのプレイヤーの番を飛ばす時に流す
        private int AdvanceTurn(int player, List<int> clearedFields)
        {
            int candidate = player;
            for (int count = 0; count < PlayerCount; count++)
            {
                candidate = GetFollowingPlayer(candidate);
                for (int field = 0; field < _fields.Length; field++)
                {
                    if (_fields[field].Player == candidate)
                    {
                        ClearField(field);
                        clearedFields.Add(field);
                    }
                }

                if (!_isFinished[candidate])
                {
                    return candidate;
                }
            }

            return NoPlayer;
        }

        // 場が流れていたら、FieldCleared を加える。カードを出した場が流れた場合、同時に始まった縛りなどは起きなかったことにする
        private static void AddFieldClearedEvent(TurnResult result)
        {
            if (result.ClearedFields.Count == 0)
            {
                return;
            }

            if (result.ClearedFields.Contains(result.Field))
            {
                RemoveFieldStartEvents(result.Events);
            }

            result.Events.Add(DaifugoActionEvent.FieldCleared);
        }

        // 最初の手番を決めるカードを複数のプレイヤーが持つ可能性がある場合だけ、探し始めるプレイヤーをランダムに決める
        // （同じカードが山札に複数ある・山札にない・配られないことがある場合。通常の山札では乱数を使わない）
        private void DecideStartTieBreak(Card startCard, IRandomSource random)
        {
            bool isUniqueHolder =
                Settings.DeckCards.Count(card => card == startCard) == 1
                && Settings.HandCardCount == DaifugoRuleSettings.DealAllCards
                && Settings.EvenDealRemovedCardCount == 0;
            _startTieBreakPlayer = isUniqueHolder ? 0 : random.Next(PlayerCount);
        }

        // 最初の手番を決めるカードを持っているプレイヤー
        // 誰も持っていなければ、一番弱いカード（強さが同じならスートの順）を持っているプレイヤー
        // 複数のプレイヤーが持っていれば、_startTieBreakPlayer から番号の順に探して最初のプレイヤー
        private int FindStartCardHolder(Card startCard)
        {
            Card card = startCard;
            if (!_hands.Any(hand => hand.Contains(card)))
            {
                List<Card> allCards = _hands.SelectMany(hand => hand).ToList();
                if (allCards.Count == 0)
                {
                    return 0;
                }

                allCards.Sort(Card.CompareByStrength);
                card = allCards[0];
            }

            for (int offset = 0; offset < PlayerCount; offset++)
            {
                int player = (_startTieBreakPlayer + offset) % PlayerCount;
                if (_hands[player].Contains(card))
                {
                    return player;
                }
            }

            return 0;
        }

        // 手番の回る向きで、player の次のプレイヤー（上がったかどうかは見ない）
        private int GetFollowingPlayer(int player)
        {
            return (player + (IsTurnOrderReversed ? PlayerCount - 1 : 1)) % PlayerCount;
        }

        // 手番の回る向きで、player の次の、まだ上がっていないプレイヤー（いなければ NoPlayer）
        private int GetNextActivePlayer(int player)
        {
            int candidate = player;
            for (int count = 0; count < PlayerCount; count++)
            {
                candidate = GetFollowingPlayer(candidate);
                if (!_isFinished[candidate])
                {
                    return candidate;
                }
            }

            return NoPlayer;
        }

        // 手番の回る向きと逆に、player の前の、まだ上がっていないプレイヤー（いなければ NoPlayer）
        private int GetPreviousActivePlayer(int player)
        {
            int candidate = player;
            for (int count = 0; count < PlayerCount; count++)
            {
                candidate = (candidate + (IsTurnOrderReversed ? 1 : PlayerCount - 1)) % PlayerCount;
                if (!_isFinished[candidate])
                {
                    return candidate;
                }
            }

            return NoPlayer;
        }

        // 選ぶことで、カードを受け取るプレイヤー（7 渡しは次、9 戻しは前のプレイヤー。それ以外は NoPlayer）
        private int GetChoiceReceiver(DaifugoChoiceKind kind, int player)
        {
            switch (kind)
            {
                case DaifugoChoiceKind.GiveCards:
                    return GetNextActivePlayer(player);
                case DaifugoChoiceKind.ReturnCards:
                    return GetPreviousActivePlayer(player);
                default:
                    return NoPlayer;
            }
        }

        // 場にカードがある時に、player の次に手番になるプレイヤー（いなければ NoPlayer）
        // 上がったプレイヤー・場に出したプレイヤーと、パスしたら出せないルールでパスしたプレイヤーを飛ばす
        private int GetNextResponder(int player)
        {
            int candidate = player;
            for (int count = 0; count < PlayerCount; count++)
            {
                candidate = GetFollowingPlayer(candidate);
                if (IsResponder(candidate))
                {
                    return candidate;
                }
            }

            return NoPlayer;
        }

        private bool IsResponder(int player)
        {
            return player != FieldPlayer
                && !_isFinished[player]
                && !(Settings.IsPassLockoutEnabled && _passedPlayers.Contains(player));
        }

        // 場に出したプレイヤー以外が、全員パスし終わったか（場が流れる）
        // パスしたら出せないルールでは、出せるプレイヤーが残っていないか。それ以外は、続けてパスした数が返せるプレイヤーの数以上か
        private bool AreAllRespondersDone()
        {
            if (Settings.IsPassLockoutEnabled)
            {
                return !Enumerable.Range(0, PlayerCount).Any(IsResponder);
            }

            int responderCount = ActivePlayerCount - (_isFinished[FieldPlayer] ? 0 : 1);
            return _consecutivePassCount >= responderCount;
        }

        // パスした（5 スキップで飛ばされた場合も含む）
        private void MarkPassed(int player)
        {
            _consecutivePassCount++;
            if (!_passedPlayers.Contains(player))
            {
                _passedPlayers.Add(player);
            }
        }

        private bool CanAct(int player)
        {
            return Phase == DaifugoPhase.Playing
                && player == CurrentPlayer
                && PendingChoice == null;
        }

        private bool CanPlayOn(int player, int field)
        {
            return CanAct(player)
                && !IsPassRequired(player)
                && !(HasMultipleFields && _fields[field].Player == player);
        }

        private void ValidateField(int field)
        {
            if (field < 0 || field >= _fields.Length)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(field),
                    field,
                    "Field index is out of range"
                );
            }
        }

        // play が ranks のどれかを含み、ルールが有効なら、選ぶことを加える（選ぶ数は ranks のカードの枚数）
        private static void AddChoice(
            PendingTurn turn,
            DaifugoChoiceKind kind,
            bool isEnabled,
            CardPlay play,
            IReadOnlyList<CardRank> ranks,
            List<DaifugoActionEvent> events,
            DaifugoActionEvent actionEvent
        )
        {
            int count = DaifugoRules.GetRankCount(play, ranks);
            if (!isEnabled || count == 0)
            {
                return;
            }

            turn.Choices.Enqueue((kind, count));
            events.Add(actionEvent);
        }

        private DaifugoPendingChoice ValidateCardChoice(
            int player,
            IReadOnlyList<Card> cards,
            DaifugoChoiceKind kind
        )
        {
            ValidatePlayer(player);
            if (cards == null)
            {
                throw new ArgumentNullException(nameof(cards));
            }

            DaifugoPendingChoice choice = PendingChoice;
            if (choice == null || choice.Kind != kind || choice.Player != player)
            {
                throw new InvalidOperationException($"Player {player} has no cards to choose");
            }

            if (cards.Count != choice.Count || !DaifugoRules.ContainsAll(_hands[player], cards))
            {
                throw new InvalidOperationException(
                    $"Player {player} must choose {choice.Count} cards from the hand: {CardNotation.Format(cards)}"
                );
            }

            return choice;
        }

        private DaifugoActionResult ResolveChoice(TurnResult result)
        {
            PendingChoice = null;
            _pendingTurn.Choices.Dequeue();
            return ContinueTurn(result);
        }

        // 次に選ぶことがあれば待ち、なければ手番を終える
        // 出したプレイヤーが選ぶこと（7 渡し・9 戻し・10 捨て・Q ボンバー・9 もらい）が先で、次に全員が K 牧師で渡すカードを選び、その後に他のプレイヤーが 4 止め・10 返し・7 カウンターを選ぶ
        private DaifugoActionResult ContinueTurn(TurnResult result)
        {
            PendingTurn turn = _pendingTurn;
            int player = turn.Player;
            result.Field = turn.Field;
            // 9 もらいで、もらえる相手がいない（他の全員が上がった・手札がない）場合は、選ばずに飛ばす
            while (
                turn.Choices.Count > 0
                && turn.Choices.Peek().Kind == DaifugoChoiceKind.DemandCards
                && GetDemandTargets(player).Count == 0
            )
            {
                turn.Choices.Dequeue();
            }

            if (turn.Choices.Count > 0 && _hands[player].Count > 0)
            {
                (DaifugoChoiceKind kind, int count) = turn.Choices.Peek();
                PendingChoice = new DaifugoPendingChoice(
                    kind,
                    player,
                        // Q ボンバーで指定できる数字の数は、数字の種類の数まで。9 もらいは、出した 9 の枚数にかかわらず 1 回
                        kind == DaifugoChoiceKind.BombRanks
                            ? Math.Min(count, Card.NumberRanks.Count)
                        : kind == DaifugoChoiceKind.DemandCards ? 1
                        : Math.Min(count, _hands[player].Count),
                    GetChoiceReceiver(kind, player),
                    turn.Field
                );
                return Record(result.ToActionResult(player, PendingChoice));
            }

            // 手札がなくなって、残りを選べなくなった場合も、ここで終える
            turn.Choices.Clear();

            // K 牧師: まだ上がっていない全員が、出したプレイヤーから手番の回る順に 1 人ずつ、次のプレイヤーに渡すカードを選ぶ
            // （出したプレイヤーが出し切った場合は起きない）。全員が選び終わったら、同時に渡す
            if (!turn.IsPassAroundPlayersDecided)
            {
                turn.IsPassAroundPlayersDecided = true;
                if (turn.PassAroundCount > 0 && !_isFinished[player] && _hands[player].Count > 0)
                {
                    foreach (int passAroundPlayer in GetPassAroundPlayers(player))
                    {
                        turn.PassAroundPlayers.Enqueue(passAroundPlayer);
                    }

                    result.Events.Add(DaifugoActionEvent.PassAround);
                }
            }

            if (turn.PassAroundPlayers.Count > 0)
            {
                int passAroundPlayer = turn.PassAroundPlayers.Peek();
                PendingChoice = new DaifugoPendingChoice(
                    DaifugoChoiceKind.PassAroundCards,
                    passAroundPlayer,
                    Math.Min(turn.PassAroundCount, _hands[passAroundPlayer].Count),
                    GetPassAroundReceiver(passAroundPlayer),
                    turn.Field
                );
                return Record(result.ToActionResult(passAroundPlayer, PendingChoice));
            }

            if (turn.PassAroundSelections.Count > 0)
            {
                PassCardsAround(turn.PassAroundSelections, result);
                turn.PassAroundSelections.Clear();
                result.Events.Add(DaifugoActionEvent.CardsPassedAround);
            }

            // 4 止め・10 返し・7 カウンター: 返せるプレイヤーがいれば、手番の回る順に 1 人ずつ、出すかどうかを選ぶ
            if (!turn.IsCounterPlayersDecided)
            {
                turn.IsCounterPlayersDecided = true;
                foreach (int counterPlayer in GetCounterPlayers(turn))
                {
                    turn.CounterPlayers.Enqueue(counterPlayer);
                }

                if (turn.CounterPlayers.Count > 0)
                {
                    result.Events.Add(DaifugoActionEvent.EightCutCounterChance);
                }
            }

            if (turn.CounterPlayers.Count > 0)
            {
                PendingChoice = new DaifugoPendingChoice(
                    DaifugoChoiceKind.EightCutCounter,
                    turn.CounterPlayers.Peek(),
                    DaifugoRules.GetFourStopCardCount(turn.Play, Settings),
                    NoPlayer,
                    turn.Field
                );
                return Record(result.ToActionResult(PendingChoice.Player, PendingChoice));
            }

            _pendingTurn = null;
            return CompleteTurn(turn, result);
        }

        // K 牧師で渡すカードを選ぶプレイヤー（player から手番の回る順に、まだ上がっていない全員）
        // Q ボンバー・9 もらいで手札がなくなったプレイヤーは、手番の終わりに上がるので、渡しも受け取りもしない
        private List<int> GetPassAroundPlayers(int player)
        {
            var players = new List<int>();
            int candidate = player;
            for (int count = 0; count < PlayerCount; count++)
            {
                if (IsPassAroundPlayer(candidate))
                {
                    players.Add(candidate);
                }

                candidate = GetFollowingPlayer(candidate);
            }

            return players;
        }

        // K 牧師で、渡し・受け取りをするプレイヤーか（まだ上がっていなくて、手札が残っている）
        private bool IsPassAroundPlayer(int player)
        {
            return !_isFinished[player] && _hands[player].Count > 0;
        }

        // K 牧師で、player が渡すカードを受け取るプレイヤー（手番の回る向きで次の、渡し・受け取りをするプレイヤー。いなければ NoPlayer）
        private int GetPassAroundReceiver(int player)
        {
            int candidate = player;
            for (int count = 0; count < PlayerCount; count++)
            {
                candidate = GetFollowingPlayer(candidate);
                if (IsPassAroundPlayer(candidate))
                {
                    return candidate;
                }
            }

            return NoPlayer;
        }

        // K 牧師: 選んだカードを、同時に次の（渡し・受け取りをする）プレイヤーに渡す。途中でリタイアしたプレイヤーは渡さず、受け取りもしない
        private void PassCardsAround(
            IEnumerable<(int Player, IReadOnlyList<Card> Cards)> selections,
            TurnResult result
        )
        {
            List<DaifugoExchangeRecord> records = selections
                .Where(selection => !_isFinished[selection.Player])
                .Select(selection => new DaifugoExchangeRecord(
                    selection.Player,
                    GetPassAroundReceiver(selection.Player),
                    selection.Cards
                ))
                .Where(record => record.Receiver != record.Giver && record.Receiver != NoPlayer)
                .ToList();
            foreach (DaifugoExchangeRecord record in records)
            {
                foreach (Card card in record.Cards)
                {
                    _hands[record.Giver].Remove(card);
                    _hands[record.Receiver].Add(card);
                }
            }

            foreach (DaifugoExchangeRecord record in records)
            {
                _hands[record.Receiver].Sort(Card.CompareByStrength);
            }

            result.RotatedCards.AddRange(records);
        }

        // 8 切りを 4 止め・10 返し・7 カウンターで返せるプレイヤー（8 を出したプレイヤーの次から、手番の回る順）
        // 8 を出したプレイヤーが手札を出し切った場合（上がり・反則上がり）は、返せない
        // 6 バリア中は 8 切りが起きず、場も流れないので返せない（返せるかを決めるのは、7 カウンターで ClearsField が変わる前）
        private List<int> GetCounterPlayers(PendingTurn turn)
        {
            var counterPlayers = new List<int>();
            if (
                !turn.ClearsField
                || !DaifugoRules.CausesEightCut(turn.Play, Settings)
                || _hands[turn.Player].Count == 0
            )
            {
                return counterPlayers;
            }

            int candidate = turn.Player;
            for (int count = 1; count < PlayerCount; count++)
            {
                candidate = GetFollowingPlayer(candidate);
                if (
                    !_isFinished[candidate]
                    && DaifugoRules
                        .GetEightCutCounters(_hands[candidate], turn.Play, Settings)
                        .Count > 0
                )
                {
                    counterPlayers.Add(candidate);
                }
            }

            return counterPlayers;
        }

        // カードを出して（選び終わって）からの続き: 上がり・ゲーム終了・場が流れる・5 スキップ・次の手番
        private DaifugoActionResult CompleteTurn(PendingTurn turn, TurnResult result)
        {
            int player = turn.Player;
            List<DaifugoActionEvent> events = result.Events;
            if (FinishEmptyHands(player, turn.ForbiddenFinishPlayers, result))
            {
                return Record(result.ToActionResult(NoPlayer, null));
            }

            if (ActivePlayerCount <= 1)
            {
                EndGameWithLastPlayer(result);
                return Record(result.ToActionResult(NoPlayer, null));
            }

            // ジョーカー請求: 次のプレイヤーが、持っているジョーカーを 4 の枚数まで出したプレイヤーに渡す（出したプレイヤーが上がった場合は起きない）
            if (turn.JokerClaimCount > 0 && !_isFinished[player])
            {
                ClaimJokers(player, turn.JokerClaimCount, result);
                events.Add(DaifugoActionEvent.JokerClaim);

                // ジョーカーを渡して手札がなくなったプレイヤーは上がる（9 もらいで渡した相手と同じ）
                if (FinishEmptyHands(player, Array.Empty<int>(), result))
                {
                    return Record(result.ToActionResult(NoPlayer, null));
                }

                if (ActivePlayerCount <= 1)
                {
                    EndGameWithLastPlayer(result);
                    return Record(result.ToActionResult(NoPlayer, null));
                }
            }

            // A 回し: 上がったプレイヤーを除いた全員が、A の枚数だけランダムに選んだカードを次のプレイヤーに渡す（ゲームが終わる時は渡さない）
            if (turn.AceRotationCount > 0)
            {
                RotateHands(result, turn.AceRotationCount);
                events.Add(DaifugoActionEvent.AceRotation);
            }

            // K 拾い: 出したプレイヤー以外が、K の枚数だけ捨て札からランダムに取る
            if (turn.KingPickupCount > 0)
            {
                PickUpDiscards(player, turn.KingPickupCount, result);
                events.Add(DaifugoActionEvent.KingPickup);
            }

            // 8 切り・スペ 3 返し・砂嵐・救急車の場合は場が流れ、出したプレイヤーから再開する（上がっていた場合は、その次のプレイヤーから）
            if (turn.ClearsField)
            {
                CurrentPlayer = ClearFieldAndGetLeader(turn.Field, result.ClearedFields);
                return EndTurn(result);
            }

            // 5 スキップ: 次のプレイヤーから順に、5 の枚数だけ飛ばす（パスした扱い）
            int lastPlayer = player;
            if (turn.FiveSkipCount > 0)
            {
                // 場が複数ある時は、手番が 1 周するところまで飛ばす
                int maxSkipCount = Math.Min(
                    turn.FiveSkipCount,
                    ActivePlayerCount - (_isFinished[player] ? 0 : 1)
                );
                for (int count = 0; HasMultipleFields && count < maxSkipCount; count++)
                {
                    lastPlayer = AdvanceTurn(lastPlayer, result.ClearedFields);
                    result.SkippedPlayers.Add(lastPlayer);
                }

                for (
                    int count = 0;
                    !HasMultipleFields && count < turn.FiveSkipCount && !AreAllRespondersDone();
                    count++
                )
                {
                    int skipped = GetNextResponder(lastPlayer);
                    if (skipped == NoPlayer)
                    {
                        break;
                    }

                    MarkPassed(skipped);
                    result.SkippedPlayers.Add(skipped);
                    lastPlayer = skipped;
                }

                if (result.SkippedPlayers.Count > 0)
                {
                    events.Add(DaifugoActionEvent.FiveSkip);
                }

                // 大富豪の余裕: 飛ばされた時も、最初の手番が終わった扱い
                if (result.SkippedPlayers.Contains(_leewayPlayer))
                {
                    _leewayPlayer = NoPlayer;
                }
            }

            // 他に出せるプレイヤーが残っていない場合（パスしたら出せないルールや、5 スキップで全員を飛ばした場合）も、場が流れる
            if (HasMultipleFields)
            {
                CurrentPlayer = AdvanceTurn(lastPlayer, result.ClearedFields);
            }
            else if (AreAllRespondersDone())
            {
                CurrentPlayer = ClearFieldAndGetLeader(turn.Field, result.ClearedFields);
            }
            else
            {
                CurrentPlayer = GetNextResponder(lastPlayer);
            }

            return EndTurn(result);
        }

        // 手札がなくなったプレイヤーを上がらせる（出したプレイヤーから、手番の回る順に）。下剋上・残り枚数で順位でゲームが終わったら true
        // forbiddenFinishPlayers は、手札がなくなったら反則上がりになるプレイヤー
        private bool FinishEmptyHands(
            int player,
            IReadOnlyCollection<int> forbiddenFinishPlayers,
            TurnResult result
        )
        {
            var candidates = new List<int> { player };
            int candidate = player;
            for (int count = 1; count < PlayerCount; count++)
            {
                candidate = GetFollowingPlayer(candidate);
                candidates.Add(candidate);
            }

            foreach (int target in candidates)
            {
                if (_isFinished[target] || _hands[target].Count > 0)
                {
                    continue;
                }

                // 反則上がりは上がりに数えない（都落ち・下剋上のきっかけにもならない）
                // （反則上がりになるのは、出したプレイヤーか 4 止め・10 返し・7 カウンターをしたプレイヤーで、この操作をしたプレイヤー）
                if (forbiddenFinishPlayers.Contains(target))
                {
                    _isFinished[target] = true;
                    _forbiddenFinishPlayers.Add(target);
                    _droppedPlayers.Add(target);
                    result.Events.Add(DaifugoActionEvent.ForbiddenFinish);
                    continue;
                }

                Finish(target);
                result.FinishedPlayers.Add(target);
                if (target == result.Player)
                {
                    result.Events.Add(DaifugoActionEvent.PlayerFinished);
                }

                if (TryGekokujo(target))
                {
                    RemoveFieldStartEvents(result.Events);
                    result.Events.Add(DaifugoActionEvent.Gekokujo);
                    result.Events.Add(DaifugoActionEvent.GameOver);
                    result.LastPlacePlayer = _finishOrder[_finishOrder.Count - 1];
                    return true;
                }

                int fallenPlayer = TryFallDaifugo(target);
                if (fallenPlayer != NoPlayer)
                {
                    result.FallenPlayer = fallenPlayer;
                    result.Events.Add(DaifugoActionEvent.DaifugoFall);
                }
            }

            // 残り枚数で順位: 誰かが上がったら、残りのプレイヤーの順位を手札で付けて、その場でゲームを終える
            if (Settings.IsCardCountRankingEnabled && result.FinishedPlayers.Count > 0)
            {
                EndGameByCardCount(result.FinishedPlayers[0], result);
                return true;
            }

            return false;
        }

        // 残り枚数で順位: まだ残っているプレイヤーを、手札の枚数が少ない順 → 残りのカードが弱い順 → finishedPlayer の次からの席順で並べて順位を付け、ゲームを終える
        private void EndGameByCardCount(int finishedPlayer, TurnResult result)
        {
            bool isReversed = IsStrengthReversed;
            var remainingPlayers = new List<int>();
            for (int offset = 1; offset < PlayerCount; offset++)
            {
                int player = (finishedPlayer + offset) % PlayerCount;
                if (!_isFinished[player])
                {
                    remainingPlayers.Add(player);
                }
            }

            // List.Sort は安定でないので、席順を保つために OrderBy を使う
            List<int> rankedPlayers = remainingPlayers
                .OrderBy(player => player, new RemainingHandComparer(_hands, isReversed))
                .ToList();
            foreach (int player in rankedPlayers)
            {
                Finish(player);
            }

            result.LastPlacePlayer =
                rankedPlayers.Count > 0 ? rankedPlayers[rankedPlayers.Count - 1] : NoPlayer;

            // ゲームが終わると場は片付くので、同時に始まった縛り・11 バックは起きなかったことにする
            EndGame();
            RemoveFieldStartEvents(result.Events);
            result.Events.Add(DaifugoActionEvent.CardCountRanking);
            result.Events.Add(DaifugoActionEvent.GameOver);
        }

        // 残り枚数で順位の並べ方（小さいほど上の順位）: 手札の枚数が少ない方、同じなら一番強いカードから順に比べて弱い方
        private sealed class RemainingHandComparer : IComparer<int>
        {
            private readonly IReadOnlyList<List<Card>> _hands;
            private readonly bool _isReversed;

            public RemainingHandComparer(IReadOnlyList<List<Card>> hands, bool isReversed)
            {
                _hands = hands;
                _isReversed = isReversed;
            }

            public int Compare(int leftPlayer, int rightPlayer)
            {
                List<Card> left = _hands[leftPlayer];
                List<Card> right = _hands[rightPlayer];
                int countComparison = left.Count.CompareTo(right.Count);
                if (countComparison != 0)
                {
                    return countComparison;
                }

                List<int> leftStrengths = GetStrengthsDescending(left);
                List<int> rightStrengths = GetStrengthsDescending(right);
                for (int index = 0; index < leftStrengths.Count; index++)
                {
                    int strengthComparison = leftStrengths[index].CompareTo(rightStrengths[index]);
                    if (strengthComparison != 0)
                    {
                        return strengthComparison;
                    }
                }

                return 0;
            }

            // 強さが逆かどうかを考えたカードの強さ（強い順）。ジョーカーは逆の場合も最強
            private List<int> GetStrengthsDescending(List<Card> hand)
            {
                return hand.Select(card =>
                        card.IsJoker || !_isReversed ? card.Strength : -card.Strength
                    )
                    .OrderByDescending(strength => strength)
                    .ToList();
            }
        }

        // 下剋上: 前のゲームの大貧民が最初に上がったら、その場でゲームを終え、順位を前のゲームと逆にする（3 人以上の時だけ）
        private bool TryGekokujo(int finishedPlayer)
        {
            if (
                !Settings.IsGekokujoEnabled
                || PreviousResult == null
                || PlayerCount <= DaifugoRuleSettings.MinPlayerCount
                || _finishOrder.Count != 1
                || PreviousResult.FindPlayer(DaifugoTitle.Daihinmin) != finishedPlayer
            )
            {
                return false;
            }

            _finishOrder.Clear();
            _finishOrder.AddRange(PreviousResult.FinishOrder.Reverse());
            for (int player = 0; player < PlayerCount; player++)
            {
                _isFinished[player] = true;
            }

            Phase = DaifugoPhase.Finished;
            CurrentPlayer = NoPlayer;
            ClearAllFields();
            return true;
        }

        // 手番を終えて、次の手番（CurrentPlayer）に移る。場が流れた時は、次の手番が始まる前に手札の回し渡しを行う
        private DaifugoActionResult EndTurn(TurnResult result)
        {
            AddFieldClearedEvent(result);
            if (Settings.IsHandRotationEnabled && result.ClearedFields.Count > 0)
            {
                RotateHands(result, HandRotationCardCount);
                result.Events.Add(DaifugoActionEvent.HandsRotated);
            }

            if (TryStartFourBlast(result))
            {
                return Record(result.ToActionResult(PendingChoice.Player, PendingChoice));
            }

            return Record(result.ToActionResult(CurrentPlayer, null));
        }

        // 4 爆破: 場が流れて捨てることになったプレイヤーがいれば、捨てるカードを選ぶのを待つ（待つなら true）
        // 待っている間に上がった・手札がなくなったプレイヤーは飛ばす
        private bool TryStartFourBlast(TurnResult result)
        {
            while (Phase == DaifugoPhase.Playing && _pendingBlasts.Count > 0)
            {
                (int player, int count, int field) = _pendingBlasts[0];
                _pendingBlasts.RemoveAt(0);
                if (_isFinished[player] || _hands[player].Count == 0)
                {
                    continue;
                }

                PendingChoice = new DaifugoPendingChoice(
                    DaifugoChoiceKind.BlastCards,
                    player,
                    Math.Min(count, _hands[player].Count),
                    NoPlayer,
                    field
                );
                result.Events.Add(DaifugoActionEvent.FourBlast);
                return true;
            }

            _pendingBlasts.Clear();
            return false;
        }

        // 勝手に革命が起きるかを、今の確率で決める（0% なら乱数を使わない）。起きたら確率を 0% に戻し、起きなければ上げる
        private bool RollRandomRevolution()
        {
            if (
                RandomRevolutionPercent > 0
                && _random.Next(MaxRandomRevolutionPercent) < RandomRevolutionPercent
            )
            {
                RandomRevolutionPercent = 0;
                return true;
            }

            RaiseRandomRevolutionPercent();
            return false;
        }

        // 手番が進んだので、勝手に革命が起きる確率を上げる（100% まで。無効なら 0% のまま）
        private void RaiseRandomRevolutionPercent()
        {
            RandomRevolutionPercent = Math.Min(
                RandomRevolutionPercent + Settings.RandomRevolutionStepPercent,
                MaxRandomRevolutionPercent
            );
        }

        // ジョーカー請求: player の次のまだ上がっていないプレイヤーが、ジョーカーを count 枚まで player に渡す。渡したものは result.JokerClaimRecord に入れる
        private void ClaimJokers(int player, int count, TurnResult result)
        {
            int giver = GetNextActivePlayer(player);
            List<Card> jokers = _hands[giver].Where(card => card.IsJoker).Take(count).ToList();
            foreach (Card joker in jokers)
            {
                _hands[giver].Remove(joker);
            }

            _hands[player].AddRange(jokers);
            _hands[player].Sort(Card.CompareByStrength);
            result.JokerClaimRecord = new DaifugoExchangeRecord(giver, player, jokers);
        }

        // 手札の回し渡し・A 回し: まだ上がっていないプレイヤー全員が、ランダムに選んだ count 枚（手札がそれより少なければ全部）を次のプレイヤーに渡す
        // 受け取ったカードをそのまま次に渡さないように、全員の渡すカードを選んでから動かす。渡したものは result.RotatedCards に加える
        private void RotateHands(TurnResult result, int count)
        {
            var records = new List<DaifugoExchangeRecord>();
            for (int player = 0; player < PlayerCount; player++)
            {
                if (!_isFinished[player])
                {
                    List<Card> candidates = _hands[player].ToList();
                    var cards = new List<Card>();
                    while (cards.Count < count && candidates.Count > 0)
                    {
                        int index = _random.Next(candidates.Count);
                        cards.Add(candidates[index]);
                        candidates.RemoveAt(index);
                    }

                    records.Add(
                        new DaifugoExchangeRecord(player, GetNextActivePlayer(player), cards)
                    );
                }
            }

            foreach (DaifugoExchangeRecord record in records)
            {
                foreach (Card card in record.Cards)
                {
                    _hands[record.Giver].Remove(card);
                    _hands[record.Receiver].Add(card);
                }
            }

            foreach (DaifugoExchangeRecord record in records)
            {
                _hands[record.Receiver].Sort(Card.CompareByStrength);
            }

            result.RotatedCards.AddRange(records);
        }

        // K 拾い: player の次から手番の回る順に、まだ上がっていないプレイヤー（player 以外）が、捨て札からランダムに count 枚ずつ取る
        // 捨て札は、場に出たカードのうち今の場にないもの（K 拾いの数字のカードを除く）。なくなったらそこで終わる
        private void PickUpDiscards(int player, int count, TurnResult result)
        {
            List<Card> fieldCards = _fields.SelectMany(field => field.Cards).ToList();
            List<Card> discards = _playedCards
                .Where(card => !fieldCards.Remove(card))
                .Where(card => card.IsJoker || !Settings.KingPickupRanks.Contains(card.Rank))
                .ToList();
            var pickedCards = Enumerable
                .Range(0, PlayerCount)
                .Select(_ => new List<Card>())
                .ToList();
            int picker = player;
            for (int order = 1; order < PlayerCount; order++)
            {
                picker = GetFollowingPlayer(picker);
                for (
                    int picked = 0;
                    !_isFinished[picker] && picked < count && discards.Count > 0;
                    picked++
                )
                {
                    int index = _random.Next(discards.Count);
                    Card card = discards[index];
                    discards.RemoveAt(index);
                    _playedCards.Remove(card);
                    _hands[picker].Add(card);
                    pickedCards[picker].Add(card);
                }

                _hands[picker].Sort(Card.CompareByStrength);
            }

            result.PickedCards = pickedCards;
        }

        // 操作の結果を履歴に加えて、そのまま返す
        private DaifugoActionResult Record(DaifugoActionResult result)
        {
            _history.Add(result);
            return result;
        }

        // 場が流れた・ゲームが終わった時は、同時に始まった縛り・数字縛り・11 バック・10 封じ・6 バリアと、6 戻しは起きなかったことにする
        // 除いたもの（起きた順）を返す
        private static List<DaifugoActionEvent> RemoveFieldStartEvents(
            List<DaifugoActionEvent> events
        )
        {
            List<DaifugoActionEvent> removed = events.Where(IsFieldStartEvent).ToList();
            events.RemoveAll(IsFieldStartEvent);
            return removed;
        }

        private static bool IsLockStartEvent(DaifugoActionEvent actionEvent)
        {
            return actionEvent == DaifugoActionEvent.SuitLockStarted
                || actionEvent == DaifugoActionEvent.ColorLockStarted
                || actionEvent == DaifugoActionEvent.NumberLockStarted
                || actionEvent == DaifugoActionEvent.StepNumberLockStarted;
        }

        private static bool IsFieldStartEvent(DaifugoActionEvent actionEvent)
        {
            return actionEvent == DaifugoActionEvent.SuitLockStarted
                || actionEvent == DaifugoActionEvent.ColorLockStarted
                || actionEvent == DaifugoActionEvent.NumberLockStarted
                || actionEvent == DaifugoActionEvent.StepNumberLockStarted
                || actionEvent == DaifugoActionEvent.ElevenBackStarted
                || actionEvent == DaifugoActionEvent.SixReturn
                || actionEvent == DaifugoActionEvent.QueenUnlock
                || actionEvent == DaifugoActionEvent.TenSealStarted
                || actionEvent == DaifugoActionEvent.SixBarrierStarted;
        }

        // カードを出してから、選び終わるまでの手番の続き
        private sealed class PendingTurn
        {
            public PendingTurn(
                int player,
                int field,
                CardPlay play,
                bool isForbiddenFinish,
                bool clearsField,
                bool clearsFieldWithoutEightCut,
                int fiveSkipCount,
                int aceRotationCount,
                int kingPickupCount,
                int jokerClaimCount,
                int passAroundCount,
                IEnumerable<DaifugoActionEvent> removedFieldStartEvents
            )
            {
                Player = player;
                Field = field;
                Play = play;
                if (isForbiddenFinish)
                {
                    ForbiddenFinishPlayers.Add(player);
                }

                ClearsField = clearsField;
                ClearsFieldWithoutEightCut = clearsFieldWithoutEightCut;
                FiveSkipCount = fiveSkipCount;
                AceRotationCount = aceRotationCount;
                KingPickupCount = kingPickupCount;
                JokerClaimCount = jokerClaimCount;
                PassAroundCount = passAroundCount;
                RemovedFieldStartEvents = removedFieldStartEvents.ToList();
            }

            public int Player { get; }

            // 出した場の番号
            public int Field { get; }

            // 出した手
            public CardPlay Play { get; }

            // 手札がなくなった場合に、反則上がりになるプレイヤー（出したプレイヤーと、4 止め・10 返し・7 カウンターをしたプレイヤー）
            public List<int> ForbiddenFinishPlayers { get; } = new List<int>();

            // 8 切り・スペ 3 返し・砂嵐・救急車で場が流れるか（7 カウンターで 8 切りが取り消されると変わる）
            public bool ClearsField { get; set; }

            // 8 切り以外（スペ 3 返し・砂嵐・救急車）で場が流れるか
            public bool ClearsFieldWithoutEightCut { get; }

            public int FiveSkipCount { get; }

            // A 回しで、全員が渡す枚数（0 なら A 回しは起きない）
            public int AceRotationCount { get; }

            // K 拾いで、各プレイヤーが取る枚数（0 なら K 拾いは起きない）
            public int KingPickupCount { get; }

            // ジョーカー請求で、次のプレイヤーに請求するジョーカーの枚数（0 ならジョーカー請求は起きない）
            public int JokerClaimCount { get; }

            // K 牧師で、全員が次のプレイヤーに渡す枚数（0 なら K 牧師は起きない）
            public int PassAroundCount { get; }

            // K 牧師で選ぶプレイヤーを、もう決めたか
            public bool IsPassAroundPlayersDecided { get; set; }

            // K 牧師で、まだ渡すカードを選んでいないプレイヤー（選ぶ順）
            public Queue<int> PassAroundPlayers { get; } = new Queue<int>();

            // K 牧師で、選び終わったプレイヤーと選んだカード（全員が選び終わってから、同時に渡す）
            public List<(int Player, IReadOnlyList<Card> Cards)> PassAroundSelections { get; } =
                new List<(int Player, IReadOnlyList<Card> Cards)>();

            // 場が流れるので起きなかったことにした、縛り・数字縛り・11 バック・6 戻し（7 カウンターで場が流れなくなったら起きる）
            public IReadOnlyList<DaifugoActionEvent> RemovedFieldStartEvents { get; }

            // まだ選んでいないこと（選ぶ順）
            public Queue<(DaifugoChoiceKind Kind, int Count)> Choices { get; } =
                new Queue<(DaifugoChoiceKind Kind, int Count)>();

            // 4 止め・10 返し・7 カウンターで返せるプレイヤーを、もう決めたか
            public bool IsCounterPlayersDecided { get; set; }

            // 4 止め・10 返し・7 カウンターで、まだ出すかどうかを選んでいないプレイヤー（選ぶ順）
            public Queue<int> CounterPlayers { get; } = new Queue<int>();

            public PendingTurn Clone()
            {
                var clone = new PendingTurn(
                    Player,
                    Field,
                    Play,
                    isForbiddenFinish: false,
                    ClearsField,
                    ClearsFieldWithoutEightCut,
                    FiveSkipCount,
                    AceRotationCount,
                    KingPickupCount,
                    JokerClaimCount,
                    PassAroundCount,
                    RemovedFieldStartEvents
                )
                {
                    IsCounterPlayersDecided = IsCounterPlayersDecided,
                    IsPassAroundPlayersDecided = IsPassAroundPlayersDecided,
                };
                clone.PassAroundSelections.AddRange(PassAroundSelections);
                foreach (int passAroundPlayer in PassAroundPlayers)
                {
                    clone.PassAroundPlayers.Enqueue(passAroundPlayer);
                }

                clone.ForbiddenFinishPlayers.AddRange(ForbiddenFinishPlayers);
                foreach ((DaifugoChoiceKind Kind, int Count) choice in Choices)
                {
                    clone.Choices.Enqueue(choice);
                }

                foreach (int counterPlayer in CounterPlayers)
                {
                    clone.CounterPlayers.Enqueue(counterPlayer);
                }

                return clone;
            }
        }

        // 1 回の操作の結果を組み立てる
        private sealed class TurnResult
        {
            public TurnResult(int player, CardPlay play, List<DaifugoActionEvent> events)
            {
                Player = player;
                Play = play;
                Events = events;
            }

            public int Player { get; }

            public CardPlay Play { get; }

            public List<DaifugoActionEvent> Events { get; }

            public int Field { get; set; } = NoField;

            public List<int> ClearedFields { get; } = new List<int>();

            public int LastPlacePlayer { get; set; } = NoPlayer;

            public int FallenPlayer { get; set; } = NoPlayer;

            public List<int> FinishedPlayers { get; } = new List<int>();

            public List<int> SkippedPlayers { get; } = new List<int>();

            public DaifugoPendingChoice ResolvedChoice { get; set; }

            public List<Card> ChosenCards { get; set; }

            public List<CardRank> ChosenRanks { get; set; }

            public IReadOnlyList<IReadOnlyList<Card>> BombedCards { get; set; }

            public List<DaifugoExchangeRecord> RotatedCards { get; } =
                new List<DaifugoExchangeRecord>();

            public IReadOnlyList<IReadOnlyList<Card>> PickedCards { get; set; }

            public List<Card> DiscardedHandCards { get; set; }

            public DaifugoExchangeRecord JokerClaimRecord { get; set; }

            public DaifugoExchangeRecord DemandRecord { get; set; }

            public DaifugoActionResult ToActionResult(
                int nextPlayer,
                DaifugoPendingChoice pendingChoice
            )
            {
                return new DaifugoActionResult(
                    Player,
                    Play,
                    Events,
                    nextPlayer,
                    LastPlacePlayer,
                    FallenPlayer,
                    FinishedPlayers,
                    SkippedPlayers,
                    pendingChoice,
                    ResolvedChoice,
                    ChosenCards,
                    ChosenRanks,
                    BombedCards,
                    Field,
                    ClearedFields,
                    RotatedCards,
                    PickedCards,
                    DiscardedHandCards,
                    JokerClaimRecord,
                    DemandRecord
                );
            }
        }
    }
}
