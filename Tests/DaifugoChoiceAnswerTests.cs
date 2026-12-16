using System.Collections.Generic;
using NUnit.Framework;

namespace Zizo.Daifugo.Tests
{
    public class DaifugoChoiceAnswerTests
    {
        // 選んだカード・数字は読み取り専用で、キャストしても書き換えられない
        [Test]
        public void Lists_AreReadOnly()
        {
            ReadOnlyAssert.IsReadOnly(
                DaifugoChoiceAnswer.FromCards(CardNotation.ParseCards("S3 H4")).Cards
            );
            ReadOnlyAssert.IsReadOnly(
                DaifugoChoiceAnswer.FromRanks(new[] { CardRank.Three }).Ranks
            );
        }

        // 渡したリストを後から変えても、選んだものは変わらない
        [Test]
        public void FromCards_CopiesCards()
        {
            List<Card> cards = CardNotation.ParseCards("S3 H4");
            DaifugoChoiceAnswer answer = DaifugoChoiceAnswer.FromCards(cards);

            cards.Clear();

            CollectionAssert.AreEqual(CardNotation.ParseCards("S3 H4"), answer.Cards);
        }
    }
}
