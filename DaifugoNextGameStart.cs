namespace Zizo.Daifugo
{
    // 2 ゲーム目以降の最初の手番の決め方（カード交換が終わった後に始める）
    public enum DaifugoNextGameStart
    {
        // 前のゲームの大貧民から
        Daihinmin,

        // 前のゲームの大富豪から
        Daifugo,

        // 1 ゲーム目と同じ決め方（DaifugoRuleSettings.FirstGameStart。カードで決める場合は、カード交換の後に持っているプレイヤー）
        SameAsFirstGame,

        // ランダムに決めたプレイヤーから（1 ゲーム目の決め方にかかわらない）
        Random,
    }
}
