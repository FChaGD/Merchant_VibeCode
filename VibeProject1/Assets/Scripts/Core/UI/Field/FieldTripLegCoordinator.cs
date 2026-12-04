using System;

namespace Game.Core
{
    /// <summary>
    /// 상행을 구간(다음 도시까지) 단위로 진행한다(Docs/기획/시스템/75번 §3.2-1, 설계 76번 §6.2). FieldUIController가 소유하는 plain C# 객체 - 뷰 조율
    /// (게이지·버튼·전투 전환)과 여정 진행(구간 시작·중간 도착·다음 구간)을 나누기 위해 뽑았다(SRP).
    /// 중간 도시에서는 현재 위치만 갱신하고 회복·배치 확정·Hub 진입 없이 알림 뒤 다음 구간을 출발한다(기획 75번 §4-17·§4-18) - 마지막 구간 도착만
    /// 기존 도착 흐름(onTripArrived)으로 넘긴다. 정비창 배치·이동 타이머는 시간 단위라 구간이 바뀌어도 그대로 이어진다(§4-21).
    /// 여정이 없으면(Field에서 바로 Play 등) 예전처럼 구간 하나(30초)로 진행한다.
    /// </summary>
    public sealed class FieldTripLegCoordinator
    {
        private const float LegArrivalNoticeSeconds = 2f;

        private readonly ISessionState sessionState;
        private readonly ITripItinerary itinerary;
        private readonly ITripCurrentLocationRepository currentLocation;
        private readonly IWorldMapReader worldMap;
        private readonly FieldProgressGaugeView gaugeView;
        private readonly FieldLegArrivalNoticeView noticeView;
        private readonly Action onTripArrived;
        private readonly ITripMilestoneSink milestones; // 선택적 - 중간 도시 도착 계기(설계 87번 §6.4)
        private readonly ICurrentLegDifficulty legDifficulty; // 선택적 - 없으면 계획 등급명(설계 89 §4.3)

        public FieldTripLegCoordinator(ISessionState sessionState, ITripItinerary itinerary, ITripCurrentLocationRepository currentLocation, IWorldMapReader worldMap,
            FieldProgressGaugeView gaugeView, FieldLegArrivalNoticeView noticeView, Action onTripArrived, ITripMilestoneSink milestones,
            ICurrentLegDifficulty legDifficulty = null)
        {
            this.legDifficulty = legDifficulty;
            this.milestones = milestones;
            this.sessionState = sessionState;
            this.itinerary = itinerary;
            this.currentLocation = currentLocation;
            this.worldMap = worldMap;
            this.gaugeView = gaugeView;
            this.noticeView = noticeView;
            this.onTripArrived = onTripArrived;
        }

        public void BeginFirstLeg() => BeginCurrentLeg();

        // SessionStateTracker.OnArrived - 구간 하나가 끝났다(진행은 이미 멈춘 상태).
        public void HandleLegArrived()
        {
            if (itinerary == null || !itinerary.HasItinerary || !itinerary.HasNextLeg)
            {
                // 여정은 최종 도착 처리가 끝날 때 지운다(ClearItinerary) - 도착 이벤트 조건(to 등)이 도착 구간을 읽는다(설계 139 §3.2).
                onTripArrived();
                return;
            }

            var arrivedCityId = itinerary.CurrentLeg.ToCityId;
            currentLocation?.SetCurrentCity(arrivedCityId); // 구간마다 갱신 - 상행이 도중에 끝나도 실제로 도착한 곳에 있다(기획 75번 §4-18)
            milestones?.Raise(TripMilestone.MidCityArrived);
            itinerary.AdvanceLeg();
            var message = $"구간 도착: {CityName(arrivedCityId)}";
            if (noticeView != null) noticeView.Show(message, LegArrivalNoticeSeconds, BeginCurrentLeg);
            else BeginCurrentLeg();
        }

        /// <summary>최종 도착 처리 마무리(상행 종료 직전)에 부른다.</summary>
        public void ClearItinerary() => itinerary?.Clear();

        private void BeginCurrentLeg()
        {
            if (itinerary == null || !itinerary.HasItinerary)
            {
                gaugeView.SetLegLabel(string.Empty);
                sessionState.Begin(TripTravelSettings.LegacyDurationSeconds);
                return;
            }

            RefreshLegLabel();
            // 실행 값 기준으로 시작한다 - 출발 뒤 도시 쌍 난이도가 바뀌었으면 계획 소요시간이 낡았다(설계 89 §4.3).
            sessionState.Begin(legDifficulty != null && legDifficulty.HasLeg ? legDifficulty.CurrentBaseDurationSeconds : itinerary.CurrentLeg.DurationSeconds);
        }

        /// <summary>이벤트로 현재 구간 난이도가 바뀌면 등급명을 다시 그린다(설계 89 §4.3).</summary>
        public void RefreshLegLabel()
        {
            if (itinerary == null || !itinerary.HasItinerary) return;
            var grade = legDifficulty != null && legDifficulty.HasLeg ? legDifficulty.CurrentGradeName : itinerary.CurrentLeg.GradeName;
            gaugeView.SetLegLabel(LegLabel(itinerary.IsScenarioTrip, itinerary.CurrentLegIndex, itinerary.LegCount, grade));
        }

        /// <summary>첫 이동은 게이지 바만(기획 135 31행), 구간이 하나면 등급만(사용자 결정 2026-12-04).</summary>
        public static string LegLabel(bool isScenarioTrip, int legIndex, int legCount, string grade)
        {
            if (isScenarioTrip) return string.Empty;
            return legCount > 1 ? $"구간 {legIndex + 1}/{legCount} · {grade}" : grade;
        }

        private string CityName(int cityId)
            => TripCityNames.DisplayName(worldMap, cityId);
    }
}
