namespace Zizo.Daifugo
{
    // 1 ゲーム目の最初の手番の決め方
    public enum DaifugoFirstGameStart
    {
        // 最初の手番を決めるカード（DaifugoRuleSettings.StartCard。既定は♦3）を持っているプレイヤーから
        StartCardHolder,

        // ランダムに決めたプレイヤーから
        Random,
    }
}
