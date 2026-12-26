using System;
using System.Collections.Generic;
using System.Linq;

namespace Zizo.Daifugo
{
    // カード交換・手札の回し渡し・A 回し・K 牧師・ジョーカー請求・9 もらいで、1 人が 1 人に渡したカード
    public sealed class DaifugoExchangeRecord
    {
        public int Giver { get; }
        public int Receiver { get; }
        public IReadOnlyList<Card> Cards { get; }

        internal DaifugoExchangeRecord(int giver, int receiver, IReadOnlyList<Card> cards)
        {
            Giver = giver;
            Receiver = receiver;
            Cards = Array.AsReadOnly(cards.ToArray());
        }
    }
}
