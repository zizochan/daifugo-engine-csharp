using System;
using System.Collections.Generic;
using System.Linq;

namespace Zizo.Daifugo
{
    // カードを出した後に選ぶこと（DaifugoPendingChoice）で、選んだもの
    // DaifugoGame.ResolveChoice() に渡し、IDaifugoCpuStrategy.ChoosePendingChoice() が返す
    // 選ぶことの種類（DaifugoChoiceKind）によって、使う項目が違う（GiveCards / ReturnCards / PassAroundCards / DiscardCards / BlastCards / EightCutCounter は Cards、BombRanks は Ranks、DemandCards は Target と Ranks の 1 つ）
    // 選ぶことの種類が増えた時は、ここに項目と作り方が増える
    public sealed class DaifugoChoiceAnswer
    {
        // 渡す・捨てるカード（カードを選ぶ場合。それ以外は空）
        public IReadOnlyList<Card> Cards { get; }

        // 選んだ数字（数字を選ぶ場合。それ以外は空）。9 もらいでジョーカーを選んだ場合は CardRank.None
        public IReadOnlyList<CardRank> Ranks { get; }

        // 選んだ相手のプレイヤー（9 もらい。それ以外は DaifugoGame.NoPlayer）
        public int Target { get; }

        private DaifugoChoiceAnswer(
            IReadOnlyList<Card> cards,
            IReadOnlyList<CardRank> ranks,
            int target = DaifugoGame.NoPlayer
        )
        {
            Cards = cards;
            Ranks = ranks;
            Target = target;
        }

        // カードを選んだ（7 渡し・9 戻し・K 牧師・10 捨て・4 爆破、4 止め・10 返し・7 カウンターで出すカード）
        public static DaifugoChoiceAnswer FromCards(IEnumerable<Card> cards)
        {
            if (cards == null)
            {
                throw new ArgumentNullException(nameof(cards));
            }

            return new DaifugoChoiceAnswer(cards.ToList().AsReadOnly(), Array.Empty<CardRank>());
        }

        // 何も出さない・選ばない（4 止め・10 返し・7 カウンターで、出さない場合）
        public static DaifugoChoiceAnswer Pass()
        {
            return new DaifugoChoiceAnswer(Array.Empty<Card>(), Array.Empty<CardRank>());
        }

        // 数字を選んだ（Q ボンバー）
        public static DaifugoChoiceAnswer FromRanks(IEnumerable<CardRank> ranks)
        {
            if (ranks == null)
            {
                throw new ArgumentNullException(nameof(ranks));
            }

            return new DaifugoChoiceAnswer(Array.Empty<Card>(), ranks.ToList().AsReadOnly());
        }

        // もらう相手と数字を選んだ（9 もらい。ジョーカーをもらう場合、rank は CardRank.None）
        public static DaifugoChoiceAnswer FromDemand(int target, CardRank rank)
        {
            return new DaifugoChoiceAnswer(Array.Empty<Card>(), new[] { rank }, target);
        }

        public override string ToString()
        {
            if (Target != DaifugoGame.NoPlayer)
            {
                return $"Demand(Player {Target}, {(Ranks[0] == CardRank.None ? "JK" : Ranks[0].ToString())})";
            }

            if (Ranks.Count > 0)
            {
                return $"Ranks({string.Join(",", Ranks)})";
            }

            return Cards.Count > 0 ? $"Cards({CardNotation.Format(Cards)})" : "Pass";
        }
    }
}
