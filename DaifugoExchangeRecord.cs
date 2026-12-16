using System;
using System.Collections.Generic;
using System.Linq;

namespace Zizo.Daifugo
{
    // カード交換で渡したカード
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
