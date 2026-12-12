using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>숙소 화면 제한(설계 149 §6) - 해금 키로 나타내는 하루 강제 휴식과 물품 탭.</summary>
    public class InnStayRulesTests
    {
        private sealed class Unlocks : IUnlockReader
        {
            public readonly HashSet<string> Open = new();
            public bool IsUnlocked(string key) => Open.Contains(key);
            public event Action Changed { add { } remove { } }
            public event Action<string> Unlocked { add { } remove { } }
        }

        private static readonly string[] Tabs = { InventoryPopupIds.Equipment, InventoryPopupIds.Consumable, InventoryPopupIds.PersonalItem };
        private const int DefaultTab = 2;

        [Test]
        public void NoReader_EverythingOpen()
        {
            var rules = InnStayRules.Read(null);
            Assert.IsTrue(rules.CanLeave);
            Assert.IsTrue(rules.CanChangeDays);
            Assert.AreEqual(DefaultTab, InnStayRules.PickTab(Tabs, DefaultTab, null));
        }

        [Test]
        public void Keys_AreIndependent()
        {
            var unlocks = new Unlocks();
            Assert.IsFalse(InnStayRules.Read(unlocks).CanLeave);
            unlocks.Open.Add(UnlockKeys.InnLeave);
            var rules = InnStayRules.Read(unlocks);
            Assert.IsTrue(rules.CanLeave);
            Assert.IsFalse(rules.CanChangeDays);
        }

        [Test]
        public void Tabs_FollowInventoryKeys()
        {
            var unlocks = new Unlocks();
            Assert.AreEqual(-1, InnStayRules.PickTab(Tabs, DefaultTab, unlocks), "전부 잠김 - 탭 영역을 숨긴다");
            unlocks.Open.Add(UnlockKeys.InventoryConsumable);
            Assert.IsFalse(InnStayRules.IsTabVisible(InventoryPopupIds.Equipment, unlocks));
            Assert.AreEqual(1, InnStayRules.PickTab(Tabs, DefaultTab, unlocks), "기본 탭이 잠기면 보이는 첫 탭");
            unlocks.Open.Add(UnlockKeys.InventoryPersonalItem);
            Assert.AreEqual(DefaultTab, InnStayRules.PickTab(Tabs, DefaultTab, unlocks));
        }
    }
}
