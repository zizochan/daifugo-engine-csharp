namespace Zizo.Daifugo
{
    // カードの数字。値が大きいほど強い（3 が最弱、2 が最強）
    // ジョーカーは数字を持たないため None
    public enum CardRank
    {
        None = 0,
        Three = 3,
        Four = 4,
        Five = 5,
        Six = 6,
        Seven = 7,
        Eight = 8,
        Nine = 9,
        Ten = 10,
        Jack = 11,
        Queen = 12,
        King = 13,
        Ace = 14,
        Two = 15,
    }
}
