using System;
using System.Collections.Generic;
using System.Linq;

namespace Zizo.Daifugo
{
    // カードを出す時の場の状況とルール設定。DaifugoRules で出せるかを判定する時に渡す
    // ゲーム中の状況は DaifugoGame.PlayContext / DaifugoPlayerView.PlayContext で得られる。作った後は変更できない
    public sealed class DaifugoPlayContext
    {
        // ルール設定（階段・スペ 3 返しの有無など）
        public DaifugoRuleSettings Settings { get; }

        // 場に出ているカード（場が空なら null）
        public CardPlay FieldPlay { get; }

        // カードの強さが逆になっているか（革命と 11 バックのどちらか一方だけが起きている）
        public bool IsStrengthReversed { get; }

        // 縛られているスート（縛られていなければ空）
        public IReadOnlyList<CardSuit> LockedSuits { get; }

        // 数字縛りで、場の手が表す数字（縛られていなければ null）。次は、この数字より 1 つ強い数字の手しか出せない
        public CardRank? LockedRank { get; }

        public bool IsFieldEmpty => FieldPlay == null;

        public bool IsNumberLocked => LockedRank != null;

        public bool IsSuitLocked => LockedSuits.Count > 0;

        // 状況は、省略すると場が空・強さは普段どおり・縛りなし（スートも数字も）
        public DaifugoPlayContext(
            DaifugoRuleSettings settings,
            CardPlay fieldPlay = null,
            bool isStrengthReversed = false,
            IReadOnlyCollection<CardSuit> lockedSuits = null,
            CardRank? lockedRank = null
        )
        {
            Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            FieldPlay = fieldPlay;
            IsStrengthReversed = isStrengthReversed;
            LockedSuits =
                lockedSuits == null || lockedSuits.Count == 0
                    ? (IReadOnlyList<CardSuit>)Array.Empty<CardSuit>()
                    : Array.AsReadOnly(lockedSuits.ToArray());
            LockedRank = lockedRank;
        }

        // デバッグ用の文字列。表示用の文章は利用側で作る
        public override string ToString()
        {
            string field = FieldPlay == null ? "None" : FieldPlay.ToString();
            string lockedSuits = IsSuitLocked ? string.Join(",", LockedSuits) : "None";
            string lockedRank = IsNumberLocked ? LockedRank.ToString() : "None";
            return $"Field={field}, IsStrengthReversed={IsStrengthReversed}, LockedSuits={lockedSuits}, LockedRank={lockedRank}";
        }
    }
}
