using System.Collections.Generic;
using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>새 게임 시작 처리(설계 141 §4.2).</summary>
    public class NewGameStarterTests
    {
        private sealed class Reset : INewGameReset
        {
            private readonly List<string> log;
            private readonly string name;
            public Reset(List<string> log, string name, int order) { this.log = log; this.name = name; NewGameResetOrder = order; }
            public int NewGameResetOrder { get; }
            public void ResetForNewGame() => log.Add(name);
        }

        private sealed class Unlock : IUnlockControl
        {
            public readonly List<string> Calls;
            public Unlock(List<string> calls = null) => Calls = calls ?? new List<string>();
            public UnlockMode Mode { get; private set; } = UnlockMode.AllUnlocked;
            public void SetMode(UnlockMode mode) { Mode = mode; Calls.Add("mode"); }
            public void ResetToConditions() => Calls.Add("reset");
            public void ForceUnlock(string key) { }
            public void ForceLock(string key) { }
        }

        private sealed class Location : ITripCurrentLocationRepository
        {
            public int CurrentCityId { get; private set; } = 4;
            public event System.Action Changed { add { } remove { } }
            public void SetCurrentCity(int cityId) => CurrentCityId = cityId;
        }

        private sealed class Moves : IScenarioMoveTableReader
        {
            public ScenarioMoveRow Row;
            public bool TryGet(int id, out ScenarioMoveRow row) { row = id == 1 ? Row : null; return row != null; }
        }

        [Test]
        public void Start_ResetsInOrder_SetsLocationUnlockAndOpening()
        {
            var log = new List<string>();
            var unlock = new Unlock(log);
            var location = new Location();
            var state = new NewGameState();
            var warnings = new List<string>();
            var starter = new NewGameStarter(
                () => new INewGameReset[] { new Reset(log, "roster", 10), new Reset(log, "goods", 0) },
                unlock, location, new Moves { Row = new ScenarioMoveRow { Id = 1, FromCityId = 7 } }, state, warnings.Add);

            starter.StartNewGame();

            CollectionAssert.AreEqual(new[] { "goods", "roster", "mode", "reset" }, log, "작은 순서 먼저(무역품 → 로스터), 해금 판정은 이력이 지워진 뒤");
            Assert.AreEqual(UnlockMode.Conditional, unlock.Mode);
            Assert.AreEqual(7, location.CurrentCityId);
            Assert.IsTrue(state.OpeningPending);
            Assert.IsEmpty(warnings);
        }

        [Test]
        public void Start_NoScenarioMove_WarnsAndKeepsLocation()
        {
            var location = new Location();
            var warnings = new List<string>();
            var starter = new NewGameStarter(() => new INewGameReset[0], new Unlock(), location, new Moves(), new NewGameState(), warnings.Add);

            starter.StartNewGame();

            Assert.AreEqual(4, location.CurrentCityId);
            Assert.AreEqual(1, warnings.Count);
        }

        [Test]
        public void State_ClearOpening()
        {
            var state = new NewGameState();
            state.MarkOpeningPending();
            state.ClearOpening();
            Assert.IsFalse(state.OpeningPending);
        }
    }
}
