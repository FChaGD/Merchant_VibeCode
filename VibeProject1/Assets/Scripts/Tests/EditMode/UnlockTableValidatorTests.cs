using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>해금 테이블 검사(설계 137 §5.2) - 코드 상수와 테이블 Key가 1:1이어야 하고, 패널·조건이 유효해야 한다.</summary>
    public class UnlockTableValidatorTests
    {
        private static List<UnlockRow> FullTable()
        {
            var rows = new List<UnlockRow>();
            var id = 1;
            foreach (var key in UnlockKeys.All)
            {
                var panel = UnlockKeys.KeysOfPanel(UnlockKeys.PanelCurrency).Contains(key) ? UnlockKeys.PanelCurrency
                    : UnlockKeys.KeysOfPanel(UnlockKeys.PanelInventoryShortcuts).Contains(key) ? UnlockKeys.PanelInventoryShortcuts : "";
                rows.Add(new UnlockRow { Id = id++, Key = key, Panel = panel, Condition = "" });
            }
            return rows;
        }

        [Test]
        public void FullTable_Passes() => Assert.DoesNotThrow(() => UnlockTableValidator.Validate(FullTable()));

        [Test]
        public void DuplicateId_Throws()
        {
            var rows = FullTable();
            rows[1].Id = rows[0].Id;
            Assert.Throws<FormatException>(() => UnlockTableValidator.Validate(rows));
        }

        [Test]
        public void DuplicateKey_Throws()
        {
            var rows = FullTable();
            rows.Add(new UnlockRow { Id = 999, Key = rows[0].Key, Panel = rows[0].Panel });
            Assert.Throws<FormatException>(() => UnlockTableValidator.Validate(rows));
        }

        [Test]
        public void EmptyKey_Throws()
        {
            var rows = FullTable();
            rows.Add(new UnlockRow { Id = 999, Key = " " });
            Assert.Throws<FormatException>(() => UnlockTableValidator.Validate(rows));
        }

        [Test]
        public void MissingCodeKey_Throws()
        {
            var rows = FullTable();
            rows.RemoveAll(r => r.Key == UnlockKeys.Departure);
            Assert.Throws<FormatException>(() => UnlockTableValidator.Validate(rows));
        }

        [Test]
        public void UnknownKey_Throws()
        {
            var rows = FullTable();
            rows.Add(new UnlockRow { Id = 999, Key = "Foo" });
            Assert.Throws<FormatException>(() => UnlockTableValidator.Validate(rows));
        }

        [Test]
        public void UnknownPanel_Throws()
        {
            var rows = FullTable();
            rows[0].Panel = "NoSuchPanel";
            Assert.Throws<FormatException>(() => UnlockTableValidator.Validate(rows));
        }

        [Test]
        public void InvalidCondition_Throws()
        {
            var rows = FullTable();
            rows[0].Condition = "month:13";
            Assert.Throws<FormatException>(() => UnlockTableValidator.Validate(rows));
        }

        [TestCase("progress:50")]
        [TestCase("quest:q1")]
        [TestCase("town:1")]
        [TestCase("region:1")]
        public void ConditionNeedingPlace_Throws(string condition)
        {
            var rows = FullTable();
            rows[0].Condition = condition;
            var e = Assert.Throws<FormatException>(() => UnlockTableValidator.Validate(rows));
            StringAssert.Contains("장소가 없어", e.Message);
        }

        [TestCase("flag:met_ifine")]
        [TestCase("seen:Opening")]
        [TestCase("month:3")]
        public void GlobalCondition_Passes(string condition)
        {
            var rows = FullTable();
            rows[0].Condition = condition;
            Assert.DoesNotThrow(() => UnlockTableValidator.Validate(rows));
        }

        [TestCase("Y", true)]
        [TestCase(" Y ", true)]
        [TestCase("", false)]
        [TestCase(null, false)]
        public void ParseHighlight_YOrBlank(string text, bool expected) => Assert.AreEqual(expected, UnlockTableValidator.ParseHighlight(text, 1));

        [TestCase("y")]
        [TestCase("N")]
        [TestCase("1")]
        public void ParseHighlight_Other_Throws(string text)
        {
            var e = Assert.Throws<FormatException>(() => UnlockTableValidator.ParseHighlight(text, 19));
            StringAssert.Contains("19", e.Message);
        }

        [Test]
        public void Highlight_OnlyOnFacilityRows()
        {
            var rows = FullTable();
            rows.First(r => r.Key == UnlockKeys.Facility(TownFacilityIds.Tavern)).Highlight = true;
            Assert.DoesNotThrow(() => UnlockTableValidator.Validate(rows));
            rows.First(r => r.Key == UnlockKeys.Departure).Highlight = true;
            Assert.Throws<FormatException>(() => UnlockTableValidator.Validate(rows));
        }

        [Test]
        public void FacilityKeys_AreIncludedInAll()
        {
            Assert.That(UnlockKeys.All, Does.Contain(UnlockKeys.Facility(TownFacilityIds.Inn)));
            Assert.That(UnlockKeys.All.Count, Is.EqualTo(19 + TownFacilityCatalog.AllFacilityIds.Count));
        }
    }
}
