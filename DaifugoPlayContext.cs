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

        // 色縛りで縛られている色の組み合わせ（縛られていなければ空）
        public IReadOnlyList<CardColor> LockedColors { get; }

        // 数字縛りで、場の手が表す数字（縛られていなければ null）。次は、この数字より LockedRankStep だけ強い数字の手しか出せない
        public CardRank? LockedRank { get; }

        // 数字縛りの差（数字縛りは 1、差の数字縛りは DaifugoRuleSettings.StepNumberLockSteps のうち、縛りになった時の差。縛られていなければ 0）
        public int LockedRankStep { get; }

        // 偶奇場で、今出せるカードが奇数か偶数か（null なら、どちらも出せる）
        public DaifugoParity? FieldParity { get; }

        // 10 封じ中か（一番強い数字（強さが逆の時は一番弱い数字）とジョーカーを含む手を出せない。場が空の時は使わない）
        public bool IsTenSealed { get; }

        // 6 バリア中か（特殊カードの効果が起きない。スペ 3 返し・砂嵐も、強さに関係なくは出せない。場が空の時は使わない）
        public bool IsSixBarrier { get; }

        public bool IsFieldEmpty => FieldPlay == null;

        public bool IsNumberLocked => LockedRank != null;

        public bool IsSuitLocked => LockedSuits.Count > 0;

        public bool IsColorLocked => LockedColors.Count > 0;

        // 状況は、省略すると場が空・強さは普段どおり・縛りなし（スート・色・数字）・奇数も偶数も出せる・10 封じ・6 バリアなし
        public DaifugoPlayContext(
            DaifugoRuleSettings settings,
            CardPlay fieldPlay = null,
            bool isStrengthReversed = false,
            IReadOnlyCollection<CardSuit> lockedSuits = null,
            CardRank? lockedRank = null,
            int lockedRankStep = DaifugoRules.NumberLockStep,
            DaifugoParity? fieldParity = null,
            bool isTenSealed = false,
            bool isSixBarrier = false,
            IReadOnlyCollection<CardColor> lockedColors = null
        )
        {
            if (lockedRank != null && lockedRankStep < DaifugoRules.NumberLockStep)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(lockedRankStep),
                    lockedRankStep,
                    $"Must be {DaifugoRules.NumberLockStep} or greater"
                );
            }

            Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            FieldPlay = fieldPlay;
            IsStrengthReversed = isStrengthReversed;
            LockedSuits =
                lockedSuits == null || lockedSuits.Count == 0
                    ? (IReadOnlyList<CardSuit>)Array.Empty<CardSuit>()
                    : Array.AsReadOnly(lockedSuits.ToArray());
            LockedColors =
                lockedColors == null || lockedColors.Count == 0
                    ? (IReadOnlyList<CardColor>)Array.Empty<CardColor>()
                    : Array.AsReadOnly(lockedColors.ToArray());
            LockedRank = lockedRank;
            LockedRankStep = lockedRank == null ? 0 : lockedRankStep;
            FieldParity = fieldParity;
            IsTenSealed = isTenSealed;
            IsSixBarrier = isSixBarrier;
        }

        // デバッグ用の文字列。表示用の文章は利用側で作る
        public override string ToString()
        {
            string field = FieldPlay == null ? "None" : FieldPlay.ToString();
            string lockedSuits = IsSuitLocked ? string.Join(",", LockedSuits) : "None";
            string lockedColors = IsColorLocked ? string.Join(",", LockedColors) : "None";
            string lockedRank = IsNumberLocked ? LockedRank.ToString() : "None";
            string fieldParity = FieldParity == null ? "None" : FieldParity.ToString();
            return $"Field={field}, IsStrengthReversed={IsStrengthReversed}, LockedSuits={lockedSuits}, LockedColors={lockedColors}, LockedRank={lockedRank}, LockedRankStep={LockedRankStep}, FieldParity={fieldParity}, IsTenSealed={IsTenSealed}, IsSixBarrier={IsSixBarrier}";
        }
    }
}
