using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>
    /// 기본값 채우기 메뉴 채우기 계획(설계 130 §6.6, 검진 11번) - 빈 라이브러리, 일부만 빈 항목, 다 찬 항목, 표에 없는 테이블 종류(기본 도형).
    /// </summary>
    public class UnitVisualDefaultsPlanTests
    {
        private static (bool, bool, bool) Missing(string _) => (false, false, false);

        [Test]
        public void EmptyLibrary_FillsAllSeedKindsWithTheirShapes()
        {
            var plan = UnitVisualDefaultsPlan.Build(Missing, null);

            CollectionAssert.AreEqual(UnitVisualDefaultsPlan.Defaults.Select(s => s.kind), plan.Select(f => f.Kind));
            Assert.IsTrue(plan.All(f => f.IsNewEntry && f.FillIcon && f.FillPlaceholder && !f.IsDefaultShape));
            Assert.AreEqual(UnitVisualDefaultsPlan.Shape.Hexagon, plan.Single(f => f.Kind == "ShieldBearer").Shape);
            Assert.AreEqual(UnitVisualDefaultsPlan.Shape.Triangle, plan.Single(f => f.Kind == "Wagon").Shape);
        }

        [Test]
        public void FilledEntries_AreLeftAlone_PartialEntries_FillOnlyTheEmptyValue()
        {
            var plan = UnitVisualDefaultsPlan.Build(kind => kind switch
            {
                "Warrior" => (true, true, false), // 아이콘은 사용자가 바꿈 - 대체 도형만 비었음
                _ => (true, true, true),
            }, null);

            var fill = plan.Single();
            Assert.AreEqual("Warrior", fill.Kind);
            Assert.IsFalse(fill.IsNewEntry);
            Assert.IsFalse(fill.FillIcon, "사용자가 바꾼 값은 덮어쓰지 않는다");
            Assert.IsTrue(fill.FillPlaceholder);
        }

        [Test]
        public void TableOnlyKind_GetsDefaultShape_SeedAndDuplicateAndEmptyKindsIgnored()
        {
            var tableKinds = new List<string> { "Warrior", "Lancer", "Lancer", "", null, "Marauder" };
            var plan = UnitVisualDefaultsPlan.Build(kind => kind == "Lancer" ? (false, false, false) : (true, true, true), tableKinds);

            var fill = plan.Single();
            Assert.AreEqual("Lancer", fill.Kind);
            Assert.AreEqual(UnitVisualDefaultsPlan.DefaultShape, fill.Shape);
            Assert.IsTrue(fill.IsDefaultShape, "메뉴가 경고한다");
        }

        [Test]
        public void AllFilled_NoPlan()
        {
            Assert.IsEmpty(UnitVisualDefaultsPlan.Build(_ => (true, true, true), new[] { "Warrior", "Archer" }));
        }
    }
}
