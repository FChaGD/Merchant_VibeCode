using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>시설 버튼 1회 강조(설계 178 §5).</summary>
    public class FacilityHighlightTests
    {
        private sealed class Highlights : IUnlockHighlightReader
        {
            public bool IsHighlighted(string key) => key == UnlockKeys.Facility(TownFacilityIds.Tavern);
        }

        [Test]
        public void OnlyMarkedFacility_OnlyOnce()
        {
            var history = new EncounterHistory();
            Assert.IsFalse(new FacilityHighlight(new Highlights(), history, history).TryTake(TownFacilityIds.Inn));
            Assert.IsTrue(new FacilityHighlight(new Highlights(), history, history).TryTake(TownFacilityIds.Tavern));
            Assert.IsFalse(new FacilityHighlight(new Highlights(), history, history).TryTake(TownFacilityIds.Tavern), "Hub를 다시 불러와도 한 번뿐이다");
        }
    }
}
