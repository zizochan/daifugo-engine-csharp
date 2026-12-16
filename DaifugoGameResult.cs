using System;
using System.Collections.Generic;
using System.Linq;

namespace Zizo.Daifugo
{
    // 1 ゲームの結果（順位と身分）。次のゲームのカード交換に使う
    public sealed class DaifugoGameResult
    {
        public int PlayerCount => Titles.Count;

        // 上がった順のプレイヤー番号（先頭が 1 位）
        public IReadOnlyList<int> FinishOrder { get; }

        // プレイヤー番号ごとの身分
        public IReadOnlyList<DaifugoTitle> Titles { get; }

        // finishOrder には、0 〜 人数 - 1 のプレイヤー番号を 1 つずつ全て入れる（人数は MinPlayerCount 以上）
        public DaifugoGameResult(IReadOnlyList<int> finishOrder)
        {
            ValidateFinishOrder(finishOrder);
            FinishOrder = finishOrder.ToList().AsReadOnly();
            var titles = new DaifugoTitle[finishOrder.Count];
            for (int position = 0; position < finishOrder.Count; position++)
            {
                titles[finishOrder[position]] = DaifugoTitles.FromPosition(
                    position,
                    finishOrder.Count
                );
            }

            Titles = Array.AsReadOnly(titles);
        }

        // プレイヤーの順位（0 始まり。0 = 1 位）
        public int GetPosition(int player)
        {
            return FinishOrder.ToList().IndexOf(player);
        }

        // 指定した身分のプレイヤー（いなければ DaifugoGame.NoPlayer）
        public int FindPlayer(DaifugoTitle title)
        {
            for (int player = 0; player < Titles.Count; player++)
            {
                if (Titles[player] == title)
                {
                    return player;
                }
            }

            return DaifugoGame.NoPlayer;
        }

        private static void ValidateFinishOrder(IReadOnlyList<int> finishOrder)
        {
            if (finishOrder == null)
            {
                throw new ArgumentNullException(nameof(finishOrder));
            }

            if (finishOrder.Count < DaifugoRuleSettings.MinPlayerCount)
            {
                throw new ArgumentException("Too few players", nameof(finishOrder));
            }

            var seenPlayers = new HashSet<int>();
            foreach (int player in finishOrder)
            {
                if (player < 0 || player >= finishOrder.Count)
                {
                    throw new ArgumentException(
                        $"Player index is out of range: {player}",
                        nameof(finishOrder)
                    );
                }

                if (!seenPlayers.Add(player))
                {
                    throw new ArgumentException(
                        $"Player index is duplicated: {player}",
                        nameof(finishOrder)
                    );
                }
            }
        }
    }
}
