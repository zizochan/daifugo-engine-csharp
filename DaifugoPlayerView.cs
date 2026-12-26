using System;
using System.Collections.Generic;
using System.Linq;

namespace Zizo.Daifugo
{
    // CPU に見せてよい情報だけを抜き出したもの。他のプレイヤーの手札の中身は含めない（枚数だけ）
    // Create() で、ゲームの今の状態から作る
    public sealed class DaifugoPlayerView
    {
        public int Player { get; }

        // 自分の手札（弱い順）
        public IReadOnlyList<Card> Hand { get; }

        // この情報がどの場から見たものか（場の番号）。場の状態と LegalPlays は、この場のもの
        public int Field { get; }

        // 場に出ているカード（場が空なら null）
        public CardPlay FieldPlay { get; }

        // 場に最後にカードを出したプレイヤー（場が空なら DaifugoGame.NoPlayer）
        public int FieldPlayer { get; }

        // 革命中か（カードの強さが逆になっている）
        public bool IsRevolution { get; }

        // 11 バック中か（場が流れるまで、カードの強さが逆になっている）
        public bool IsElevenBack { get; }

        // 今、カードの強さが逆になっているか（革命と 11 バックが両方起きていると、元に戻る）
        public bool IsStrengthReversed => IsRevolution != IsElevenBack;

        // 縛られているスート（縛られていなければ空）
        public IReadOnlyList<CardSuit> LockedSuits { get; }

        // 色縛りで縛られている色の組み合わせ（縛られていなければ空）
        public IReadOnlyList<CardColor> LockedColors { get; }

        // 数字縛りで、場の手が表す数字（縛られていなければ null）
        public CardRank? LockedRank { get; }

        // 数字縛りの差（数字縛りは 1、差の数字縛りは DaifugoRuleSettings.StepNumberLockSteps のうち、縛りになった時の差。縛られていなければ 0）
        public int LockedRankStep { get; }

        // 偶奇場で、今出せるカードが奇数か偶数か（偶奇場でなければ null）
        public DaifugoParity? FieldParity { get; }

        // 10 封じ中か（一番強い数字（強さが逆の時は一番弱い数字）とジョーカーを含む手を出せない）
        public bool IsTenSealed { get; }

        // 6 バリア中か（特殊カードの効果が起きない）
        public bool IsSixBarrier { get; }

        // 9 リバースで、手番の回る向きが逆になっているか
        public bool IsTurnOrderReversed { get; }

        // 自分が選ぶのを待っていること（7 渡し・9 戻し・10 捨て・Q ボンバー・K 牧師など。なければ null）
        public DaifugoPendingChoice PendingChoice { get; }

        // 今の場の状況（DaifugoRules で出せるかを判定する時に渡す）
        public DaifugoPlayContext PlayContext =>
            new DaifugoPlayContext(
                Settings,
                FieldPlay,
                IsStrengthReversed,
                LockedSuits,
                LockedRank,
                LockedRankStep,
                FieldParity,
                IsTenSealed,
                IsSixBarrier,
                LockedColors
            );

        // プレイヤー番号ごとの手札の枚数
        public IReadOnlyList<int> HandCounts { get; }

        // 上がった順のプレイヤー番号
        public IReadOnlyList<int> FinishOrder { get; }

        // このゲームで場に出たカード
        public IReadOnlyList<Card> PlayedCards { get; }

        // 今出せる手（弱い順。手番でなければ空）
        public IReadOnlyList<CardPlay> LegalPlays { get; }

        public bool CanPass { get; }

        // このゲームのルール設定（特殊ルールの有無など）
        public DaifugoRuleSettings Settings { get; }

        // 前のゲームの結果（各プレイヤーの身分。1 ゲーム目は null）。全員に公開されている情報
        public DaifugoGameResult PreviousResult { get; }

        // 都落ちしたプレイヤー（いなければ DaifugoGame.NoPlayer）。手札は残っているが、もう手番は回らない
        public int FallenPlayer { get; }

        // 場が流れてからパスしたプレイヤー（パスした順。パスの後に出したプレイヤーは除く）
        // パスしたら出せないルールでは、場が流れるまで手番が回らない
        public IReadOnlyList<int> PassedPlayers { get; }

        // 反則上がりしたプレイヤー（反則した順）。手札は出し切っているが上がりとは認められず、ゲームが終わると最下位側の順位になる
        public IReadOnlyList<int> ForbiddenFinishPlayers { get; }

        // リタイアしたプレイヤー（リタイアした順）。手札は残っているが、もう手番は回らない
        public IReadOnlyList<int> RetiredPlayers { get; }

        // カード交換のうち、自分が渡した・受け取った分（渡した順。天変地異で入れ替えた分も含む）
        // 他のプレイヤーどうしの交換は、誰も見られないので含めない
        public IReadOnlyList<DaifugoExchangeRecord> ExchangeRecords { get; }

        // このゲームで行われた操作の結果（行われた順。DaifugoGame.History のうち、自分に見せてよい形）
        // 7 渡し・9 戻しで渡したカード（ChosenCards）は、自分が渡した・受け取った場合だけ見える
        public IReadOnlyList<DaifugoActionResult> History { get; }

