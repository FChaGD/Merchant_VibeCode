namespace Game.Core
{
    /// <summary>
    /// 현재 여정이 무작위 전투·이벤트·대화를 허용하는지(설계 138 §4.3). 확정 이벤트·상황 대화·수동 대화는 막지 않는다. 일반 상행은 항상 허용.
    /// </summary>
    public interface ITripRandomEncounterPolicy
    {
        bool AllowsRandomEncounters { get; }
    }

    /// <summary>시나리오 이동 출발(설계 138 §4.3) - 구간 계획 후 시간을 고정하고(null = 일반 계산) 무작위 허용 여부를 여정에 싣는다.</summary>
    public interface IScenarioTripDeparture
    {
        bool TryDepartScenario(int fromCityId, int toCityId, float? durationSeconds, bool allowRandomEncounters);
    }
}
