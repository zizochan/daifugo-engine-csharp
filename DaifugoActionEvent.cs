namespace Zizo.Daifugo
{
    // カードを出した・パスした時に起きたこと。DaifugoActionResult.Events に起きた順で入る
    public enum DaifugoActionEvent
    {
        // 縛りになった（縛られたスートは DaifugoGame.LockedSuits で読む）
        // 8 切りなどで同時に場が流れた場合や、ゲームが終わった場合は起きない
        SuitLockStarted,

        // スペ 3 返しが起きた（ゲームが終わった場合も起きる。その場合 FieldCleared は起きない）
        SpadeThreeReturn,

        // 8 切りが起きた（ゲームが終わった場合も起きる。その場合 FieldCleared は起きない）
        EightCut,

        // 砂嵐が起きた（砂嵐の数字（既定は 3）を 3 枚出した。ゲームが終わった場合も起きる。その場合 FieldCleared は起きない）
        Sandstorm,

        // 救急車が起きた（救急車の数字（既定は 9）を 2 枚出した。ゲームが終わった場合も起きる。その場合 FieldCleared は起きない）
        Ambulance,

        // 革命が起きた（階段革命を含む。革命中に起こした場合は、革命が終わって元に戻ったことを表す）
        // 操作した後の状態は DaifugoGame.IsRevolution で読む
        RevolutionToggled,

        // 11 バックになった（11 バック中に J を出した場合や、8 切りなどで同時に場が流れた場合、ゲームが終わった場合は起きない）
        ElevenBackStarted,

        // 6 戻しで、11 バックが終わった（8 切りなどで同時に場が流れた場合や、ゲームが終わった場合は起きない）
        SixReturn,

        // 数字縛りになった（縛られた数字は DaifugoGame.LockedRank で読む）
        // 8 切りなどで同時に場が流れた場合や、ゲームが終わった場合は起きない
        NumberLockStarted,

        // 9 リバースで、手番の回る向きが変わった（今の向きは DaifugoGame.IsTurnOrderReversed で読む）
        NineReverse,

        // 7 渡しで、カードを渡すことになった（DaifugoActionResult.PendingChoice で、渡すカードを選ぶ）
        SevenPass,

        // 10 捨てで、カードを捨てることになった（DaifugoActionResult.PendingChoice で、捨てるカードを選ぶ）
        TenDiscard,

        // Q ボンバーで、数字を指定することになった（DaifugoActionResult.PendingChoice で、数字を選ぶ）
        QueenBomber,

        // 5 スキップで、プレイヤーを飛ばした（飛ばしたプレイヤーは DaifugoActionResult.SkippedPlayers で読む）
        FiveSkip,

        // 操作したプレイヤーが上がった（反則上がりは含まない）
        PlayerFinished,

        // 反則上がり（禁止のカードで上がった）した。上がりとは認めず、PlayerFinished は起きない
        // 操作したプレイヤーは抜け、ゲームが終わると最下位側の順位になる
        ForbiddenFinish,

        // 下剋上が起きた（前のゲームの大貧民が最初に上がった）。ゲームはその場で終わり、順位は前のゲームと逆になる
        Gekokujo,

        // 都落ちした（誰が都落ちしたかは DaifugoActionResult.FallenPlayer で読む）
        DaifugoFall,

        // 場が流れた（全員がパスした、または 8 切り・スペ 3 返し・砂嵐・救急車で、場のカードが片付いた）
        FieldCleared,

        // ゲームが終わった
        GameOver,
    }
}
