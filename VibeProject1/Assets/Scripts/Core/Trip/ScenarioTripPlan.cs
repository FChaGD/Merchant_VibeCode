using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>
    /// 시나리오 이동 여정 규칙(설계 138 §4.3). 구간 계획은 일반 계획기로 세우고 시간만 덮어쓴다 - 거리·난이도·등급은 그대로 두어 다른 시스템(빈도·난이도
    /// 표시)이 일반 상행과 같은 값을 읽게 한다. 고정 시간은 실행 중 난이도가 바뀌어도 유지된다(ResolveDuration).
    /// </summary>
    public static class ScenarioTripPlan
    {
        public static TripPlan WithFixedDuration(TripPlan plan, float durationSeconds, TripTravelSettings settings)
        {
            var legs = new List<TripLeg>(plan.Legs.Count);
            foreach (var leg in plan.Legs)
            {
                legs.Add(new TripLeg(leg.FromCityId, leg.ToCityId, leg.Distance, leg.Difficulty, leg.CrossesRegion, leg.BandName, leg.GradeName,
                    durationSeconds, leg.EncountersPerFiveMinutes, TravelDayRules.ToDays(settings, durationSeconds), leg.BaseDifficulty));
            }
            return new TripPlan(legs, settings);
        }

        /// <summary>구간 시간 - 고정값이 있으면 실행 값(난이도로 다시 계산한 시간) 대신 고정값.</summary>
        public static float ResolveDuration(float? fixedSeconds, float runtimeSeconds) => fixedSeconds ?? runtimeSeconds;
    }
}
