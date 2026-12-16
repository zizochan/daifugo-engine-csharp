using System;
using NUnit.Framework;

namespace Zizo.Daifugo.Tests
{
    public class DaifugoGameResultTests
    {
        // 上がった順から、プレイヤー番号ごとの身分を決める
        [Test]
        public void Constructor_SetsTitlesByPlayer()
        {
            // 1 位: 2, 2 位: 0, 3 位: 3, 4 位: 1
            var result = new DaifugoGameResult(new[] { 2, 0, 3, 1 });

            Assert.AreEqual(4, result.PlayerCount);
            CollectionAssert.AreEqual(new[] { 2, 0, 3, 1 }, result.FinishOrder);
            CollectionAssert.AreEqual(
                new[]
                {
                    DaifugoTitle.Fugo,
                    DaifugoTitle.Daihinmin,
                    DaifugoTitle.Daifugo,
                    DaifugoTitle.Hinmin,
                },
                result.Titles
            );
        }

        // 渡した配列を後から変えても、結果は変わらない
        [Test]
        public void Constructor_CopiesFinishOrder()
        {
            int[] finishOrder = { 0, 1, 2 };
            var result = new DaifugoGameResult(finishOrder);

            finishOrder[0] = 2;

            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, result.FinishOrder);
        }

        // null は ArgumentNullException
        [Test]
        public void Constructor_Throws_WhenFinishOrderIsNull()
        {
            Assert.Throws<ArgumentNullException>(() => new DaifugoGameResult(null));
        }

        // 人数が MinPlayerCount（2 人）より少ない、範囲外の番号がある、番号が重なっている場合は ArgumentException
        [TestCase(new int[0])]
        [TestCase(new[] { 0 })]
        [TestCase(new[] { 0, 2 })]
        [TestCase(new[] { 0, -1, 1 })]
        [TestCase(new[] { 0, 1, 1 })]
        public void Constructor_Throws_WhenFinishOrderIsInvalid(int[] finishOrder)
        {
            Assert.Throws<ArgumentException>(() => new DaifugoGameResult(finishOrder));
        }

        // 2 人（MinPlayerCount）から作れる
        [Test]
        public void Constructor_AcceptsMinPlayerCount()
        {
            var result = new DaifugoGameResult(new[] { 1, 0 });

            CollectionAssert.AreEqual(
                new[] { DaifugoTitle.Daihinmin, DaifugoTitle.Daifugo },
                result.Titles
            );
        }

        // 順位は 0 始まり（0 = 1 位）
        [TestCase(2, 0)]
        [TestCase(0, 1)]
        [TestCase(3, 2)]
        [TestCase(1, 3)]
        public void GetPosition_ReturnsZeroBasedPosition(int player, int expected)
        {
            var result = new DaifugoGameResult(new[] { 2, 0, 3, 1 });

            Assert.AreEqual(expected, result.GetPosition(player));
        }

        // 身分からプレイヤーを探す
        [TestCase(DaifugoTitle.Daifugo, 2)]
        [TestCase(DaifugoTitle.Fugo, 0)]
        [TestCase(DaifugoTitle.Hinmin, 3)]
        [TestCase(DaifugoTitle.Daihinmin, 1)]
        public void FindPlayer_ReturnsPlayerWithTitle(DaifugoTitle title, int expected)
        {
            var result = new DaifugoGameResult(new[] { 2, 0, 3, 1 });

            Assert.AreEqual(expected, result.FindPlayer(title));
        }

        // その身分のプレイヤーがいなければ NoPlayer（3 人では富豪・貧民がいない）
        [TestCase(DaifugoTitle.Fugo)]
        [TestCase(DaifugoTitle.Hinmin)]
        public void FindPlayer_ReturnsNoPlayer_WhenTitleIsAbsent(DaifugoTitle title)
        {
            var result = new DaifugoGameResult(new[] { 1, 2, 0 });

            Assert.AreEqual(DaifugoGame.NoPlayer, result.FindPlayer(title));
            Assert.AreEqual(DaifugoTitle.Heimin, result.Titles[2]);
        }

        // 上がった順と身分は読み取り専用で、キャストしても書き換えられない
        [Test]
        public void Lists_AreReadOnly()
        {
            var result = new DaifugoGameResult(new[] { 2, 0, 3, 1 });

            ReadOnlyAssert.IsReadOnly(result.FinishOrder);
            ReadOnlyAssert.IsReadOnly(result.Titles);
        }
    }
}
