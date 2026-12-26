namespace Zizo.Daifugo
{
    // CPU が手（出す手・パス）につけたスコア。スコアが大きいほど良い手
    public sealed class DaifugoMoveEvaluation
    {
        // 出す手（パスなら null）
        public CardPlay Play { get; }

        // 出す場の番号（パスなら DaifugoGame.NoField）
        public int Field { get; }

        public bool IsPass => Play == null;

        public double Score { get; }

        // そのスコアにした理由
        public DaifugoMoveReason Reason { get; }

        internal DaifugoMoveEvaluation(
            CardPlay play,
            double score,
            DaifugoMoveReason reason,
            int field = DaifugoGame.NoField
        )
        {
            Field = field;
            Play = play;
            Score = score;
            Reason = reason;
        }

        public override string ToString()
        {
            string move = IsPass ? "Pass" : Play.ToString();
            return $"{move} {Score:0.######} ({Reason})";
        }
    }
}
