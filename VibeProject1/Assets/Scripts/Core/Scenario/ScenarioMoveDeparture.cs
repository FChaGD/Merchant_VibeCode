using System;

namespace Game.Core
{
    /// <summary>
    /// '이동' 출발(설계 138 §4.2·§4.3). 정식 상행 출발 절차(TripDepartureFlow)의 경고·임시 보관 버림·초과 디냘 버림을 거치지 않고 구간만 확정한다.
    /// 현재 위치를 출발 도시로 먼저 맞춘다 - 테이블이 출발지를 정하므로, 현재 위치가 어긋나 있어도 도착 처리(현재 위치 = 도착지)와 지도 표시가 일관된다.
    /// 도착지는 정식 지정 경로(클릭 판정)로 넣는다 - 도착 처리가 도착지 배정을 읽기 때문이다. 구간 계획을 못 세워도 정식 출발처럼 여정 없이 전환한다.
    /// </summary>
    public sealed class ScenarioMoveDeparture
    {
        private readonly ITripCurrentLocationRepository location;
        private readonly ITripDestinationAssigner destination;
        private readonly ITripRouteReader routes;
        private readonly IScenarioTripDeparture departure;
        private readonly IScenarioMovePending pending;
        private readonly Action requestTransition;
        private readonly Action<string> warn;

        public ScenarioMoveDeparture(ITripCurrentLocationRepository location, ITripDestinationAssigner destination, ITripRouteReader routes,
            IScenarioTripDeparture departure, IScenarioMovePending pending, Action requestTransition, Action<string> warn)
        {
            this.location = location;
            this.destination = destination;
            this.routes = routes;
            this.departure = departure;
            this.pending = pending;
            this.requestTransition = requestTransition;
            this.warn = warn;
        }

        public void Depart(ScenarioMoveRow row)
        {
            location?.SetCurrentCity(row.FromCityId);
            if (destination != null && routes != null)
            {
                destination.Reset();
                destination.HandleCityClicked(row.ToCityId, routes);
            }
            float? duration = row.HasFixedDuration ? row.DurationSeconds : null;
            if (departure == null || !departure.TryDepartScenario(row.FromCityId, row.ToCityId, duration, row.AllowRandomEncounters))
            {
                warn($"{nameof(ScenarioMoveDeparture)}: 시나리오 이동 {row.Id}({row.FromCityId} → {row.ToCityId})의 구간을 세우지 못해 여정 없이 출발한다.");
            }
            pending?.Clear();
            requestTransition?.Invoke();
        }
    }

    /// <summary>'이동' 창 선택 상태(설계 138 §4.2) - 출발지 클릭은 반응 없음, 도착지 클릭은 선택(토글 아님). 선택되면 출발 버튼이 나타난다.</summary>
    public sealed class ScenarioMoveSelection
    {
        public bool DestinationSelected { get; private set; }
        public event Action Changed;

        public void Click(bool isDestination)
        {
            if (!isDestination || DestinationSelected) return;
            DestinationSelected = true;
            Changed?.Invoke();
        }

        public void Reset() => DestinationSelected = false;
    }
}
