namespace Zizo.Daifugo
{
    // カードを出した・パスした時に起きたこと。DaifugoActionResult.Events に起きた順で入る
    public enum DaifugoActionEvent
    {
        // 縛りになった（縛られたスートは DaifugoGame.LockedSuits で読む）
        // 8 切りなどで同時に場が流れた場合や、ゲームが終わった場合は起きない
        SuitLockStarted,

        // 色縛りになった（縛られた色は DaifugoGame.LockedColors で読む）。同時にスートで縛られた場合は起きない
        // 8 切りなどで同時に場が流れた場合や、ゲームが終わった場合は起きない
        ColorLockStarted,

        // スペ 3 返しが起きた（ゲームが終わった場合も起きる。その場合 FieldCleared は起きない）
        SpadeThreeReturn,

        // 8 切りが起きた（ゲームが終わった場合も起きる。その場合 FieldCleared は起きない）
        EightCut,

        // 砂嵐が起きた（砂嵐の数字（既定は 3）を 3 枚出した。ゲームが終わった場合も起きる。その場合 FieldCleared は起きない）
        Sandstorm,

        // 救急車が起きた（救急車の数字（既定は 9）を 2 枚出した。ゲームが終わった場合も起きる。その場合 FieldCleared は起きない）
        Ambulance,

        // ラッキーセブン（7 をちょうど 3 枚出した）。出したプレイヤーは残りの手札を全て捨てて上がる（捨てたカードは DaifugoActionResult.DiscardedHandCards で読む）
        LuckySeven,

        // 暗殺（一番強い数字の組に、一番弱い数字の同じ枚数の組を出した）。場は流れない
        Assassination,

        // Q 解き（縛られている時に Q を含む手を出した）。出した後は、スート・色・数字の縛りがなくなる
        QueenUnlock,

        // 革命が起きた（階段革命を含む。革命中に起こした場合は、革命が終わって元に戻ったことを表す）
        // 操作した後の状態は DaifugoGame.IsRevolution で読む
        RevolutionToggled,

        // 一揆が起きた（前のゲームの大貧民が、同じ数字の 3 枚以上を出して革命を起こした。革命中なら元に戻る）
        // 革命になる 4 枚以上を出した時は、RevolutionToggled だけが起きる。操作した後の状態は DaifugoGame.IsRevolution で読む
        Uprising,

        // 勝手に革命が起きた（出したカードに関係なく、DaifugoGame.RandomRevolutionPercent の確率で起きる。革命中なら元に戻る）
        // 出したカードの革命（RevolutionToggled）と同時に起きることもある（続けて 2 回入れ替わり、操作する前の強さに戻る）
        RandomRevolution,

        // 11 バックになった（11 バック中に J を出した場合や、8 切りなどで同時に場が流れた場合、ゲームが終わった場合は起きない）
        ElevenBackStarted,

        // 6 戻しで、11 バックが終わった（8 切りなどで同時に場が流れた場合や、ゲームが終わった場合は起きない）
        SixReturn,

        // 数字縛りになった（縛られた数字は DaifugoGame.LockedRank で読む）
        // 8 切りなどで同時に場が流れた場合や、ゲームが終わった場合は起きない
        NumberLockStarted,

        // 差の数字縛りになった（縛られた数字は DaifugoGame.LockedRank、差は DaifugoGame.LockedRankStep で読む）
        // 8 切りなどで同時に場が流れた場合や、ゲームが終わった場合は起きない
        StepNumberLockStarted,

        // 10 封じになった（場が流れるまで、一番強い数字とジョーカーを出せない。今の状態は DaifugoGame.IsTenSealed で読む）
        // 10 封じ中に 10 を出した場合や、8 切りなどで同時に場が流れた場合、ゲームが終わった場合は起きない
        TenSealStarted,

        // 6 バリアになった（場が流れるまで、その後に出した手の特殊カードの効果が起きない。今の状態は DaifugoGame.IsSixBarrier で読む）
        // 6 バリア中に 6 を出した場合や、8 切りなどで同時に場が流れた場合、ゲームが終わった場合は起きない
        SixBarrierStarted,

        // 9 リバースで、手番の回る向きが変わった（今の向きは DaifugoGame.IsTurnOrderReversed で読む）
        NineReverse,

        // 7 渡しで、カードを渡すことになった（DaifugoActionResult.PendingChoice で、渡すカードを選ぶ）
        SevenPass,

        // 9 戻しで、カードを前のプレイヤーに渡すことになった（DaifugoActionResult.PendingChoice で、渡すカードを選ぶ）
        NineReturn,

        // K 牧師で、全員が次のプレイヤーに渡すカードを選ぶことになった（DaifugoActionResult.PendingChoice で、1 人ずつ選ぶ）
        PassAround,

        // K 牧師で、全員が選んだカードを同時に次のプレイヤーに渡した（誰が誰に何を渡したかは DaifugoActionResult.RotatedCards）
        CardsPassedAround,

