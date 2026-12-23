using System;
using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>상단과의 관계 - 한 인물은 언제나 이 중 하나다.</summary>
    public enum PartyStatus
    {
        None,
        /// <summary>시나리오상 상단과 함께 행동하는 것으로 보는 인물. 유닛이 아니라 HP·회복·배치·전투가 없다.</summary>
        Companion,
        /// <summary>상단에 고용된 캐릭터. 정비창 배치 여부와 무관하다.</summary>
        Crew,
    }

    /// <summary>인물의 소속 조회와 동행 전환(기획 156 §3.3). 상단원이 되는 쪽은 기존 고용 명단이 맡는다.</summary>
    public interface IPartyMembership
    {
        PartyStatus StatusOf(string personId);
        /// <summary>동행자로 만든다. 상단원이면 상단에서 빼고 전환한다 - 뺄 수 없으면 false이고 상단원으로 남는다.</summary>
        bool TryMakeCompanion(string personId);
        /// <summary>동행을 끝낸다. 동행자가 아니면 false.</summary>
        bool TryEndCompanion(string personId);
    }

    /// <summary>동행 기록 보관소. 여기에 직접 쓰면 상단원과 겹칠 수 있어 DI에 등록하지 않고 PartyMembership만 쓴다.</summary>
    public interface ICompanionStore
    {
        IReadOnlyList<string> Companions { get; }
        bool IsCompanion(string personId);
        void SetCompanion(string personId, bool on);
    }

    /// <summary>
    /// 동행자와 상단원이 겹치지 않게 한다(기획 156 §3.3). 상단원이 되는 경로(고용·이벤트 합류·디버그)가 여럿이라 호출처마다 처리하지 않고 고용 명단 변경 신호
    /// 하나로 동행을 끝낸다. 상단원에서 빠진 인물(이탈·사망)은 자동으로 동행자가 되지 않는다.
    /// </summary>
    public sealed class PartyMembership : IPartyMembership
    {
        private readonly ICompanionStore companions;
        private readonly List<string> promoted = new();
        private IHiredCharacterRoster roster;
        private Func<string, bool> releaseFromCrew;

        public PartyMembership(ICompanionStore companions) => this.companions = companions;

        /// <param name="releaseFromCrew">상단에서 빼기(배치 비우기 포함). HP 기록은 명단에서 빠질 때 HP 저장소가 지운다 - 다시 상단원이 되면 최대 HP다.</param>
        public void Bind(IHiredCharacterRoster newRoster, Func<string, bool> newReleaseFromCrew)
        {
            Unbind();
            roster = newRoster;
            releaseFromCrew = newReleaseFromCrew;
            if (roster == null) return;
            roster.OnHiredChanged += EndCompanionOfCrew;
            EndCompanionOfCrew();
        }

        public void Unbind()
        {
            if (roster != null) roster.OnHiredChanged -= EndCompanionOfCrew;
            roster = null;
            releaseFromCrew = null;
        }

        public PartyStatus StatusOf(string personId)
        {
            if (string.IsNullOrEmpty(personId)) return PartyStatus.None;
            if (roster != null && roster.IsHired(personId)) return PartyStatus.Crew;
            return companions.IsCompanion(personId) ? PartyStatus.Companion : PartyStatus.None;
        }

        public bool TryMakeCompanion(string personId)
        {
            if (string.IsNullOrEmpty(personId)) return false;
            if (StatusOf(personId) == PartyStatus.Crew && (releaseFromCrew == null || !releaseFromCrew(personId))) return false;
            companions.SetCompanion(personId, true);
            return true;
        }

        public bool TryEndCompanion(string personId)
        {
            if (StatusOf(personId) != PartyStatus.Companion) return false;
            companions.SetCompanion(personId, false);
            return true;
        }

        private void EndCompanionOfCrew()
        {
            promoted.Clear();
            foreach (var id in companions.Companions) if (roster.IsHired(id)) promoted.Add(id);
            foreach (var id in promoted) companions.SetCompanion(id, false);
        }
    }
}
