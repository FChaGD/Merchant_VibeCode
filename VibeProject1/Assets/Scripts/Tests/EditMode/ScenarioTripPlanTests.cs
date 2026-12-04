using System.Collections.Generic;
using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>시나리오 이동 여정(설계 138 §4.3) - 구간 시간 고정과 고정값 선택 규칙.</summary>
    public class ScenarioTripPlanTests
    {
        private static readonly TripTravelSettings Settings = TripTravelSettings.Default();

        private static TripPlan Plan() => new(new List<TripLeg>
        {
            new(1, 3, 500f, 40, false, "band", "grade", 75f, 1.5f, 0, 35),
            new(3, 4, 800f, 60, true, "band2", "grade2", 300f, 2.5f, 1, 55),
        }, Settings);

        [Test]
        public void WithFixedDuration_OverridesEveryLeg()
        {
            var plan = ScenarioTripPlan.WithFixedDuration(Plan(), 120f, Settings);
            Assert.AreEqual(120f, plan.Legs[0].DurationSeconds);
            Assert.AreEqual(120f, plan.Legs[1].DurationSeconds);
            Assert.AreEqual(TravelDayRules.ToDays(Settings, 120f), plan.Legs[0].EstimatedDays);
            Assert.AreEqual(240f, plan.TotalDurationSeconds);
        }

        [Test]
        public void WithFixedDuration_KeepsOtherLegValues()
        {
            var leg = ScenarioTripPlan.WithFixedDuration(Plan(), 120f, Settings).Legs[1];
            Assert.AreEqual(3, leg.FromCityId);
            Assert.AreEqual(4, leg.ToCityId);
            Assert.AreEqual(800f, leg.Distance);
            Assert.AreEqual(60, leg.Difficulty);
            Assert.IsTrue(leg.CrossesRegion);
            Assert.AreEqual("grade2", leg.GradeName);
            Assert.AreEqual(2.5f, leg.EncountersPerFiveMinutes);
            Assert.AreEqual(55, leg.BaseDifficulty);
        }

        [Test]
        public void FixedDuration_SurvivesRuntimeRecompute() => Assert.AreEqual(120f, ScenarioTripPlan.ResolveDuration(120f, 80f));

        [Test]
        public void NormalDepart_ClearsScenarioOverrides() => Assert.AreEqual(50f, ScenarioTripPlan.ResolveDuration(null, 50f));
    }
}
