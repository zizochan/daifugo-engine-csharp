using System;
using System.Collections.Generic;
using System.Linq;

namespace Zizo.Daifugo
{
    // 結果・視点の型が持つ、書き換えられないリストを作る
    internal static class ReadOnlyLists
    {
        // 書き換えられないリストにする（null なら空）。元のリストを後で変えても影響しないように写す
        public static IReadOnlyList<T> From<T>(IEnumerable<T> items)
        {
            return items == null
                ? (IReadOnlyList<T>)Array.Empty<T>()
                : Array.AsReadOnly(items.ToArray());
        }
    }
}
