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

        private readonly List<List<Card>> _hands;
        private readonly bool[] _isFinished;
        private readonly List<int> _finishOrder = new List<int>();
        private readonly List<int> _forbiddenFinishPlayers = new List<int>();
        private readonly List<int> _passedPlayers = new List<int>();
        private readonly List<Card> _playedCards = new List<Card>();
        private readonly List<DaifugoExchangeRequest> _pendingExchanges =
            new List<DaifugoExchangeRequest>();
        private readonly List<DaifugoExchangeRecord> _exchangeRecords =
            new List<DaifugoExchangeRecord>();
        private readonly List<DaifugoActionResult> _history = new List<DaifugoActionResult>();
        private List<CardSuit> _lockedSuits = new List<CardSuit>();
        private int _consecutivePassCount;
        private int _startPlayerAfterExchange = NoPlayer;

        // カード交換の後に、このカードを持っているプレイヤーから始める（なければ null）
        private Card? _startCardAfterExchange;

        // 最初の手番を決めるカードを複数のプレイヤーが持っている時に、探し始めるプレイヤー
        private int _startTieBreakPlayer;

        // カードを出した後、選ぶのを待っている間の、手番の続き（なければ null）
        private PendingTurn _pendingTurn;

        public int PlayerCount => _hands.Count;

        // このゲームのルール設定
        public DaifugoRuleSettings Settings { get; }

        public DaifugoPhase Phase { get; private set; }

        // 手番のプレイヤー（Playing 以外は NoPlayer）
        public int CurrentPlayer { get; private set; } = NoPlayer;

        // 場に出ているカード（場が空なら null）
        public CardPlay FieldPlay { get; private set; }

        // 場に最後にカードを出したプレイヤー（場が空なら NoPlayer）
        public int FieldPlayer { get; private set; } = NoPlayer;

        // 革命中か（カードの強さが逆になっている）。場が流れても続き、ゲームが終わるまで続く
        public bool IsRevolution { get; private set; }

        // 11 バック中か（場が流れるまで、カードの強さが逆になっている）
        public bool IsElevenBack { get; private set; }

        // 今、カードの強さが逆になっているか（革命と 11 バックが両方起きていると、元に戻る）
        public bool IsStrengthReversed => IsRevolution != IsElevenBack;

        // 縛られているスート（縛られていなければ空）。場が流れると解除される
        public IReadOnlyList<CardSuit> LockedSuits => _lockedSuits.AsReadOnly();

        public bool IsSuitLocked => _lockedSuits.Count > 0;

        // 数字縛りで、場の手が表す数字（縛られていなければ null）。場が流れると解除される
        public CardRank? LockedRank { get; private set; }

        public bool IsNumberLocked => LockedRank != null;

        // 9 リバースで、手番の回る向きが逆になっているか（番号の大きい順に回る）。場が流れると元に戻る
        public bool IsTurnOrderReversed { get; private set; }

        // カードを出した後に、出したプレイヤーが選ぶのを待っていること（7 渡し・10 捨て・Q ボンバー。なければ null）
        // 選ぶまで Play() / Pass() はできず、GiveCards() / DiscardCards() / BombRanks() で選ぶ
        public DaifugoPendingChoice PendingChoice { get; private set; }

        // 今の場の状況（DaifugoRules で出せるかを判定する時に渡す）
        public DaifugoPlayContext PlayContext =>
            new DaifugoPlayContext(
                Settings,
                FieldPlay,
                IsStrengthReversed,
                _lockedSuits,
                LockedRank
            );

        // 場が流れてからパスしたプレイヤー（パスした順。パスの後に出したプレイヤーは除く）。場が流れると空になる
        // DaifugoRuleSettings.IsPassLockoutEnabled の場合、ここにいるプレイヤーには場が流れるまで手番が回らない
        public IReadOnlyList<int> PassedPlayers => _passedPlayers.AsReadOnly();

        // 上がった順のプレイヤー番号（先頭が 1 位）
        public IReadOnlyList<int> FinishOrder => _finishOrder.AsReadOnly();

        // このゲームで場に出たカード（出した順）。CPU が残りのカードを数える時などに使う
        public IReadOnlyList<Card> PlayedCards => _playedCards.AsReadOnly();

        // 前のゲームの結果（1 ゲーム目は null）
        public DaifugoGameResult PreviousResult { get; }

        // 都落ちしたプレイヤー（いなければ NoPlayer）。上がった扱いで手番は回らず、ゲームが終わると最下位になる
        public int FallenPlayer { get; private set; } = NoPlayer;

        // 反則上がり（禁止のカードで上がった）したプレイヤー（反則した順）。上がった扱いで手番は回らず、
        // ゲームが終わると、先に反則したプレイヤーから最下位・その 1 つ上…の順位になる（都落ちしたプレイヤーより下）
        public IReadOnlyList<int> ForbiddenFinishPlayers => _forbiddenFinishPlayers.AsReadOnly();

        // カード交換で、まだ渡していない分
        public IReadOnlyList<DaifugoExchangeRequest> PendingExchanges =>
            _pendingExchanges.AsReadOnly();

        // カード交換で渡したカード（渡した順）
        public IReadOnlyList<DaifugoExchangeRecord> ExchangeRecords =>
            _exchangeRecords.AsReadOnly();

        // 天変地異で、カード交換の代わりに大貧民と大富豪の手札を全て入れ替えたか
        // 入れ替えたカードは ExchangeRecords に入る（大貧民 → 大富豪、大富豪 → 大貧民の順）
        public bool IsCataclysm { get; private set; }

        // このゲームで行われた操作の結果（Play / Pass / GiveCards / DiscardCards / BombRanks / ResolveChoice の戻り値。行われた順）
        // カード交換（ExchangeRecords）は含まない。他のプレイヤーに見せる場合は DaifugoPlayerView.History を使う
        public IReadOnlyList<DaifugoActionResult> History => _history.AsReadOnly();

        private DaifugoGame(
            List<List<Card>> hands,
            DaifugoRuleSettings settings,
            DaifugoGameResult previousResult
        )
        {
            _hands = hands;
            Settings = settings;
            _isFinished = new bool[hands.Count];
            PreviousResult = previousResult;
            foreach (List<Card> hand in _hands)
            {
                hand.Sort(Card.CompareByStrength);
            }
        }

        // 複製（Clone() 用）。手札・場・履歴など、全ての状態を写す（中身を変えない型は同じものを使う）
        private DaifugoGame(DaifugoGame source)
        {
            _hands = source._hands.Select(hand => hand.ToList()).ToList();
            _isFinished = (bool[])source._isFinished.Clone();
            _finishOrder.AddRange(source._finishOrder);
            _forbiddenFinishPlayers.AddRange(source._forbiddenFinishPlayers);
            _passedPlayers.AddRange(source._passedPlayers);
            _playedCards.AddRange(source._playedCards);
            _pendingExchanges.AddRange(source._pendingExchanges);
            _exchangeRecords.AddRange(source._exchangeRecords);
            _history.AddRange(source._history);
            _lockedSuits = source._lockedSuits.ToList();
            _consecutivePassCount = source._consecutivePassCount;
            _startPlayerAfterExchange = source._startPlayerAfterExchange;
            _startCardAfterExchange = source._startCardAfterExchange;
            _startTieBreakPlayer = source._startTieBreakPlayer;
            _pendingTurn = source._pendingTurn?.Clone();
            Settings = source.Settings;
            Phase = source.Phase;
            CurrentPlayer = source.CurrentPlayer;
            FieldPlay = source.FieldPlay;
            FieldPlayer = source.FieldPlayer;
            IsRevolution = source.IsRevolution;
            IsElevenBack = source.IsElevenBack;
            LockedRank = source.LockedRank;
            IsTurnOrderReversed = source.IsTurnOrderReversed;
            PendingChoice = source.PendingChoice;
            PreviousResult = source.PreviousResult;
            FallenPlayer = source.FallenPlayer;
            IsCataclysm = source.IsCataclysm;
        }

        // 今の状態をそのまま写した、別のゲームを作る。複製を進めても元のゲームは変わらない
        // 先読み（手を試す）や、待った（操作の前に複製しておき、戻す時に使う）などに使う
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
            var game = new DaifugoGame(hands, settings, previousResult: null);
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
        // 身分が下のプレイヤーは、強いカードを自動で渡す。身分が上のプレイヤーが渡すカードは GiveExchangeCards() で選ぶ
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
            var game = new DaifugoGame(hands, settings, previousResult);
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
        public static DaifugoGame FromHands(
            IReadOnlyList<IReadOnlyList<Card>> hands,
            int startPlayer,
            DaifugoRuleSettings settings,
            DaifugoGameResult previousResult = null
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
                previousResult
            );
            game.StartPlaying(startPlayer);
            return game;
        }

        // プレイヤーの手札（弱い順）
        public IReadOnlyList<Card> GetHand(int player)
        {
            ValidatePlayer(player);
            return _hands[player].AsReadOnly();
        }

        // 上がったか（都落ち・反則上がりで抜けたプレイヤーも true）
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

        // プレイヤーが今出せる手（手番でない・選ぶのを待っている場合は空）
        public IReadOnlyList<CardPlay> GetLegalPlays(int player)
        {
            ValidatePlayer(player);
            if (!CanAct(player))
            {
                return new List<CardPlay>();
            }

            return DaifugoRules.GetLegalPlays(_hands[player], PlayContext);
        }

        // 禁止上がりが有効で、play を出すと禁止のカードで上がる（反則上がりになる）か
        public bool IsForbiddenFinish(int player, CardPlay play)
        {
            ValidatePlayer(player);
            if (play == null)
            {
                throw new ArgumentNullException(nameof(play));
            }

            return play.Count == _hands[player].Count
                && DaifugoRules.IsForbiddenFinishPlay(play, PlayContext);
        }

        // 禁止上がりが有効で、play を出すと残りの手札が禁止のカードだけになる（後で反則上がりになる）か
        // 11 バックは場が流れると戻るので、革命の状態だけで判定する
        public bool LeavesOnlyForbiddenCards(int player, CardPlay play)
        {
            ValidatePlayer(player);
            return DaifugoRules.LeavesOnlyForbiddenCards(
                _hands[player],
                play,
                IsRevolution,
                Settings
            );
        }

        // 選んだカードを今出せる場合は、その出し方を返す（出せない場合は null）
        // 出し方が複数ある場合は FindPlays() の先頭（Group を優先し、今の強さの向きで一番強いもの）
        public CardPlay FindPlay(int player, IReadOnlyList<Card> cards)
        {
            return FindPlays(player, cards).FirstOrDefault();
        }

        // 選んだカードを今出せる出し方を全て返す（出せない場合は空。並び順は DaifugoRules.FindPlays() と同じ）
        // ジョーカーの補い方が違うものは別の出し方になるので、プレイヤーに補い方を選ばせる場合に使う
        public IReadOnlyList<CardPlay> FindPlays(int player, IReadOnlyList<Card> cards)
        {
            ValidatePlayer(player);
            if (
                !CanAct(player)
                || cards == null
                || cards.Count == 0
                || !DaifugoRules.ContainsAll(_hands[player], cards)
            )
            {
                return Array.Empty<CardPlay>();
            }

            return DaifugoRules.FindPlays(cards, PlayContext);
        }

        // パスできるか（自分の手番で、場にカードが出ている時だけ。場が空の時は必ず出す）
        public bool CanPass(int player)
        {
            ValidatePlayer(player);
            return CanAct(player) && FieldPlay != null;
        }

        // カードを出す。出せない場合は InvalidOperationException
        public DaifugoActionResult Play(int player, IReadOnlyList<Card> cards)
        {
            CardPlay play = FindPlay(player, cards);
            if (play == null)
            {
                throw new InvalidOperationException(
                    $"Player {player} cannot play these cards: {CardNotation.Format(cards ?? Array.Empty<Card>())}"
                );
            }

            return Play(player, play);
        }

        // GetLegalPlays() / FindPlay() で得た出し方でカードを出す。出せない場合は InvalidOperationException
        // 禁止のカードで上がった場合（反則上がり）は、上がりと認めず、抜けてゲームの最後に最下位側の順位になる
        // 7 渡し・10 捨て・Q ボンバーが起きた場合は、結果の PendingChoice で選ぶことを返し、選び終わるまで手番は進まない
        public DaifugoActionResult Play(int player, CardPlay play)
        {
            ValidatePlayer(player);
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

            DaifugoPlayContext context = PlayContext;
            if (
                !DaifugoRules.ContainsAll(_hands[player], play.Cards)
                || !DaifugoRules.CanBeat(play, context)
            )
            {
                throw new InvalidOperationException($"Player {player} cannot play {play}");
            }

            // 反則上がりは、出す前の場と強さで判定する
            bool isForbiddenFinish = IsForbiddenFinish(player, play);

            foreach (Card card in play.Cards)
            {
                _hands[player].Remove(card);
            }

            // 起きたこと（起きた順）
            var events = new List<DaifugoActionEvent>();

            // スペ 3 返し・縛り・場が流れるかは、場に出ている手と比べるので、場を入れ替える前に判定する
            bool isSpadeThreeReturn = DaifugoRules.CausesSpadeThreeReturn(
                play,
                FieldPlay,
                Settings
            );
            bool clearsField = DaifugoRules.CausesFieldClear(play, FieldPlay, Settings);
            if (Settings.IsSuitLockEnabled && !IsSuitLocked)
            {
                _lockedSuits = DaifugoRules.GetNewSuitLock(play, context).ToList();
                if (IsSuitLocked)
                {
                    events.Add(DaifugoActionEvent.SuitLockStarted);
                }
            }

            // 数字縛り中は、出した手の数字（ジョーカーだけの手は、縛られた数字の次の数字）で縛り直す
            if (LockedRank != null)
            {
                LockedRank = play.IsJokerOnly
                    ? DaifugoRules.GetNextRank(LockedRank.Value, IsStrengthReversed)
                    : play.LowestRank;
            }
            else if (Settings.IsNumberLockEnabled)
            {
                LockedRank = DaifugoRules.GetNewNumberLock(play, context);
                if (LockedRank != null)
                {
                    events.Add(DaifugoActionEvent.NumberLockStarted);
                }
            }

            _playedCards.AddRange(play.Cards);
            FieldPlay = play;
            FieldPlayer = player;
            _consecutivePassCount = 0;
            _passedPlayers.Remove(player);

            if (isSpadeThreeReturn)
            {
                events.Add(DaifugoActionEvent.SpadeThreeReturn);
            }

            if (DaifugoRules.CausesEightCut(play, Settings))
            {
                events.Add(DaifugoActionEvent.EightCut);
            }

            if (DaifugoRules.CausesSandstorm(play, Settings))
            {
                events.Add(DaifugoActionEvent.Sandstorm);
            }

            if (DaifugoRules.CausesAmbulance(play, Settings))
            {
                events.Add(DaifugoActionEvent.Ambulance);
            }

            // 革命は、出した手そのものは革命前の強さで判定し、出した後から強さが逆になる
            if (DaifugoRules.CausesRevolution(play, Settings))
            {
                IsRevolution = !IsRevolution;
                events.Add(DaifugoActionEvent.RevolutionToggled);
            }

            // 11 バックも、出した後から場が流れるまで強さが逆になる（11 バック中に J を出しても変わらない）
            // 6 戻し: 11 バック中に 6 を含む手を出すと、出した後から 11 バックが終わる（J と 6 を両方含む手でも終わる）
            if (IsElevenBack)
            {
                if (DaifugoRules.CausesSixReturn(play, Settings))
                {
                    IsElevenBack = false;
                    events.Add(DaifugoActionEvent.SixReturn);
                }
            }
            else if (DaifugoRules.CausesElevenBack(play, Settings))
            {
                IsElevenBack = true;
                events.Add(DaifugoActionEvent.ElevenBackStarted);
            }

            // 9 リバースは、出した後から場が流れるまで手番の回る向きが逆になる（もう一度出すと元に戻る）
            if (
                Settings.IsNineReverseEnabled
                && DaifugoRules.GetRankCount(play, Settings.NineReverseRanks) > 0
            )
            {
                IsTurnOrderReversed = !IsTurnOrderReversed;
                events.Add(DaifugoActionEvent.NineReverse);
            }

            // 8 切りなどで場が流れる場合、同時に始まった縛り・数字縛り・11 バック（6 戻し）は起きなかったことにする
            // （7 渡しなどで選ぶのを待つ場合も、先に除いておく）
            if (clearsField)
            {
                RemoveFieldStartEvents(events);
            }

            var turn = new PendingTurn(
                player,
                isForbiddenFinish,
                clearsField,
                fiveSkipCount: Settings.IsFiveSkipEnabled
                    ? DaifugoRules.GetRankCount(play, Settings.FiveSkipRanks)
                    : 0
            );

            // 7 渡し・10 捨て・Q ボンバーは、手札が残っている時だけ、この順に選ぶ
            if (_hands[player].Count > 0)
            {
                AddChoice(
                    turn,
                    DaifugoChoiceKind.GiveCards,
                    Settings.IsSevenPassEnabled,
                    play,
                    Settings.SevenPassRanks,
                    events,
                    DaifugoActionEvent.SevenPass
                );
                AddChoice(
                    turn,
                    DaifugoChoiceKind.DiscardCards,
                    Settings.IsTenDiscardEnabled,
                    play,
                    Settings.TenDiscardRanks,
                    events,
                    DaifugoActionEvent.TenDiscard
                );
                AddChoice(
                    turn,
                    DaifugoChoiceKind.BombRanks,
                    Settings.IsQueenBomberEnabled,
                    play,
                    Settings.QueenBomberRanks,
                    events,
                    DaifugoActionEvent.QueenBomber
                );
            }

            _pendingTurn = turn;
            return ContinueTurn(new TurnResult(player, play, events));
        }

        // 選ぶのを待っていること（PendingChoice）に、選んだものを渡す。種類に応じて GiveCards() / DiscardCards() / BombRanks() と同じことをする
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
                case DaifugoChoiceKind.DiscardCards:
                    return DiscardCards(player, answer.Cards);
                case DaifugoChoiceKind.BombRanks:
                    return BombRanks(player, answer.Ranks);
                default:
                    throw new InvalidOperationException(
                        $"Unsupported choice kind: {PendingChoice.Kind}"
                    );
            }
        }

        // 7 渡し: 次のプレイヤーに渡すカードを、手札から PendingChoice.Count 枚選ぶ。選べない場合は InvalidOperationException
        public DaifugoActionResult GiveCards(int player, IReadOnlyList<Card> cards)
        {
            DaifugoPendingChoice choice = ValidateCardChoice(
                player,
                cards,
                DaifugoChoiceKind.GiveCards
            );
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

        // パスする。パスできない場合は InvalidOperationException
        // 場に出したプレイヤー以外の全員が続けてパスすると、場が流れる
        // （パスしたら出せないルールでは、場に出したプレイヤー以外の全員がパスし終わると、場が流れる）
        // 次は場に出したプレイヤーから（そのプレイヤーが上がっていた場合は、その次のプレイヤーから）
        public DaifugoActionResult Pass(int player)
        {
            if (!CanPass(player))
            {
                throw new InvalidOperationException($"Player {player} cannot pass");
            }

            MarkPassed(player);
            bool isFieldCleared = AreAllRespondersDone();
            CurrentPlayer = isFieldCleared ? ClearFieldAndGetLeader() : GetNextResponder(player);
            return Record(
                new DaifugoActionResult(
                    player,
                    play: null,
                    isFieldCleared
                        ? new[] { DaifugoActionEvent.FieldCleared }
                        : Array.Empty<DaifugoActionEvent>(),
                    CurrentPlayer
                )
            );
        }

        // カード交換で、身分が上のプレイヤーが渡すカードを選ぶ。渡せない場合は InvalidOperationException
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
                || !DaifugoRules.ContainsAll(_hands[player], cards)
            )
            {
                throw new InvalidOperationException(
                    $"Player {player} must choose {request.CardCount} cards from the hand: {CardNotation.Format(cards)}"
                );
            }

            _pendingExchanges.Remove(request);
            TransferCards(request.Giver, request.Receiver, cards);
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

        // 山札をシャッフルして 1 枚ずつ配る。配り始めはランダムに決め、割り切れない分は配り始めに近いプレイヤーが多く持つ
        // DaifugoRuleSettings.HandCardCount が決まっている場合は、その枚数ずつ配り、残りは使わない
        private static List<List<Card>> Deal(DaifugoRuleSettings settings, IRandomSource random)
        {
            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }

            int playerCount = settings.PlayerCount;
            List<Card> deck = settings.DeckCards.ToList();
            Deck.Shuffle(deck, random);
            var hands = new List<List<Card>>();
            for (int player = 0; player < playerCount; player++)
            {
                hands.Add(new List<Card>());
            }

            int dealStartPlayer = random.Next(playerCount);
            int dealCount =
                settings.HandCardCount == DaifugoRuleSettings.DealAllCards
                    ? deck.Count
                    : settings.HandCardCount * playerCount;
            for (int index = 0; index < dealCount; index++)
            {
                hands[(dealStartPlayer + index) % playerCount].Add(deck[index]);
            }

            return hands;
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

        // 身分が下のプレイヤーは強いカードを自動で渡し、身分が上のプレイヤーが渡す分を待ちに入れる
        private void AddExchange(DaifugoTitle richTitle, DaifugoTitle poorTitle, int cardCount)
        {
            int richPlayer = PreviousResult.FindPlayer(richTitle);
            int poorPlayer = PreviousResult.FindPlayer(poorTitle);
            // 身分が下のプレイヤーの手札より多くは渡せない（人数が多くて手札が少ない場合）
            cardCount = Math.Min(cardCount, poorPlayer == NoPlayer ? 0 : _hands[poorPlayer].Count);
            if (richPlayer == NoPlayer || poorPlayer == NoPlayer || cardCount == 0)
            {
                return;
            }

            IReadOnlyList<Card> strongestCards = DaifugoRules.GetStrongestCards(
                _hands[poorPlayer],
                cardCount
            );
            TransferCards(poorPlayer, richPlayer, strongestCards);
            _pendingExchanges.Add(new DaifugoExchangeRequest(richPlayer, poorPlayer, cardCount));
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

        private void EndGame()
        {
            // 最後まで残ったプレイヤーの下に、都落ちしたプレイヤー、反則上がりしたプレイヤー（後に反則した順）が並ぶ
            if (FallenPlayer != NoPlayer)
            {
                _finishOrder.Add(FallenPlayer);
            }

            for (int index = _forbiddenFinishPlayers.Count - 1; index >= 0; index--)
            {
                _finishOrder.Add(_forbiddenFinishPlayers[index]);
            }

            Phase = DaifugoPhase.Finished;
            CurrentPlayer = NoPlayer;
            ClearField();
        }

        private void ClearField()
        {
            _lockedSuits.Clear();
            LockedRank = null;
            IsElevenBack = false;
            IsTurnOrderReversed = false;
            FieldPlay = null;
            FieldPlayer = NoPlayer;
            _consecutivePassCount = 0;
            _passedPlayers.Clear();
        }

        // 場を流し、次に出すプレイヤー（場に出したプレイヤー。上がっていた場合は、その次のプレイヤー）を返す
        // 次のプレイヤーは、流れる前の手番の向きで決める
        private int ClearFieldAndGetLeader()
        {
            int fieldPlayer = FieldPlayer;
            int leader = _isFinished[fieldPlayer] ? GetNextActivePlayer(fieldPlayer) : fieldPlayer;
            ClearField();
            return leader;
        }

        // 最初の手番を決めるカードを複数のプレイヤーが持つ可能性がある場合だけ、探し始めるプレイヤーをランダムに決める
        // （同じカードが山札に複数ある・山札にない・配られないことがある場合。通常の山札では乱数を使わない）
        private void DecideStartTieBreak(Card startCard, IRandomSource random)
        {
            bool isUniqueHolder =
                Settings.DeckCards.Count(card => card == startCard) == 1
                && Settings.HandCardCount == DaifugoRuleSettings.DealAllCards;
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
        private DaifugoActionResult ContinueTurn(TurnResult result)
        {
            PendingTurn turn = _pendingTurn;
            int player = turn.Player;
            if (turn.Choices.Count > 0 && _hands[player].Count > 0)
            {
                (DaifugoChoiceKind kind, int count) = turn.Choices.Peek();
                PendingChoice = new DaifugoPendingChoice(
                    kind,
                    player,
                    // Q ボンバーで指定できる数字の数は、数字の種類の数まで
                    kind == DaifugoChoiceKind.BombRanks
                        ? Math.Min(count, Card.NumberRanks.Count)
                        : Math.Min(count, _hands[player].Count),
                    kind == DaifugoChoiceKind.GiveCards ? GetNextActivePlayer(player) : NoPlayer
                );
                return Record(result.ToActionResult(player, PendingChoice));
            }

            // 手札がなくなって、残りを選べなくなった場合も、ここで終える
            turn.Choices.Clear();
            _pendingTurn = null;
            return CompleteTurn(turn, result);
        }

        // カードを出して（選び終わって）からの続き: 上がり・ゲーム終了・場が流れる・5 スキップ・次の手番
        private DaifugoActionResult CompleteTurn(PendingTurn turn, TurnResult result)
        {
            int player = turn.Player;
            List<DaifugoActionEvent> events = result.Events;
            if (FinishEmptyHands(turn, result))
            {
                return Record(result.ToActionResult(NoPlayer, null));
            }

            if (ActivePlayerCount <= 1)
            {
                result.LastPlacePlayer = Array.FindIndex(_isFinished, isFinished => !isFinished);
                if (result.LastPlacePlayer != NoPlayer)
                {
                    Finish(result.LastPlacePlayer);
                }

                // ゲームが終わると場は片付くので、同時に始まった縛り・11 バックは起きなかったことにする
                EndGame();
                RemoveFieldStartEvents(events);
                events.Add(DaifugoActionEvent.GameOver);
                return Record(result.ToActionResult(NoPlayer, null));
            }

            // 8 切り・スペ 3 返し・砂嵐・救急車の場合は場が流れ、出したプレイヤーから再開する（上がっていた場合は、その次のプレイヤーから）
            if (turn.ClearsField)
            {
                CurrentPlayer = ClearFieldAndGetLeader();
                RemoveFieldStartEvents(events);
                events.Add(DaifugoActionEvent.FieldCleared);
                return Record(result.ToActionResult(CurrentPlayer, null));
            }

            // 5 スキップ: 次のプレイヤーから順に、5 の枚数だけ飛ばす（パスした扱い）
            int lastPlayer = player;
            if (turn.FiveSkipCount > 0)
            {
                for (int count = 0; count < turn.FiveSkipCount && !AreAllRespondersDone(); count++)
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
            }

            // 他に出せるプレイヤーが残っていない場合（パスしたら出せないルールや、5 スキップで全員を飛ばした場合）も、場が流れる
            if (AreAllRespondersDone())
            {
                CurrentPlayer = ClearFieldAndGetLeader();
                RemoveFieldStartEvents(events);
                events.Add(DaifugoActionEvent.FieldCleared);
            }
            else
            {
                CurrentPlayer = GetNextResponder(lastPlayer);
            }

            return Record(result.ToActionResult(CurrentPlayer, null));
        }

        // 手札がなくなったプレイヤーを上がらせる（出したプレイヤーから、手番の回る順に）。下剋上でゲームが終わったら true
        private bool FinishEmptyHands(PendingTurn turn, TurnResult result)
        {
            int player = turn.Player;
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
                if (target == player && turn.IsForbiddenFinish)
                {
                    _isFinished[target] = true;
                    _forbiddenFinishPlayers.Add(target);
                    result.Events.Add(DaifugoActionEvent.ForbiddenFinish);
                    continue;
                }

                Finish(target);
                result.FinishedPlayers.Add(target);
                if (target == player)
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

            return false;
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
            ClearField();
            return true;
        }

        // 操作の結果を履歴に加えて、そのまま返す
        private DaifugoActionResult Record(DaifugoActionResult result)
        {
            _history.Add(result);
            return result;
        }

        // 場が流れた・ゲームが終わった時は、同時に始まった縛り・数字縛り・11 バックと、6 戻しは起きなかったことにする
        private static void RemoveFieldStartEvents(List<DaifugoActionEvent> events)
        {
            events.Remove(DaifugoActionEvent.SuitLockStarted);
            events.Remove(DaifugoActionEvent.NumberLockStarted);
            events.Remove(DaifugoActionEvent.ElevenBackStarted);
            events.Remove(DaifugoActionEvent.SixReturn);
        }

        // カードを出してから、選び終わるまでの手番の続き
        private sealed class PendingTurn
        {
            public PendingTurn(
                int player,
                bool isForbiddenFinish,
                bool clearsField,
                int fiveSkipCount
            )
            {
                Player = player;
                IsForbiddenFinish = isForbiddenFinish;
                ClearsField = clearsField;
                FiveSkipCount = fiveSkipCount;
            }

            public int Player { get; }

            // 出した手で手札がなくなった場合に、反則上がりになるか
            public bool IsForbiddenFinish { get; }

            // 8 切り・スペ 3 返し・砂嵐・救急車で場が流れるか
            public bool ClearsField { get; }

            public int FiveSkipCount { get; }

            // まだ選んでいないこと（選ぶ順）
            public Queue<(DaifugoChoiceKind Kind, int Count)> Choices { get; } =
                new Queue<(DaifugoChoiceKind Kind, int Count)>();

            public PendingTurn Clone()
            {
                var clone = new PendingTurn(Player, IsForbiddenFinish, ClearsField, FiveSkipCount);
                foreach ((DaifugoChoiceKind Kind, int Count) choice in Choices)
                {
                    clone.Choices.Enqueue(choice);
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

            public int LastPlacePlayer { get; set; } = NoPlayer;

            public int FallenPlayer { get; set; } = NoPlayer;

            public List<int> FinishedPlayers { get; } = new List<int>();

            public List<int> SkippedPlayers { get; } = new List<int>();

            public DaifugoPendingChoice ResolvedChoice { get; set; }

            public List<Card> ChosenCards { get; set; }

            public List<CardRank> ChosenRanks { get; set; }

            public IReadOnlyList<IReadOnlyList<Card>> BombedCards { get; set; }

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
                    BombedCards
                );
            }
        }
    }
}
