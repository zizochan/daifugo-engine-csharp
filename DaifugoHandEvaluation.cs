using System.Collections.Generic;

namespace Zizo.Daifugo
{
    // 手札を出し方に分けた結果（DaifugoHandEvaluator が作る）
    internal sealed class DaifugoHandEvaluation
    {
        public static readonly DaifugoHandEvaluation Empty = new DaifugoHandEvaluation(
            0,
            new CardPlay[0],
            new CardPlay[0]
        );

        // 手札の重さ（小さいほど上がりやすい）。場を流せる手はマイナス、それ以外の手は弱いほど大きい
        public double Cost { get; }

        // 誰にも返されない（場を流せる）手
        public IReadOnlyList<CardPlay> ControlPlays { get; }

        // 他のプレイヤーに返される可能性のある手
        public IReadOnlyList<CardPlay> WeakPlays { get; }

        public int ControlCount => ControlPlays.Count;
        public int WeakCount => WeakPlays.Count;

        public DaifugoHandEvaluation(
            double cost,
            IReadOnlyList<CardPlay> controlPlays,
            IReadOnlyList<CardPlay> weakPlays
        )
        {
            Cost = cost;
            ControlPlays = controlPlays;
            WeakPlays = weakPlays;
        }

        // play を加えた評価
        public DaifugoHandEvaluation Add(CardPlay play, double playCost, bool isControl)
        {
            var controlPlays = new List<CardPlay>(ControlPlays);
            var weakPlays = new List<CardPlay>(WeakPlays);
            if (isControl)
            {
                controlPlays.Add(play);
            }
            else
            {
                weakPlays.Add(play);
            }

            return new DaifugoHandEvaluation(Cost + playCost, controlPlays, weakPlays);
        }
    }
}
