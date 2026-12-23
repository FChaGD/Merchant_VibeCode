using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>한 인물이 동행자이면서 상단원일 수 없다(기획 156 §3.3) - 어느 경로로 바뀌어도 하나만 남는지.</summary>
    public class PartyMembershipTests
    {
        private sealed class Roster : IHiredCharacterRoster
        {
            private readonly HashSet<string> hired = new();
            public event Action OnHiredChanged;
            public bool IsHired(string id) => hired.Contains(id);
            public int CountHiredOfClass(string c) => 0;
            public bool TryAddHired(string id) { var ok = hired.Add(id); OnHiredChanged?.Invoke(); return ok; }
            public bool Remove(string id) { var ok = hired.Remove(id); OnHiredChanged?.Invoke(); return ok; }
        }

        private const string Id = "ifine";
        private Roster roster;
        private PlayerTalkState store;
        private PartyMembership party;

        [SetUp]
        public void SetUp()
        {
            roster = new Roster();
            store = new PlayerTalkState();
            party = new PartyMembership(store);
            party.Bind(roster, roster.Remove);
        }

        private void AssertOnly(PartyStatus expected)
        {
            Assert.AreEqual(expected, party.StatusOf(Id));
            Assert.AreEqual(expected == PartyStatus.Companion, store.IsCompanion(Id));
            Assert.AreEqual(expected == PartyStatus.Crew, roster.IsHired(Id));
        }

        [Test]
        public void Companion_BecomesCrew_WhenHiredByAnyPath()
        {
            Assert.IsTrue(party.TryMakeCompanion(Id));
            AssertOnly(PartyStatus.Companion);
            roster.TryAddHired(Id);
            AssertOnly(PartyStatus.Crew);
        }

        [Test]
        public void Crew_BecomesCompanion_AndLeavesRoster()
        {
            roster.TryAddHired(Id);
            Assert.IsTrue(party.TryMakeCompanion(Id));
            AssertOnly(PartyStatus.Companion);
        }

        [Test]
        public void Crew_StaysCrew_WhenItCannotBeReleased()
        {
            party.Bind(roster, _ => false);
            roster.TryAddHired(Id);
            Assert.IsFalse(party.TryMakeCompanion(Id));
            AssertOnly(PartyStatus.Crew);
        }

        [Test]
        public void FormerCompanion_LeavingCrew_IsNotInParty()
        {
            party.TryMakeCompanion(Id);
            roster.TryAddHired(Id);
            roster.Remove(Id);
            AssertOnly(PartyStatus.None);
        }

        [Test]
        public void EndCompanion_DoesNotTouchCrew()
        {
            roster.TryAddHired(Id);
            Assert.IsFalse(party.TryEndCompanion(Id));
            AssertOnly(PartyStatus.Crew);
        }

        [Test]
        public void Keywords_SurviveTransition()
        {
            party.TryMakeCompanion(Id);
            store.AddKeyword("k", KeywordScope.Special, Id);
            roster.TryAddHired(Id);
            party.TryMakeCompanion(Id);
            Assert.AreEqual(1, store.KeywordsOf(Id).Count);
        }

        [Test]
        public void JoinNotice_OnlyWhenNewToParty()
        {
            var notices = new Sink();
            var warnings = new List<string>();
            var commands = new PlayerTalkCommands(() => store, () => party, _ => null, _ => "이피네", _ => true, _ => null, () => notices, warnings.Add);
            commands.CompanionJoin(Id);
            roster.TryAddHired(Id);
            commands.CompanionLeave(Id);
            Assert.AreEqual(1, warnings.Count, "상단원에게 동행 끄기는 경고");
            commands.CompanionJoin(Id);
            AssertOnly(PartyStatus.Companion);
            Assert.AreEqual(1, notices.Count);
        }

        private sealed class Sink : IAcquisitionNoticeSink
        {
            public int Count;
            public void Add(string text) => Count++;
        }
    }
}