        internal DaifugoPlayerView(
            int player,
            IReadOnlyList<Card> hand,
            CardPlay fieldPlay,
            int fieldPlayer,
            IReadOnlyList<int> handCounts,
            IReadOnlyList<int> finishOrder,
            IReadOnlyList<Card> playedCards,
            IReadOnlyList<CardPlay> legalPlays,
            bool canPass,
            DaifugoRuleSettings settings = null,
            bool isRevolution = false,
            IReadOnlyList<CardSuit> lockedSuits = null,
            bool isElevenBack = false,
            DaifugoGameResult previousResult = null,
            int fallenPlayer = DaifugoGame.NoPlayer,
            IReadOnlyList<int> passedPlayers = null,
            CardRank? lockedRank = null,
            bool isTurnOrderReversed = false,
            DaifugoPendingChoice pendingChoice = null,
            IReadOnlyList<int> forbiddenFinishPlayers = null,
            IReadOnlyList<DaifugoExchangeRecord> exchangeRecords = null,
            IReadOnlyList<DaifugoActionResult> history = null,
            int lockedRankStep = 0,
            IReadOnlyList<int> retiredPlayers = null,
            int field = 0,
            DaifugoParity? fieldParity = null,
            bool isTenSealed = false,
            bool isSixBarrier = false,
            IReadOnlyList<CardColor> lockedColors = null
        )
        {
            // リストは全て読み取り専用で持つ（CPU などに渡しても書き換えられないように）
            Player = player;
            Field = field;
            Hand = ReadOnlyLists.From(hand);
            FieldPlay = fieldPlay;
            FieldPlayer = fieldPlayer;
            HandCounts = ReadOnlyLists.From(handCounts);
            FinishOrder = ReadOnlyLists.From(finishOrder);
            PlayedCards = ReadOnlyLists.From(playedCards);
            LegalPlays = ReadOnlyLists.From(legalPlays);
            CanPass = canPass;
            // 省略した場合は既定の設定
            Settings = settings ?? DaifugoRuleSettings.Default;
            IsRevolution = isRevolution;
            LockedSuits = ReadOnlyLists.From(lockedSuits);
            LockedColors = ReadOnlyLists.From(lockedColors);
            IsElevenBack = isElevenBack;
            PreviousResult = previousResult;
            FallenPlayer = fallenPlayer;
            PassedPlayers = ReadOnlyLists.From(passedPlayers);
            LockedRank = lockedRank;
            LockedRankStep = lockedRankStep;
            FieldParity = fieldParity;
            IsTenSealed = isTenSealed;
            IsSixBarrier = isSixBarrier;
            IsTurnOrderReversed = isTurnOrderReversed;
            PendingChoice = pendingChoice;
            ForbiddenFinishPlayers = ReadOnlyLists.From(forbiddenFinishPlayers);
            RetiredPlayers = ReadOnlyLists.From(retiredPlayers);
            ExchangeRecords = ReadOnlyLists.From(exchangeRecords);
            History = ReadOnlyLists.From(history);
        }

        // 場が複数ある時に、場ごとに 1 つずつ作る（DaifugoCpuStrategy.ChooseMove() に渡す）
        public static IReadOnlyList<DaifugoPlayerView> CreateForAllFields(
            DaifugoGame game,
            int player
        )
        {
            if (game == null)
            {
                throw new ArgumentNullException(nameof(game));
            }

            return Enumerable
                .Range(0, game.Fields.Count)
                .Select(field => Create(game, player, field))
                .ToList();
        }

        // field を省略すると、選ぶのを待っている時（PendingChoice）はそのきっかけになった場、それ以外は最初の場から見たものになる
        public static DaifugoPlayerView Create(DaifugoGame game, int player, int? field = null)
        {
            if (game == null)
            {
                throw new ArgumentNullException(nameof(game));
            }

            int fieldIndex = field ?? game.PendingChoice?.Field ?? 0;
            DaifugoPlayContext context = game.GetPlayContext(fieldIndex);
            DaifugoField fieldState = game.Fields[fieldIndex];
            return new DaifugoPlayerView(
                player,
                game.GetHand(player).ToList(),
                context.FieldPlay,
                fieldState.Player,
                Enumerable
                    .Range(0, game.PlayerCount)
                    .Select(index => game.GetHand(index).Count)
                    .ToList(),
                game.FinishOrder.ToList(),
                game.PlayedCards.ToList(),
                game.GetLegalPlays(player, fieldIndex),
                game.CanPass(player),
                game.Settings.ForViewer(),
                game.IsRevolution,
                context.LockedSuits,
                fieldState.IsElevenBack,
                game.PreviousResult,
                game.FallenPlayer,
                game.PassedPlayers.ToList(),
                context.LockedRank,
                game.IsTurnOrderReversed,
                game.PendingChoice?.Player == player ? game.PendingChoice : null,
                game.ForbiddenFinishPlayers.ToList(),
                game.ExchangeRecords.Where(record =>
                        record.Giver == player || record.Receiver == player
                    )
                    .ToList(),
                game.History.Select(result => result.ForViewer(player)).ToList(),
                context.LockedRankStep,
                game.RetiredPlayers.ToList(),
                fieldIndex,
                context.FieldParity,
                context.IsTenSealed,
                context.IsSixBarrier,
                context.LockedColors
            );
        }
    }
}
