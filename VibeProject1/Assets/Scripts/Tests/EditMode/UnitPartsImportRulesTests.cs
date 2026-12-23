using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>파츠 가져오기 규칙(설계 153 §6.4) - 종류별 대기 길이, 프레임과 같은 공격 타이밍.</summary>
    public class UnitPartsImportRulesTests
    {
        [Test]
        public void ScaleKeys_StretchesToTargetLength()
        {
            CollectionAssert.AreEqual(new[] { 0f, 1.4f, 2.8f }, UnitPartsImportRules.ScaleKeys(new[] { 0f, 1.0625f, 2.125f }, 2.125f, 2.8f), new FloatTolerance());
        }

        [Test]
        public void TimingMismatch_SameValues_ReturnsNull()
        {
            Assert.IsNull(UnitPartsImportRules.TimingMismatch("Marauder", new UnitAttackTiming(0.25f, 0.666f), 0.25f, 0.666f));
            Assert.IsNull(UnitPartsImportRules.TimingMismatch("New", default, 0.4f, 1f), "프레임 공격이 없으면 비교하지 않는다");
        }

        [Test]
        public void TimingMismatch_DifferentHit_Describes()
        {
            var message = UnitPartsImportRules.TimingMismatch("Marauder", new UnitAttackTiming(0.25f, 0.666f), 0.333f, 0.666f);
            StringAssert.Contains("0.333", message);
            StringAssert.Contains("0.250", message);
        }

        private sealed class FloatTolerance : System.Collections.IComparer
        {
            public int Compare(object x, object y) => System.Math.Abs((float)x - (float)y) < 1e-4f ? 0 : 1;
        }
    }
}
