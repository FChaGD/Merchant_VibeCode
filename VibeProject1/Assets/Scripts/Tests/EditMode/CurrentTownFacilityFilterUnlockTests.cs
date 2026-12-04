using System;
using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>시설 필터의 해금 결합(설계 137 §4.3) - 제공 = 마을 규모 제공 AND 해금. 해금 판정이 없으면 기존 결과 그대로.</summary>
    public class CurrentTownFacilityFilterUnlockTests
    {
        private sealed class AllAvailable : ITownFacilityAvailabilityReader
        {
            public bool IsFacilityAvailable(int cityId, string facilityId) => true;
        }

        private sealed class Location : ITripCurrentLocationReader
        {
            public int CurrentCityId => 1;
            public event Action Changed;
            public int Subscribers => Changed?.GetInvocationList().Length ?? 0;
        }

        private UnlockHideConditionTests.FakeUnlocks unlocks;
        private Location location;
        private CurrentTownFacilityFilter filter;

        [SetUp]
        public void SetUp()
        {
            unlocks = new UnlockHideConditionTests.FakeUnlocks();
            location = new Location();
            filter = new CurrentTownFacilityFilter(new AllAvailable(), location, unlocks);
        }

        [Test]
        public void LockedFacility_NotAvailable()
        {
            Assert.That(filter.IsFacilityAvailable(TownFacilityIds.Inn), Is.False);
            unlocks.Unlock(UnlockKeys.Facility(TownFacilityIds.Inn));
            Assert.That(filter.IsFacilityAvailable(TownFacilityIds.Inn), Is.True);
        }

        [Test]
        public void CategoryAvailable_OnlyIfUnlockedFacilityInIt()
        {
            var category = TownFacilityCatalog.CategoryIds[0];
            Assert.That(filter.IsCategoryAvailable(category), Is.False);
            unlocks.Unlock(UnlockKeys.Facility(TownFacilityCatalog.GetFacilityIds(category)[0]));
            Assert.That(filter.IsCategoryAvailable(category), Is.True);
        }

        [Test]
        public void NullUnlockReader_KeepsExisting()
        {
            var plain = new CurrentTownFacilityFilter(new AllAvailable(), location);
            Assert.That(plain.IsFacilityAvailable(TownFacilityIds.Inn), Is.True);
        }

        [Test]
        public void LockApplies_EvenWithoutScaleData()
        {
            var noScale = new CurrentTownFacilityFilter(null, null, unlocks);
            Assert.That(noScale.IsFacilityAvailable(TownFacilityIds.Inn), Is.False);
        }

        [Test]
        public void ChangedRaisedOnUnlockChanged()
        {
            var raised = 0;
            filter.Changed += () => raised++;
            unlocks.Unlock(UnlockKeys.Facility(TownFacilityIds.Inn));
            Assert.That(raised, Is.EqualTo(1));
        }

        [Test]
        public void SameHandlerAddRemove_NoDuplicate()
        {
            Action handler = () => { };
            filter.Changed += handler;
            filter.Changed -= handler;
            filter.Changed += handler;
            Assert.That(unlocks.Subscribers, Is.EqualTo(1));
            Assert.That(location.Subscribers, Is.EqualTo(1));
        }
    }
}
