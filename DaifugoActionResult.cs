using System;
using System.Collections.Generic;
using System.Linq;

namespace Zizo.Daifugo
{
    // カードを出した・パスした・（7 渡し・10 捨て・Q ボンバーで）選んだ結果。ゲーム側で演出の順番を決めるのに使う
    // 特殊ルールの効果など、起きたことは Events（起きた順）か Has() で読む
    public sealed class DaifugoActionResult
    {
        // 操作したプレイヤー
        public int Player { get; }

        // 出したカード（パス・選んだ結果の場合は null）
        public CardPlay Play { get; }

        // この操作で起きたこと（起きた順）
        public IReadOnlyList<DaifugoActionEvent> Events { get; }

        // パスしたか（選んだ結果はパスではない）
        public bool IsPass => Play == null && ResolvedChoice == null;

        // 操作したプレイヤーが、この操作で上がったか（反則上がりは含まない）
        public bool IsPlayerFinished => Has(DaifugoActionEvent.PlayerFinished);

        // 場が流れたか（全員がパスした、または 8 切り・スペ 3 返しで、場のカードが片付いた）
        public bool IsFieldCleared => Has(DaifugoActionEvent.FieldCleared);

        // ゲームが終わったか
        public bool IsGameOver => Has(DaifugoActionEvent.GameOver);

        // 次に手番になるプレイヤー（ゲームが終わった場合は DaifugoGame.NoPlayer）
        // 選ぶのを待っている場合（PendingChoice が null でない）は、選ぶプレイヤー
        public int NextPlayer { get; }

        // ゲームが終わった時、最後まで残ったプレイヤー（終わっていなければ DaifugoGame.NoPlayer）
        // 都落ち・反則上がりしたプレイヤーがいる場合、それらのプレイヤーがこのプレイヤーより下の順位になる
        // （2 人で都落ちした場合など、残ったプレイヤーがいなければ DaifugoGame.NoPlayer）
        // 下剋上で終わった場合は、最下位のプレイヤー
        public int LastPlacePlayer { get; }

        // この操作（誰かが最初に上がったこと）で都落ちしたプレイヤー（いなければ DaifugoGame.NoPlayer）
        public int FallenPlayer { get; }

        // この操作で上がったプレイヤー（上がった順。Q ボンバーで、操作したプレイヤー以外が上がることもある。反則上がりは含まない）
        public IReadOnlyList<int> FinishedPlayers { get; }

        // 5 スキップで飛ばしたプレイヤー（飛ばした順）
        public IReadOnlyList<int> SkippedPlayers { get; }

        // 次に選ぶのを待っていること（7 渡し・10 捨て・Q ボンバー。なければ null）
        public DaifugoPendingChoice PendingChoice { get; }

        // この操作で選んだこと（GiveCards() / DiscardCards() / BombRanks() の結果の場合。それ以外は null）
        public DaifugoPendingChoice ResolvedChoice { get; }

        // 選んだカード（渡した・捨てたカード）
        // DaifugoPlayerView.History では、7 渡しで渡したカードは、渡したプレイヤーと受け取ったプレイヤー以外には空になる
        public IReadOnlyList<Card> ChosenCards { get; }

        // 選んだ数字（Q ボンバー）
        public IReadOnlyList<CardRank> ChosenRanks { get; }

        // Q ボンバーで捨てたカード（プレイヤー番号ごと）
        public IReadOnlyList<IReadOnlyList<Card>> BombedCards { get; }

        internal DaifugoActionResult(
            int player,
            CardPlay play,
            IEnumerable<DaifugoActionEvent> events,
            int nextPlayer,
            int lastPlacePlayer = DaifugoGame.NoPlayer,
            int fallenPlayer = DaifugoGame.NoPlayer,
            IEnumerable<int> finishedPlayers = null,
            IEnumerable<int> skippedPlayers = null,
            DaifugoPendingChoice pendingChoice = null,
            DaifugoPendingChoice resolvedChoice = null,
            IEnumerable<Card> chosenCards = null,
            IEnumerable<CardRank> chosenRanks = null,
            IReadOnlyList<IReadOnlyList<Card>> bombedCards = null
        )
        {
            Player = player;
            Play = play;
            // 履歴（DaifugoGame.History）として共有するので、全て読み取り専用で持つ
            Events = ReadOnlyLists.From(events);
            NextPlayer = nextPlayer;
            LastPlacePlayer = lastPlacePlayer;
            FallenPlayer = fallenPlayer;
            FinishedPlayers = ReadOnlyLists.From(finishedPlayers);
            SkippedPlayers = ReadOnlyLists.From(skippedPlayers);
            PendingChoice = pendingChoice;
            ResolvedChoice = resolvedChoice;
            ChosenCards = ReadOnlyLists.From(chosenCards);
            ChosenRanks = ReadOnlyLists.From(chosenRanks);
            BombedCards = ReadOnlyLists.From(
                bombedCards?.Select(cards => ReadOnlyLists.From(cards))
            );
        }

        // viewer に見せてよい形にする（DaifugoPlayerView.History 用）
        // 7 渡しで渡したカードは、渡したプレイヤーと受け取ったプレイヤーにしか見えないので、それ以外には ChosenCards を空にする
        internal DaifugoActionResult ForViewer(int viewer)
        {
            bool isHiddenGive =
                ResolvedChoice?.Kind == DaifugoChoiceKind.GiveCards
                && viewer != ResolvedChoice.Player
                && viewer != ResolvedChoice.Receiver;
            if (!isHiddenGive)
            {
                return this;
            }

            return new DaifugoActionResult(
                Player,
                Play,
                Events,
                NextPlayer,
                LastPlacePlayer,
                FallenPlayer,
                FinishedPlayers,
                SkippedPlayers,
                PendingChoice,
                ResolvedChoice,
                chosenCards: null,
                ChosenRanks,
                BombedCards
            );
        }

        // この操作で actionEvent が起きたか
        public bool Has(DaifugoActionEvent actionEvent)
        {
            return Events.Contains(actionEvent);
        }

        // デバッグ用の文字列（例: "Player 0: Group(S8) [EightCut, FieldCleared]"）。表示用の文章は利用側で作る
        public override string ToString()
        {
            string action =
                ResolvedChoice != null ? ResolvedChoice.ToString()
                : IsPass ? "Pass"
                : Play.ToString();
            return Events.Count == 0
                ? $"Player {Player}: {action}"
                : $"Player {Player}: {action} [{string.Join(", ", Events)}]";
        }
    }
}
