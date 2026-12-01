using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>
    /// 상행 지도 출발·도착 표식 깜빡임 투명도(설계 134 §5.4) - 0.45~1 사이를 1.2초 주기로 오간다.
    /// </summary>
    public class TripMarkerBlinkTests
    {
        private const float Tolerance = 1e-3f;

        [Test]
        public void Alpha_RepeatsEveryPeriod()
        {
            Assert.AreEqual(TripMarkerBlink.Alpha(0f), TripMarkerBlink.Alpha(1.2f), Tolerance);
            Assert.AreEqual(TripMarkerBlink.Alpha(0.3f), TripMarkerBlink.Alpha(1.5f), Tolerance);
        }

        [Test]
        public void Alpha_StaysWithinRange_AndReachesBothEnds()
        {
            var min = float.MaxValue;
            var max = float.MinValue;
            for (var t = 0f; t <= 2.4f; t += 0.05f)
            {
                var alpha = TripMarkerBlink.Alpha(t);
                Assert.GreaterOrEqual(alpha, 0.45f - Tolerance);
                Assert.LessOrEqual(alpha, 1f + Tolerance);
                min = System.Math.Min(min, alpha);
                max = System.Math.Max(max, alpha);
            }

            Assert.AreEqual(0.45f, min, Tolerance);
            Assert.AreEqual(1f, max, Tolerance);
        }

        [Test]
        public void Constants_MatchDesign()
        {
            Assert.AreEqual(0.45f, TripMarkerBlink.MinAlpha);
            Assert.AreEqual(1.2f, TripMarkerBlink.PeriodSeconds);
        }
    }
}
