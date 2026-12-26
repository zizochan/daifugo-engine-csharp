namespace Zizo.Daifugo
{
    // カード交換で、まだ渡していない分（身分が上のプレイヤー（逆のカード交換なら下のプレイヤー）が、渡すカードを選ぶのを待っている）
    public sealed class DaifugoExchangeRequest
    {
        public int Giver { get; }
        public int Receiver { get; }
        public int CardCount { get; }

        internal DaifugoExchangeRequest(int giver, int receiver, int cardCount)
        {
            Giver = giver;
            Receiver = receiver;
            CardCount = cardCount;
        }
    }
}
