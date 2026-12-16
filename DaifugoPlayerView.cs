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

        // 数字縛りで、場の手が表す数字（縛られていなければ null）
        public CardRank? LockedRank { get; }

        // 9 リバースで、手番の回る向きが逆になっているか
        public bool IsTurnOrderReversed { get; }

        // 自分が選ぶのを待っていること（7 渡し・10 捨て・Q ボンバー。なければ null）
        public DaifugoPendingChoice PendingChoice { get; }

        // 今の場の状況（DaifugoRules で出せるかを判定する時に渡す）
        public DaifugoPlayContext PlayContext =>
            new DaifugoPlayContext(
                Settings,
                FieldPlay,
                IsStrengthReversed,
                LockedSuits,
                LockedRank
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

        // カード交換のうち、自分が渡した・受け取った分（渡した順。天変地異で入れ替えた分も含む）
        // 他のプレイヤーどうしの交換は、誰も見られないので含めない
        public IReadOnlyList<DaifugoExchangeRecord> ExchangeRecords { get; }

        // このゲームで行われた操作の結果（行われた順。DaifugoGame.History のうち、自分に見せてよい形）
        // 7 渡しで渡したカード（ChosenCards）は、自分が渡した・受け取った場合だけ見える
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
            IReadOnlyList<DaifugoActionResult> history = null
        )
        {
            // リストは全て読み取り専用で持つ（CPU などに渡しても書き換えられないように）
            Player = player;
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
            IsElevenBack = isElevenBack;
            PreviousResult = previousResult;
            FallenPlayer = fallenPlayer;
            PassedPlayers = ReadOnlyLists.From(passedPlayers);
            LockedRank = lockedRank;
            IsTurnOrderReversed = isTurnOrderReversed;
            PendingChoice = pendingChoice;
            ForbiddenFinishPlayers = ReadOnlyLists.From(forbiddenFinishPlayers);
            ExchangeRecords = ReadOnlyLists.From(exchangeRecords);
            History = ReadOnlyLists.From(history);
        }

        public static DaifugoPlayerView Create(DaifugoGame game, int player)
        {
            if (game == null)
            {
                throw new ArgumentNullException(nameof(game));
            }

            return new DaifugoPlayerView(
                player,
                game.GetHand(player).ToList(),
                game.FieldPlay,
                game.FieldPlayer,
                Enumerable
                    .Range(0, game.PlayerCount)
                    .Select(index => game.GetHand(index).Count)
                    .ToList(),
                game.FinishOrder.ToList(),
                game.PlayedCards.ToList(),
                game.GetLegalPlays(player),
                game.CanPass(player),
                game.Settings.ForViewer(),
                game.IsRevolution,
                game.LockedSuits.ToList(),
                game.IsElevenBack,
                game.PreviousResult,
                game.FallenPlayer,
                game.PassedPlayers.ToList(),
                game.LockedRank,
                game.IsTurnOrderReversed,
                game.PendingChoice?.Player == player ? game.PendingChoice : null,
                game.ForbiddenFinishPlayers.ToList(),
                game.ExchangeRecords.Where(record =>
                        record.Giver == player || record.Receiver == player
                    )
                    .ToList(),
                game.History.Select(result => result.ForViewer(player)).ToList()
            );
        }
    }
}
