using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>상행 게이지의 구간 라벨(기획 135 31행, 사용자 결정 2026-12-04).</summary>
    public class FieldTripLegLabelTests
    {
        [TestCase(true, 0, 1, "")]
        [TestCase(true, 0, 2, "")]
        [TestCase(false, 0, 1, "보통")]
        [TestCase(false, 1, 3, "구간 2/3 · 보통")]
        public void Label(bool isScenarioTrip, int legIndex, int legCount, string expected)
            => Assert.AreEqual(expected, FieldTripLegCoordinator.LegLabel(isScenarioTrip, legIndex, legCount, "보통"));
    }
}
