using System;
using System.Collections.Generic;

namespace Game.Core
{
    [Serializable]
    public sealed class MiniTalkLine
    {
        /// <summary>인물(Person) 또는 캐릭터 Id.</summary>
        public string Speaker;
        public string Text;
    }

    /// <summary>미니 대사창 대화 하나(설계 176 §2) - Encounter.xlsx MiniTalk 행과 그 MiniTalkLine 행들. Id는 이력에 기록하므로 이벤트·대화 Id와 겹치면 안 된다.</summary>
    [Serializable]
    public sealed class MiniTalkEntry
    {
        public string Id;
        /// <summary>뜨는 시점(MiniTalkMoments).</summary>
        public string Moment;
        public List<EncounterCondition> Conditions = new();
        public List<MiniTalkLine> Lines = new();
    }

    /// <summary>미니 대사 조회 - 미니 대사창만 쓰므로 기존 콘텐츠 조회 계약에 섞지 않았다(ISP).</summary>
    public interface IMiniTalkContentReader
    {
        IReadOnlyList<MiniTalkEntry> MiniTalks { get; }
    }

    /// <summary>뜨는 시점 이름과 행 검사(설계 176 §3). 표 한 행만 보면 아는 오류라 임포터가 막는다 - TownEventMoments와 같은 방식.</summary>
    public static class MiniTalkMoments
    {
        private const string CategoryPrefix = "Category:";
        private const string ProbePrefix = "Probe:";

        /// <summary>마을 지구 화면에 들어갔을 때.</summary>
        public static string Category(string categoryId) => CategoryPrefix + categoryId;

        /// <summary>정탐을 시작했을 때(설계 177 §8).</summary>
        public static string Probe(string probeId) => ProbePrefix + probeId;

        /// <summary>정탐 시점이면 그 정탐 Id. 정탐이 있는지는 다른 표를 봐야 알아 자산 테스트가 확인한다.</summary>
        public static bool TryGetProbeId(string moment, out string probeId)
        {
            var isProbe = moment != null && moment.StartsWith(ProbePrefix, StringComparison.Ordinal) && moment.Length > ProbePrefix.Length;
            probeId = isProbe ? moment.Substring(ProbePrefix.Length) : null;
            return isProbe;
        }

        /// <summary>오류 문구, 맞으면 null.</summary>
        public static string CheckRow(MiniTalkEntry entry)
        {
            if (!IsKnown(entry.Moment)) return $"Moment '{entry.Moment}'를 알 수 없다({CategoryPrefix}지구Id 또는 {ProbePrefix}정탐Id).";
            if (entry.Lines.Count == 0) return "MiniTalkLine 시트에 대사가 없다.";
            foreach (var c in entry.Conditions)
                if (!EncounterConditionKeys.IsAllowedAt(c.Key, EventPlace.Town)) return $"조건 '{c.Key}'는 마을에서 쓸 수 없다.";
            return null;
        }

        private static bool IsKnown(string moment)
        {
            if (TryGetProbeId(moment, out _)) return true;
            foreach (var id in TownFacilityCatalog.CategoryIds) if (moment == Category(id)) return true;
            return false;
        }
    }
}
