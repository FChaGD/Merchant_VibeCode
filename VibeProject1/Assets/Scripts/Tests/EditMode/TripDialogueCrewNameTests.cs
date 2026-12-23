using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>대화 대상 목록의 상단원 이름 - 직업명(정비창 표시 이름)이 아니라 캐릭터 이름이어야 한다. 동행자이면서 상단원인 이피네가 "치유사"로 뜨던 버그.</summary>
    public class TripDialogueCrewNameTests
    {
        private sealed class Roster : ICaravanRosterProvider
        {
            public event Action RosterChanged { add { } remove { } }
            public IReadOnlyList<IFormationUnit> GetRoster() => new IFormationUnit[]
            {
                new PlaceholderMercenaryUnit("ifine", "치유사", null, "Healer"),
                new PlaceholderMercenaryUnit("unknown", "전사", null, "Warrior"),
            };
        }

        private static string NameOf(string id) => id == "ifine" ? "이피네" : null;

        [Test]
        public void CrewAndCompanion_IsListedOnce_WithCharacterName()
        {
            var targets = PlayerTalkSelector.Targets(TripDialogueCoordinator.CrewOf(new Roster(), NameOf), new[] { "ifine" }, NameOf);

            Assert.AreEqual(2, targets.Count);
            Assert.AreEqual("ifine", targets[0].Id);
            Assert.AreEqual("이피네", targets[0].Name);
        }

        [Test]
        public void CrewWithoutCharacterName_FallsBackToClassLabel()
        {
            Assert.AreEqual("전사", TripDialogueCoordinator.CrewOf(new Roster(), NameOf)[1].Name);
        }
    }
}
