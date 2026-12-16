using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Zizo.Daifugo.Tests
{
    // ライブラリが返すリストが、外から書き換えられないことを確かめる
    internal static class ReadOnlyAssert
    {
        // IList<T> にキャストしても、要素の追加・置き換えができない（List や配列をそのまま返していない）
        public static void IsReadOnly<T>(IReadOnlyList<T> list)
        {
            Assert.IsNotNull(list);
            if (!(list is IList<T> mutableList))
            {
                return;
            }

            // 配列は IsReadOnly が true でも要素を置き換えられるので、置き換えも試す
            Assert.IsTrue(mutableList.IsReadOnly, $"{list.GetType()} can be modified");
            if (list.Count > 0)
            {
                Assert.Throws<NotSupportedException>(
                    () => mutableList[0] = list[0],
                    $"{list.GetType()} can be modified"
                );
            }
        }
    }
}