        // 10 捨てで、カードを捨てることになった（DaifugoActionResult.PendingChoice で、捨てるカードを選ぶ）
        TenDiscard,

        // Q ボンバーで、数字を指定することになった（DaifugoActionResult.PendingChoice で、数字を選ぶ）
        QueenBomber,

        // 9 もらいで、もらう相手と数字を選ぶことになった（DaifugoActionResult.PendingChoice で選ぶ。渡したカードは、選んだ結果の DemandRecord）
        NineDemand,

        // 8 切りに 4 止め・10 返し・7 カウンターで返せるプレイヤーがいて、出すかどうかを選ぶことになった（DaifugoActionResult.PendingChoice で選ぶ）
        // 選ぶプレイヤーが複数いる場合は、手番の回る順に 1 人ずつ選ぶ（誰かが出したら、残りのプレイヤーは選ばない）
        EightCutCounterChance,

        // 4 止めをした（出したカードは DaifugoActionResult.ChosenCards）。8 切りの代わりに、4 止めをしたプレイヤーが場を流し、そこから再開する
        FourStop,

        // 7 カウンターをした（出したカードは DaifugoActionResult.ChosenCards）。8 切りが取り消され、場は流れない
        // 8 切りで起きなかったことにした縛り・数字縛り・11 バック・6 戻し・10 封じ・6 バリアは、この時に起きる（同じ結果の Events に入る）
        SevenCounter,

        // 10 返しをした（出したカードは DaifugoActionResult.ChosenCards）。4 止めと同じく、8 切りの代わりに、10 返しをしたプレイヤーが場を流し、そこから再開する
        TenReturn,

        // 5 スキップで、プレイヤーを飛ばした（飛ばしたプレイヤーは DaifugoActionResult.SkippedPlayers で読む）
        FiveSkip,

        // 操作したプレイヤーが上がった（反則上がりは含まない）
        PlayerFinished,

        // 反則上がり（禁止のカードで上がった）した。上がりとは認めず、PlayerFinished は起きない
        // 操作したプレイヤーは抜け、ゲームが終わると最下位側の順位になる
        ForbiddenFinish,

        // リタイアした（DaifugoGame.Retire()）。上がりとは認めず、PlayerFinished は起きない
        // 操作したプレイヤーは抜け、ゲームが終わると最下位側の順位になる
        PlayerRetired,

        // 下剋上が起きた（前のゲームの大貧民が最初に上がった）。ゲームはその場で終わり、順位は前のゲームと逆になる
        Gekokujo,

        // 残り枚数で順位（DaifugoRuleSettings.IsCardCountRankingEnabled）で、誰かが上がったので、残りのプレイヤーの順位を手札の枚数で付けた（続けて GameOver が起きる）
        CardCountRanking,

        // 都落ちした（誰が都落ちしたかは DaifugoActionResult.FallenPlayer で読む）
        DaifugoFall,

        // 大富豪の余裕で、前のゲームの大富豪が最初の手番でパスした（パスの結果で起きる）
        DaifugoLeeway,

        // 場が流れた（全員がパスした、または 8 切り・スペ 3 返し・砂嵐・救急車で、場のカードが片付いた）
        // 偶奇場では、場が空のまま、全員が出せずにパスした時も起きる（奇数・偶数が入れ替わる）
        FieldCleared,

        // 手札の回し渡しで、場が流れた後、次の手番の前に、全員が 1 枚ずつ次のプレイヤーに渡した（渡したカードは DaifugoActionResult.RotatedCards で読む）
        HandsRotated,

        // ジョーカー請求で、出したプレイヤーの次のプレイヤーが、持っているジョーカーを出したプレイヤーに渡した
        // （渡したジョーカーは DaifugoActionResult.JokerClaimRecord で読む。ジョーカーを持っていなかった時も起きる）
        JokerClaim,

        // A 回しで、上がっていないプレイヤー全員が、出した A の枚数だけランダムに選んだカードを次のプレイヤーに渡した
        // （渡したカードは DaifugoActionResult.RotatedCards で読む。同じ手番で手札の回し渡しも起きた場合は、A 回しの分が先に並ぶ）
        AceRotation,

        // K 拾いで、出したプレイヤー以外のまだ上がっていないプレイヤーが、捨て札からカードを取った（取ったカードは DaifugoActionResult.PickedCards で読む）
        // 捨て札が空で、誰も取れなかった時も起きる
        KingPickup,

        // 4 爆破で、場を取ったプレイヤーがカードを捨てることになった（場が流れた後に起きる。DaifugoActionResult.PendingChoice で、捨てるカードを選ぶ）
        // 選ぶのは、場を取ったプレイヤー（DaifugoPendingChoice.Player）。カードを出した・パスしたプレイヤーとは限らない
        FourBlast,

        // ゲームが終わった
        GameOver,
    }
}
