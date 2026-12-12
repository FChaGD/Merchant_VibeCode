using System;

namespace Game.Core
{
    /// <summary>
    /// 마을 이벤트 발생 시점 값(Encounter.xlsx Event 시트 Moment 열, 설계 149 §3.1). 표 한 행만 보면 아는 오류라 임포터가 막는다 -
    /// Unity 없이 테스트하려고 임포터 밖 순수 함수로 뒀다(DialogueRowRules와 같은 방식).
    /// </summary>
    public static class TownEventMoments
    {
        public const string Enter = "Enter";
        private const string FacilityPrefix = "Facility:";

        public static string Facility(string facilityId) => FacilityPrefix + facilityId;

        public static bool IsFacility(string moment) => moment != null && moment.StartsWith(FacilityPrefix, StringComparison.Ordinal);

        /// <summary>오류 문구, 맞으면 null.</summary>
        public static string CheckRow(EventPlace place, string moment, EventOccurrence occurrence, EventRepeat repeat)
        {
            if (place != EventPlace.Town) return string.IsNullOrEmpty(moment) ? null : "Moment 열은 Place가 Town일 때만 쓴다.";
            if (string.IsNullOrEmpty(moment)) return $"마을 이벤트는 Moment({Enter} 또는 {FacilityPrefix}시설Id)가 있어야 한다.";
            if (moment != Enter && !IsKnownFacility(moment)) return $"Moment '{moment}'를 알 수 없다({Enter} 또는 {FacilityPrefix}시설Id).";
            if (occurrence != EventOccurrence.Fixed || repeat != EventRepeat.Once) return "마을 이벤트는 Occurrence가 Fixed, Repeat가 Once여야 한다.";
            return null;
        }

        private static bool IsKnownFacility(string moment)
        {
            if (!IsFacility(moment)) return false;
            var id = moment.Substring(FacilityPrefix.Length);
            foreach (var known in TownFacilityCatalog.AllFacilityIds) if (known == id) return true;
            return false;
        }
    }
}
