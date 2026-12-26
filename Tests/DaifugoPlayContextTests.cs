using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Zizo.Daifugo.Tests
{
    public class DaifugoPlayContextTests
    {
        // 状況を省略すると、場が空・強さは普段どおり・縛りなし
        [Test]
        public void Constructor_DefaultsToEmptyField()
        {
            var context = new DaifugoPlayContext(DaifugoRuleSettings.Basic);

            Assert.AreSame(DaifugoRuleSettings.Basic, context.Settings);
            Assert.IsNull(context.FieldPlay);
            Assert.IsTrue(context.IsFieldEmpty);
            Assert.IsFalse(context.IsStrengthReversed);
            CollectionAssert.IsEmpty(context.LockedSuits);
            Assert.IsFalse(context.IsSuitLocked);
            Assert.IsFalse(context.IsTenSealed);
            Assert.IsFalse(context.IsSixBarrier);
        }

        // ルール設定は必須
        [Test]
        public void Constructor_Throws_WhenSettingsIsNull()
        {
            Assert.Throws<ArgumentNullException>(() => new DaifugoPlayContext(null));
        }

        // 縛られたスートはコピーして持つ（渡したリストを後から変えても影響しない）
        [Test]
        public void Constructor_CopiesLockedSuits()
        {
            var lockedSuits = new List<CardSuit> { CardSuit.Spade };
            var context = new DaifugoPlayContext(
                DaifugoRuleSettings.Basic,
                lockedSuits: lockedSuits
            );

            lockedSuits.Add(CardSuit.Heart);

            CollectionAssert.AreEqual(new[] { CardSuit.Spade }, context.LockedSuits);
            Assert.IsTrue(context.IsSuitLocked);
        }

        // 縛られているスートは読み取り専用で、キャストしても書き換えられない
        [Test]
        public void LockedSuits_IsReadOnly()
        {
            var context = new DaifugoPlayContext(
                DaifugoRuleSettings.Basic,
                lockedSuits: new[] { CardSuit.Spade }
            );

            ReadOnlyAssert.IsReadOnly(context.LockedSuits);
        }
    }
}
