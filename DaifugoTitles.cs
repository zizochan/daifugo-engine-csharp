using System;

namespace Zizo.Daifugo
{
    // 順位から身分を決める
    public static class DaifugoTitles
    {
        // 富豪・貧民がいる人数（これより少ない場合は、大富豪・平民・大貧民だけ）
        internal const int SubTitlePlayerCount = 4;

        // 1 位は大富豪、最下位は大貧民。4 人以上の場合は 2 位が富豪、最下位の 1 つ上が貧民。残りは平民
        // position は 0 始まりの順位（0 = 1 位）
        public static DaifugoTitle FromPosition(int position, int playerCount)
        {
            if (playerCount < DaifugoRuleSettings.MinPlayerCount)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(playerCount),
                    playerCount,
                    "Too few players"
                );
            }

            if (position < 0 || position >= playerCount)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(position),
                    position,
                    "Position is out of range"
                );
            }

            int lastPosition = playerCount - 1;
            if (position == 0)
            {
                return DaifugoTitle.Daifugo;
            }

            if (position == lastPosition)
            {
                return DaifugoTitle.Daihinmin;
            }

            if (playerCount >= SubTitlePlayerCount)
            {
                if (position == 1)
                {
                    return DaifugoTitle.Fugo;
                }

                if (position == lastPosition - 1)
                {
                    return DaifugoTitle.Hinmin;
                }
            }

            return DaifugoTitle.Heimin;
        }
    }
}
