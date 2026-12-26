namespace Zizo.Daifugo
{
    // ゲームの段階
    public enum DaifugoPhase
    {
        // カード交換中（2 ゲーム目以降、身分が上のプレイヤー（逆のカード交換なら下のプレイヤー）が渡すカードを選ぶのを待っている）
        Exchanging,

        // カードを出している
        Playing,

        // 全員の順位が決まった
        Finished,
    }
}
