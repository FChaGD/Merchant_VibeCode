using System;
using System.Collections.Generic;

namespace Game.Core
{
    public enum EventOccurrence { Random, Fixed }

    /// <summary>발생 장소(설계 109 §3.1) - 장소별 후보 목록을 섞지 않는다. Arrival = 최종 도착 순간의 확정 이벤트(설계 139 §3.1, 조건·명령 규칙은 상행과 같다).</summary>
    /// <remarks>Town = 마을(Hub)에 들어오거나 시설에 들어갈 때(설계 149 §3). 자산이 정수로 저장하므로 새 값은 끝에만 더한다.</remarks>
    public enum EventPlace { Trip, Rest, Arrival, Opening, Town }

    /// <summary>장소 오류 문구용 이름 - 임포터(표 검사)와 검증기(대본 검사)가 같은 말로 알린다.</summary>
    public static class EventPlaceNames
    {
        public static string Of(EventPlace place) => place switch { EventPlace.Rest => "휴식", EventPlace.Arrival => "도착", EventPlace.Opening => "오프닝", EventPlace.Town => "마을", _ => "상행" };
    }

    /// <summary>확정 이벤트 대기열 우선순위(설계 87 §5.4) - 선언 순서가 곧 우선순위다(작을수록 먼저). 값 순서를 바꾸지 말 것.</summary>
    public enum EventImportance { Scenario, Core, Side, Normal }

    /// <summary>Once = 게임 전체 1회, PerTrip = 상행마다 1회까지(기획 86 §3.1).</summary>
    public enum EventRepeat { Once, PerTrip }

    /// <summary>
    /// Fixed = 조건(progress 등)이 성립하면 이벤트 검사 주기에 확정 발생(설계 140 §3) - 무작위 차단과 무관. Talk* = 플레이어가 거는 대화(설계 145 §2.1):
    /// Talk 랜덤 일반 대화, TalkConfirmed 확정 대화 정의(스택에 있을 때만 후보), TalkKeyword 키워드 반응, TalkRepeat 반복 대사. 자산은 정수로 저장하므로 값을 고정한다(2·3은 폐기된 Manual·ManualRepeat).
    /// </summary>
    public enum DialogueOccurrence { Random, Trigger, Fixed = 4, Talk, TalkConfirmed, TalkKeyword, TalkRepeat }

    public enum DialogueTrigger { None, Departure, AfterBattle, AfterEvent, MidCityArrival }

    /// <summary>Encounter.xlsx Event 행 1개(설계 87 §3.1). 대사·분기·효과는 YarnNode가 가리키는 Yarn 노드에 있다.</summary>
    [Serializable]
    public sealed class EventEntry
    {
        public string Id;
        public string YarnNode;
        public EventOccurrence Occurrence;
        public EventPlace Place = EventPlace.Trip;
        /// <summary>마을 이벤트 전용 - 발생 시점(TownEventMoments). 다른 장소는 빈칸.</summary>
        public string Moment = string.Empty;
        /// <summary>EventStrings 시트의 제목 - 휴식 진행 화면 이벤트 기록 목록에 쓴다(설계 109 §3.1). 휴식 이벤트는 필수.</summary>
        public string Title = string.Empty;
        public EventImportance Importance = EventImportance.Normal;
        public EventRepeat Repeat = EventRepeat.PerTrip;
        public int Weight = 100;
        public List<EncounterCondition> Conditions = new();
    }

    /// <summary>Encounter.xlsx Dialogue 행 1개. 화자 열의 캐릭터가 전원 고용 상태여야 후보가 된다(외부 인물 제외, 설계 87 §5.2).</summary>
    [Serializable]
    public sealed class DialogueEntry
    {
        public string Id;
        public string YarnNode;
        public DialogueOccurrence Occurrence;
        public DialogueTrigger Trigger;
        public List<string> Speakers = new();
        public int Weight = 100;
        public List<EncounterCondition> Conditions = new();
        /// <summary>TalkKeyword 전용 - 반응할 키워드 Id. 빈칸 = 공용 Placeholder 반응(설계 145 §2.1).</summary>
        public string Keyword = string.Empty;
        /// <summary>TalkRepeat 전용 - 반복 대상(확정 대화 Id 또는 키워드 Id). 빈칸 = 캐릭터 공용 반복 대사.</summary>
        public string RepeatOf = string.Empty;
    }

    /// <summary>공용 = 모든 대화 대상에게 물을 수 있음, 특수 = 부여할 때 지정한 대상에게만(기획 144 §8.1).</summary>
    public enum KeywordScope { Common, Special }

    /// <summary>Encounter.xlsx Keyword 행 1개(설계 145 §2.2). 이름은 KeywordStrings 시트에서 온다.</summary>
    [Serializable]
    public sealed class KeywordEntry
    {
        public string Id;
        public KeywordScope Scope;
        public string Name;
    }

    /// <summary>
    /// 플레이어 대화 행의 열 조합 검사(설계 145 §2.1) - 표 한 행만 보면 아는 오류라 임포터가 막는다. Unity 없이 테스트하려고 임포터 밖 순수 함수로 뒀다.
    /// </summary>
    public static class DialogueRowRules
    {
        /// <summary>오류 문구, 맞으면 null. keyword·repeatOf는 빈칸이면 null.</summary>
        public static string Check(DialogueOccurrence occurrence, string keyword, string repeatOf, int speakerCount)
        {
            if (!string.IsNullOrEmpty(keyword) && occurrence != DialogueOccurrence.TalkKeyword) return "Keyword 열은 Occurrence가 TalkKeyword일 때만 쓴다.";
            if (!string.IsNullOrEmpty(repeatOf) && occurrence != DialogueOccurrence.TalkRepeat) return "RepeatOf 열은 Occurrence가 TalkRepeat일 때만 쓴다.";
            switch (occurrence)
            {
                case DialogueOccurrence.Talk:
                case DialogueOccurrence.TalkConfirmed:
                    return speakerCount == 1 ? null : $"{occurrence}는 Speakers가 정확히 1명이어야 한다(말을 거는 대상).";
                case DialogueOccurrence.TalkKeyword:
                case DialogueOccurrence.TalkRepeat:
                    return speakerCount <= 1 ? null : $"{occurrence}는 Speakers가 1명 또는 빈칸(모든 대상)이어야 한다.";
                default:
                    return null;
            }
        }
    }

    /// <summary>외부 인물(기획 86 §4.1). 이름은 PersonStrings 시트에서 온다.</summary>
    [Serializable]
    public sealed class PersonEntry
    {
        public string Id;
        public string Name;
        /// <summary>인물 그림 키(설계 140 §5.4) - 빈칸 = Placeholder 색, None = 그림 없이 이름만.</summary>
        public string IllustrationKey;
        /// <summary>등장 연출(설계 140 §6) - 이름 워드아트 그림 키(그림이 없으면 이 글자를 그대로, 빈칸 = 인물 이름), 상체 확대 영역, 필터. 해석은 CharacterIntroSpec.</summary>
        public string IntroName = string.Empty;
        public string IntroCrop = string.Empty;
        public string IntroFilter = string.Empty;
    }
}
