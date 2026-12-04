using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>'이동' 출발(설계 138 §4.2·§4.3) - 현재 위치·도착지·여정 확정 → 대기 지움 → 전환, 그리고 창의 도착지 선택 규칙.</summary>
    public class ScenarioMoveDepartureTests
    {
        private readonly List<string> log = new();

        [SetUp]
        public void ClearLog() => log.Clear(); // NUnit은 픽스처 인스턴스 하나를 모든 테스트가 공유한다

        private sealed class Location : ITripCurrentLocationRepository
        {
            private readonly List<string> log;
            public Location(List<string> log) => this.log = log;
            public int CurrentCityId { get; private set; } = 7;
            public event Action Changed { add { } remove { } }
            public void SetCurrentCity(int cityId) { CurrentCityId = cityId; log.Add($"location {cityId}"); }
        }

        private sealed class Destination : ITripDestinationAssigner
        {
            private readonly List<string> log;
            public Destination(List<string> log) => this.log = log;
            public int? DestinationCityId { get; private set; } = 5;
            public bool IsAssigned => DestinationCityId != null;
            public event Action Changed { add { } remove { } }
            public void HandleCityClicked(int cityId, ITripRouteReader routeReader) { if (routeReader.IsReachable(1, cityId)) DestinationCityId = cityId; log.Add($"destination {DestinationCityId}"); }
            public void HandleCityDeleted(int cityId) { }
            public void Reset() { DestinationCityId = null; log.Add("destination reset"); }
        }

        private sealed class Routes : ITripRouteReader
        {
            public bool IsReachable(int fromCityId, int toCityId) => true;
        }

        private sealed class Departure : IScenarioTripDeparture
        {
            private readonly List<string> log;
            public bool Result = true;
            public Departure(List<string> log) => this.log = log;
            public bool TryDepartScenario(int fromCityId, int toCityId, float? durationSeconds, bool allowRandomEncounters)
            {
                log.Add($"depart {fromCityId}->{toCityId} {(durationSeconds?.ToString() ?? "null")} {allowRandomEncounters}");
                return Result;
            }
        }

        private sealed class Pending : IScenarioMovePending
        {
            private readonly List<string> log;
            public Pending(List<string> log) => this.log = log;
            public int? PendingId { get; private set; } = 1;
            public bool HasPending => PendingId != null;
            public event Action Changed { add { } remove { } }
            public bool Set(int id) { PendingId = id; return true; }
            public void Clear() { PendingId = null; log.Add("pending clear"); }
        }

        private ScenarioMoveDeparture Create(Departure departure = null)
            => new(new Location(log), new Destination(log), new Routes(), departure ?? new Departure(log), new Pending(log), () => log.Add("transition"), _ => log.Add("warn"));

        private static ScenarioMoveRow Row(float duration = 120f) => new() { Id = 1, FromCityId = 1, ToCityId = 3, DurationSeconds = duration, AllowRandomEncounters = false };

        [Test]
        public void Depart_SetsLocationDestinationAndItineraryInOrder()
        {
            Create().Depart(Row());
            CollectionAssert.AreEqual(new[] { "location 1", "destination reset", "destination 3", "depart 1->3 120 False", "pending clear", "transition" }, log);
        }

        [Test]
        public void Depart_PassesNullDurationWhenBlank()
        {
            Create().Depart(Row(0f));
            CollectionAssert.Contains(log, "depart 1->3 null False");
        }

        [Test]
        public void Depart_ClearsPendingThenTransitions()
        {
            Create().Depart(Row());
            Assert.Less(log.IndexOf("pending clear"), log.IndexOf("transition"));
        }

        [Test]
        public void Depart_PlanFailure_StillTransitions()
        {
            Create(new Departure(log) { Result = false }).Depart(Row());
            CollectionAssert.Contains(log, "warn");
            Assert.AreEqual("transition", log[^1]);
        }

        [Test]
        public void SelectDestination_Twice_KeepsSelected()
        {
            var selection = new ScenarioMoveSelection();
            selection.Click(isDestination: true);
            selection.Click(isDestination: true);
            Assert.IsTrue(selection.DestinationSelected);
        }

        [Test]
        public void ClickOrigin_DoesNothing()
        {
            var selection = new ScenarioMoveSelection();
            var changed = 0;
            selection.Changed += () => changed++;
            selection.Click(isDestination: false);
            Assert.IsFalse(selection.DestinationSelected);
            Assert.AreEqual(0, changed);
            selection.Click(isDestination: true);
            selection.Click(isDestination: true);
            Assert.AreEqual(1, changed);
            selection.Reset();
            Assert.IsFalse(selection.DestinationSelected);
        }
    }
}
