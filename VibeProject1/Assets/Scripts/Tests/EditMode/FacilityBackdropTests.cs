using System;
using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>시설 안 배경(설계 149 §4.4) - 들어가면 숙소, 나오면 들어가기 직전 배경.</summary>
    public class FacilityBackdropTests
    {
        private sealed class View : IHubBackdrop
        {
            public string BackgroundKey { get; set; }
            public void ShowBackground(string key) => BackgroundKey = key;
        }

        private sealed class Signal : IUIVisibilitySignal
        {
            public bool IsAtRootDepth => true;
            public event Action<bool> RootDepthChanged { add { } remove { } }
            public bool IsModalPopupOpen => false;
            public event Action<bool> ModalPopupOpenChanged { add { } remove { } }
            public bool IsScreenOpen { get; private set; }
            public event Action<bool> ScreenOpenChanged;
            public void Set(bool open) { IsScreenOpen = open; ScreenOpenChanged?.Invoke(open); }
        }

        private View view;
        private Signal signal;
        private FacilityBackdrop backdrop;

        [SetUp]
        public void SetUp()
        {
            view = new View();
            signal = new Signal();
            backdrop = new FacilityBackdrop(view, signal);
        }

        [TestCase(null)]
        [TestCase(HubBackgroundKeys.Village)]
        public void Inn_InsideThenBack(string outside)
        {
            view.BackgroundKey = outside;
            backdrop.Enter(TownFacilityIds.Inn);
            Assert.AreEqual(outside, view.BackgroundKey, "누른 순간에는 바꾸지 않는다");
            signal.Set(true);
            backdrop.ShowInside();
            Assert.AreEqual(HubBackgroundKeys.Inn, view.BackgroundKey);
            signal.Set(false);
            Assert.AreEqual(outside, view.BackgroundKey);
        }

        [Test]
        public void ScriptChangedBackground_StillReturnsToTown()
        {
            view.BackgroundKey = HubBackgroundKeys.Village;
            backdrop.Enter(TownFacilityIds.Inn);
            view.BackgroundKey = HubBackgroundKeys.Inn;        // 흥정 대본
            signal.Set(true);
            backdrop.ShowInside();
            view.BackgroundKey = HubBackgroundKeys.InnNight;   // 밤 대본
            signal.Set(false);
            Assert.AreEqual(HubBackgroundKeys.Village, view.BackgroundKey);
        }

        [Test]
        public void OtherFacility_Unchanged()
        {
            view.BackgroundKey = HubBackgroundKeys.Village;
            backdrop.Enter(TownFacilityIds.Stable);
            signal.Set(true);
            backdrop.ShowInside();
            signal.Set(false);
            Assert.AreEqual(HubBackgroundKeys.Village, view.BackgroundKey);
        }

        [Test]
        public void ScreenNotOpened_KeepsTown()
        {
            view.BackgroundKey = HubBackgroundKeys.Village;
            backdrop.Enter(TownFacilityIds.Inn);
            backdrop.ShowInside();
            Assert.AreEqual(HubBackgroundKeys.Village, view.BackgroundKey);
        }
    }
}
