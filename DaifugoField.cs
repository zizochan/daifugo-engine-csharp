using System;
using System.Collections.Generic;
using System.Linq;

namespace Zizo.Daifugo
{
    // カードを出す場 1 つ分の状態。DaifugoGame.Fields で読む（場が流れると、全て元に戻る）
    // 場の数は DaifugoRuleSettings.FieldCount（既定は 1）。書き換えはゲームの操作でだけ行う
    public sealed class DaifugoField
    {
        // 場に出ているカード（場が空なら null）
        public CardPlay Play { get; internal set; }

        // 場に最後にカードを出したプレイヤー（場が空なら DaifugoGame.NoPlayer）
        public int Player { get; internal set; } = DaifugoGame.NoPlayer;

        // 11 バック中か（この場が流れるまで、この場に出すカードの強さが逆になる）
        public bool IsElevenBack { get; internal set; }

        // 縛られているスート（縛られていなければ空）
        public IReadOnlyList<CardSuit> LockedSuits { get; private set; } = Array.Empty<CardSuit>();

        // 色縛りで縛られている色（手のカードの色の組み合わせ。Black, Red の順。縛られていなければ空）
        public IReadOnlyList<CardColor> LockedColors { get; private set; } =
            Array.Empty<CardColor>();

        // 数字縛りで、場の手が表す数字（縛られていなければ null）
        public CardRank? LockedRank { get; internal set; }

        // 数字縛りの差（次に出せるのは、LockedRank よりこの差だけ強い数字。縛られていなければ 0）
        public int LockedRankStep { get; internal set; }

        // 10 封じ中か（この場が流れるまで、一番強い数字とジョーカーを含む手をこの場に出せない）
        public bool IsTenSealed { get; internal set; }

        // 6 バリア中か（この場が流れるまで、この場に出した手の特殊カードの効果が起きない）
        public bool IsSixBarrier { get; internal set; }

        // 4 爆破で、場の一番上の手のまま場が流れたら、その手を出したプレイヤーが捨てる枚数（起きない手なら 0）
        internal int FourBlastCount { get; set; }

        public bool IsEmpty => Play == null;

        // 場が流れてから、この場に出たカード（出した順。4 止めのカードも含む）。捨て札（K 拾いで取るカード）に含めないために使う
        public IReadOnlyList<Card> Cards { get; private set; } = Array.Empty<Card>();

        internal DaifugoField() { }

        internal void SetLockedSuits(IEnumerable<CardSuit> suits)
        {
            LockedSuits = suits.ToList().AsReadOnly();
        }

        internal void SetLockedColors(IEnumerable<CardColor> colors)
        {
            LockedColors = colors.ToList().AsReadOnly();
        }

        // 場にカードを出した時に、場のカード（Cards）に加える（書き換えずに入れ替えるので、Clone() で写してよい）
        internal void AddCards(IEnumerable<Card> cards)
        {
            Cards = Cards.Concat(cards).ToList().AsReadOnly();
        }

        internal void Clear()
        {
            Play = null;
            Cards = Array.Empty<Card>();
            Player = DaifugoGame.NoPlayer;
            IsElevenBack = false;
            LockedSuits = Array.Empty<CardSuit>();
            LockedColors = Array.Empty<CardColor>();
            LockedRank = null;
            LockedRankStep = 0;
            IsTenSealed = false;
            IsSixBarrier = false;
            FourBlastCount = 0;
        }

        // LockedSuits・LockedColors・Cards は書き換えずに入れ替えるので、そのまま写してよい
        internal DaifugoField Clone()
        {
            return (DaifugoField)MemberwiseClone();
        }
    }
}
