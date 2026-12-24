using System;
using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>대화 대상 목록의 원천 중 상단 일원 - 고용 상단원(상단주 제외, 설계 88 §4.1). 동행 인물은 플레이어 대화 상태에서 더한다(설계 145 §4.1).</summary>
    public readonly struct CrewMember
    {
        public string CharacterId { get; }
        public string Name { get; }
        public CrewMember(string characterId, string name) { CharacterId = characterId; Name = name ?? characterId; }

        // 유닛의 DisplayName은 정비창용 직업명이라 대화·키워드에는 쓰지 않는다 - 말풍선 화자 이름과 같은 원천에서 캐릭터 이름을 찾는다.
        public static IReadOnlyList<CrewMember> ListOf(ICaravanRosterProvider roster, Func<string, string> nameOf)
        {
            var list = new List<CrewMember>();
            if (roster == null) return list;
            foreach (var unit in roster.GetRoster())
            {
                if (unit.Kind == FormationUnitKind.Character) list.Add(new CrewMember(unit.Id, nameOf(unit.Id) ?? unit.DisplayName));
            }
            return list;
        }
    }

    /// <summary>Field 말풍선 화면(설계 88 §5) - 화면 아무 데나 클릭(빈 곳)을 진행자에게 알린다.</summary>
    public interface ITripDialogueView : IDialogueStageView, IDialogueOptionsView
    {
        event Action Clicked;
    }

    /// <summary>
    /// 플레이어 대화 화면(설계 88 §6, 145 §6.2) - "대화" 버튼 + 같은 자리의 대상 목록 → 주제 목록. 버튼 활성은 두 조건의 곱이다 - 진행자 조건(대화 중·상행 정지 아님)은
    /// SetTalkAllowed, 화면 전환·인카운터 조건은 FieldUIController가 구현체에 직접 준다. 목록을 다시 누르면 닫는 동작은 화면이 스스로 처리한다.
    /// </summary>
    public interface IManualTalkView
    {
        event Action OpenRequested;
        event Action<string> MemberChosen;
        /// <summary>주제 선택 - null = "대화"(일반 대화), 그 밖 = 키워드 Id.</summary>
        event Action<string> TopicChosen;
        event Action BackRequested;
        /// <summary>화면이 스스로 목록을 닫았다(버튼 재클릭·상단 버튼 조건 꺼짐) - 진행자가 열림 상태를 끄게 알린다. 진행자가 닫을 때(HideMembers)는 내지 않는다.</summary>
        event Action ListClosed;
        void SetTalkAllowed(bool allowed);
        void ShowMembers(IReadOnlyList<TalkTarget> members);
        void ShowTopics(string targetName, IReadOnlyList<TalkTopic> topics);
        /// <summary>목록 전체(대상·주제)를 닫는다.</summary>
        void HideMembers();
    }

    /// <summary>도착 시퀀스로 넘어갈 때 상행 대화를 멈춘다(설계 145 §7) - FieldUIController만 쓴다.</summary>
    public interface ITripDialogueInterrupt
    {
        void StopForArrival();
    }

    public interface ITripDialogueStatus
    {
        bool IsRunning { get; }
        string CurrentDialogueId { get; }
        IReadOnlyList<DialogueTrigger> PendingTriggers { get; }
        /// <summary>전투 후 대화까지 남은 상행 시간. 음수 = 대기 없음.</summary>
        float AfterBattleSecondsRemaining { get; }
    }

    /// <summary>Field 로드마다 이번 씬의 화면을 진행자(Bootstrap 상주)에 연결한다 - FieldUIWiring만 쓴다.</summary>
    public interface ITripDialogueViewBinder
    {
        void BindViews(ITripDialogueView dialogueView, IManualTalkView manualTalkView);
    }

    /// <summary>디버그 전용 - 조건·횟수·화자 고용을 무시하고 즉시 시작한다(설계 88 §8).</summary>
    public interface ITripDialogueDebug : ITripDialogueStatus
    {
        bool DebugStart(string dialogueId);
    }
}
