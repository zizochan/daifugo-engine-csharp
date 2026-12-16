namespace Zizo.Daifugo
{
    // CPU が手（出す手・パス）をそのスコアにした理由（ヒントの表示などに使う）
    public enum DaifugoMoveReason
    {
        // 出し切って上がれる
        Finish,

        // 場を流せる手で、この後勝ち切れる
        WinOut,

        // 場が空の時に出す手（弱い手から出す）
        Lead,

        // 上がりそうなプレイヤーを止める
        Block,

        // 出すと手札が軽くなる（手が 1 つ減る）
        ReduceHand,

        // 勝ち切りに向けて、場を流せる手を使う
        UseControl,

        // パス
        Pass,

        // 出すと手札が重くなる（ペアを崩す、場を流せる手を早く使ってしまうなど）
        KeepHand,

        // 出すと残りの手札が禁止のカードだけになる（後で反則上がりになる）
        LeavesOnlyForbiddenCards,

        // 反則上がりになる
        ForbiddenFinish,
    }
}
