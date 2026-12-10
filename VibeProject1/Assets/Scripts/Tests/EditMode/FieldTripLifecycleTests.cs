using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.Core.Tests
{
    /// <summary>
    /// Field 상행 시작·종료·최종 도착 처리(Docs/Refactor/2026-10-26_씬전용.md C-1, SS-1) - 이동 화면 조율자에서 떼어 낸 도메인 흐름.
    /// 의존성은 전부 선택적이다(없으면 그 처리만 건너뛴다).
    /// </summary>
    public class FieldTripLifecycleTests
    {
        private sealed class Milestones : ITripMilestoneSink
        {
            public readonly List<TripMilestone> Raised = new();
            public void Raise(TripMilestone milestone) => Raised.Add(milestone);
        }

        private sealed class Destination : ITripDestinationAssigner
        {
            public int? DestinationCityId { get; set; }
            public bool IsAssigned => DestinationCityId.HasValue;
#pragma warning disable CS0067
            public event Action Changed;
#pragma warning restore CS0067
            public void HandleCityClicked(int cityId, ITripRouteReader routeReader) { }
            public void HandleCityDeleted(int cityId) { }
            public void Reset() => DestinationCityId = null;
        }

        private GameObject host;
        private InMemoryTripCurrentLocationRepository location;
        private InMemoryFieldFormationActivityRepository activities;

        [SetUp]
        public void SetUp()
        {
            host = new GameObject("Repos");
            location = host.AddComponent<InMemoryTripCurrentLocationRepository>();
            activities = host.AddComponent<InMemoryFieldFormationActivityRepository>();
        }

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(host);

        [Test]
        public void BeginTrip_RaisesStarted()
        {
            var milestones = new Milestones();
            new FieldTripLifecycle(milestones, null, null, null, null).BeginTrip();
            CollectionAssert.AreEqual(new[] { TripMilestone.TripStarted }, milestones.Raised);
        }

        [Test]
        public void FinishTrip_RaisesEnded_WithOrWithoutProcessor()
        {
            // 도착 시 회복은 종료 신호를 받은 회복 매니저가 한다(설계 147 §5) - 신호는 처리기 유무와 무관하게 나가야 한다.
            var milestones = new Milestones();
            new FieldTripLifecycle(milestones, new TripEndProcessor(null, null, null, null, null), null, null, null).FinishTrip();
            new FieldTripLifecycle(milestones, null, null, null, null).FinishTrip();
            CollectionAssert.AreEqual(new[] { TripMilestone.TripEnded, TripMilestone.TripEnded }, milestones.Raised);
        }

        [Test]
        public void CompleteArrival_SetsCurrentCity_AndResetsDestination()
        {
            var destination = new Destination { DestinationCityId = 7 };
            var milestones = new Milestones();
            new FieldTripLifecycle(milestones, null, activities, location, destination).CompleteArrival();
            Assert.AreEqual(7, location.CurrentCityId);
            Assert.IsNull(destination.DestinationCityId);
            CollectionAssert.AreEqual(new[] { TripMilestone.TripEnded }, milestones.Raised);
        }

        private sealed class Arrival : ITripArrivalSink
        {
            public readonly List<int> Cities = new();
            public Func<int> ReadLocation;
            public int LocationAtNotify = -1;
            public void NotifyFinalArrival(int cityId)
            {
                Cities.Add(cityId);
                LocationAtNotify = ReadLocation();
            }
        }

        [Test]
        public void CompleteArrival_NotifiesAfterLocation()
        {
            var arrival = new Arrival { ReadLocation = () => location.CurrentCityId };
            new FieldTripLifecycle(null, null, activities, location, new Destination { DestinationCityId = 9 }, arrival).CompleteArrival();
            CollectionAssert.AreEqual(new[] { 9 }, arrival.Cities);
            Assert.AreEqual(9, arrival.LocationAtNotify, "위치 갱신 뒤에 알린다");

            var none = new Arrival { ReadLocation = () => location.CurrentCityId };
            new FieldTripLifecycle(null, null, activities, location, new Destination(), none).CompleteArrival();
            Assert.IsEmpty(none.Cities, "목적지가 없으면 알리지 않는다");
        }

        [Test]
        public void CompleteArrival_NoDestination_KeepsLocation()
        {
            location.SetCurrentCity(3);
            new FieldTripLifecycle(null, null, activities, location, new Destination()).CompleteArrival();
            Assert.AreEqual(3, location.CurrentCityId);
        }

        [Test]
        public void AllNull_DoesNotThrow()
        {
            var lifecycle = new FieldTripLifecycle(null, null, null, null, null);
            Assert.DoesNotThrow(() =>
            {
                lifecycle.BeginTrip();
                lifecycle.FinishTrip();
                lifecycle.CompleteArrival();
            });
        }
    }
}
