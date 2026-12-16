using System.Linq;
using NUnit.Framework;

namespace Zizo.Daifugo.Tests
{
    public class DaifugoTitlesTests
    {
        // 人数ごとの、1 位からの身分
        [TestCase(3, new[] { DaifugoTitle.Daifugo, DaifugoTitle.Heimin, DaifugoTitle.Daihinmin })]
        [TestCase(
            4,
            new[]
            {
                DaifugoTitle.Daifugo,
                DaifugoTitle.Fugo,
                DaifugoTitle.Hinmin,
                DaifugoTitle.Daihinmin,
            }
        )]
        [TestCase(
            5,
            new[]
            {
                DaifugoTitle.Daifugo,
                DaifugoTitle.Fugo,
                DaifugoTitle.Heimin,
                DaifugoTitle.Hinmin,
                DaifugoTitle.Daihinmin,
            }
        )]
        public void FromPosition_ReturnsTitleForEachPosition(
            int playerCount,
            DaifugoTitle[] expected
        )
        {
            DaifugoTitle[] titles = Enumerable
                .Range(0, playerCount)
                .Select(position => DaifugoTitles.FromPosition(position, playerCount))
                .ToArray();

            CollectionAssert.AreEqual(expected, titles);
        }

        // 結果は、プレイヤー番号ごとの身分を返す
        [Test]
        public void GameResult_ReturnsTitlesByPlayer()
        {
            var result = new DaifugoGameResult(new[] { 2, 0, 3, 1 });

            Assert.AreEqual(DaifugoTitle.Fugo, result.Titles[0]);
            Assert.AreEqual(DaifugoTitle.Daihinmin, result.Titles[1]);
            Assert.AreEqual(DaifugoTitle.Daifugo, result.Titles[2]);
            Assert.AreEqual(DaifugoTitle.Hinmin, result.Titles[3]);
            Assert.AreEqual(2, result.FindPlayer(DaifugoTitle.Daifugo));
            Assert.AreEqual(3, result.GetPosition(1));
        }
    }
}
