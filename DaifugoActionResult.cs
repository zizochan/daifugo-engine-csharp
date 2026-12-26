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

        // 出したカード（パス・選んだ結果・リタイアの場合は null）
        public CardPlay Play { get; }

        // カードを出した場の番号（選んだ結果では、きっかけになったカードを出した場。パス・手番でのリタイアの場合は DaifugoGame.NoField）
        public int Field { get; }

        // この操作で流れた場の番号（流れた順。場が 1 つの時は、流れたら 0 だけが入る）
        public IReadOnlyList<int> ClearedFields { get; }

        // この操作で起きたこと（起きた順）
        public IReadOnlyList<DaifugoActionEvent> Events { get; }

        // パスしたか（選んだ結果・リタイアはパスではない）
        public bool IsPass =>
            Play == null && ResolvedChoice == null && !Has(DaifugoActionEvent.PlayerRetired);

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
        // 都落ち・反則上がり・リタイアしたプレイヤーがいる場合、それらのプレイヤーがこのプレイヤーより下の順位になる
        // （2 人で都落ちした場合など、残ったプレイヤーがいなければ DaifugoGame.NoPlayer）
        // 下剋上で終わった場合は、最下位のプレイヤー。残り枚数で順位で終わった場合は、残っていたプレイヤーのうち一番下のプレイヤー
        public int LastPlacePlayer { get; }

        // この操作（誰かが最初に上がったこと）で都落ちしたプレイヤー（いなければ DaifugoGame.NoPlayer）
        public int FallenPlayer { get; }

        // この操作で上がったプレイヤー（上がった順。Q ボンバーで、操作したプレイヤー以外が上がることもある。反則上がりは含まない）
        public IReadOnlyList<int> FinishedPlayers { get; }

        // 5 スキップで飛ばしたプレイヤー（飛ばした順）
        public IReadOnlyList<int> SkippedPlayers { get; }

        // 次に選ぶのを待っていること（7 渡し・9 戻し・10 捨て・Q ボンバー・9 もらい・K 牧師・4 止め / 7 カウンター・4 爆破など。なければ null）
        public DaifugoPendingChoice PendingChoice { get; }

        // この操作で選んだこと（GiveCards() / ReturnCards() / DiscardCards() / BombRanks() / DemandCards() / PassAroundCards() の結果の場合。それ以外は null）
        public DaifugoPendingChoice ResolvedChoice { get; }

        // 選んだカード（渡した・捨てたカード）
        // DaifugoPlayerView.History では、7 渡しで渡したカードは、渡したプレイヤーと受け取ったプレイヤー以外には空になる
        public IReadOnlyList<Card> ChosenCards { get; }

        // 選んだ数字（Q ボンバー・9 もらい。9 もらいでジョーカーを選んだ場合は CardRank.None）
        public IReadOnlyList<CardRank> ChosenRanks { get; }

        // Q ボンバーで捨てたカード（プレイヤー番号ごと）
        public IReadOnlyList<IReadOnlyList<Card>> BombedCards { get; }

        // 手札の回し渡し・A 回しで渡したカード（それぞれ渡したプレイヤーの番号順。起きなければ空）。全員が同時に渡す
        // 手札の回し渡しは場が流れた後、次の手番の前に渡す。同じ手番で両方起きた場合は、A 回しの分が先に並ぶ（1 人が 2 回渡す）
        // DaifugoPlayerView.History では、自分が渡した・受け取った分だけになる
        public IReadOnlyList<DaifugoExchangeRecord> RotatedCards { get; }

        // K 拾いで取ったカード（プレイヤー番号ごと。取らなかったプレイヤーは空。起きなければ空のリスト）
        // DaifugoPlayerView.History では、自分が取った分だけになる（他のプレイヤーの分は空）
        public IReadOnlyList<IReadOnlyList<Card>> PickedCards { get; }

        // ジョーカー請求で渡したジョーカー（Giver が次のプレイヤー、Receiver が出したプレイヤー。持っていなければ Cards が空。起きなければ null）
        // 誰が何を渡したかは全員に見える
        public DaifugoExchangeRecord JokerClaimRecord { get; }

        // 9 もらいで渡したカード（Giver が選ばれた相手、Receiver が選んだプレイヤー。持っていなければ Cards が空。DemandCards() の結果でなければ null）
        // もらう数字は ChosenRanks（ジョーカーなら CardRank.None）。誰が何を渡したかは全員に見える
        public DaifugoExchangeRecord DemandRecord { get; }

        // ラッキーセブンで、出したプレイヤーが捨てた残りの手札（起きなければ空。出した 3 枚で手札がなくなった時も空）
        public IReadOnlyList<Card> DiscardedHandCards { get; }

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
            IReadOnlyList<IReadOnlyList<Card>> bombedCards = null,
            int field = DaifugoGame.NoField,
            IEnumerable<int> clearedFields = null,
            IEnumerable<DaifugoExchangeRecord> rotatedCards = null,
            IReadOnlyList<IReadOnlyList<Card>> pickedCards = null,
            IEnumerable<Card> discardedHandCards = null,
            DaifugoExchangeRecord jokerClaimRecord = null,
            DaifugoExchangeRecord demandRecord = null
        )
        {
            Player = player;
            Play = play;
            Field = field;
            ClearedFields = ReadOnlyLists.From(clearedFields);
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
            RotatedCards = ReadOnlyLists.From(rotatedCards);
            PickedCards = ReadOnlyLists.From(
                pickedCards?.Select(cards => ReadOnlyLists.From(cards))
            );
            DiscardedHandCards = ReadOnlyLists.From(discardedHandCards);
            JokerClaimRecord = jokerClaimRecord;
            DemandRecord = demandRecord;
        }

        // viewer に見せてよい形にする（DaifugoPlayerView.History 用）
        // 7 渡し・9 戻しで渡したカードは、渡したプレイヤーと受け取ったプレイヤーにしか見えないので、それ以外には ChosenCards を空にする
        // K 牧師で選んだカードは、選んだプレイヤーにしか見えない。手札の回し渡し・A 回し・K 牧師で渡したカードも、自分が渡した・受け取った分だけにする。K 拾いで取ったカードも、自分の分だけにする
        internal DaifugoActionResult ForViewer(int viewer)
        {
            bool isHiddenGive =
                (
                    ResolvedChoice?.Kind == DaifugoChoiceKind.GiveCards
                    || ResolvedChoice?.Kind == DaifugoChoiceKind.ReturnCards
                )
                && viewer != ResolvedChoice.Player
                && viewer != ResolvedChoice.Receiver;
            // K 牧師で選んだカードは、渡すまで選んだプレイヤーにしか見えない（渡したことは RotatedCards で分かる）
            isHiddenGive |=
                ResolvedChoice?.Kind == DaifugoChoiceKind.PassAroundCards
                && viewer != ResolvedChoice.Player;
            if (!isHiddenGive && RotatedCards.Count == 0 && PickedCards.Count == 0)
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
                isHiddenGive ? null : ChosenCards,
                ChosenRanks,
                BombedCards,
                Field,
                ClearedFields,
                RotatedCards.Where(record => record.Giver == viewer || record.Receiver == viewer),
                PickedCards
                    .Select((cards, player) => player == viewer ? cards : Array.Empty<Card>())
                    .ToList(),
                DiscardedHandCards,
                JokerClaimRecord,
                DemandRecord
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
                : Play == null ? "Retire"
                : Play.ToString();
            return Events.Count == 0
                ? $"Player {Player}: {action}"
                : $"Player {Player}: {action} [{string.Join(", ", Events)}]";
        }
    }
}
