using System;
using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>휴식 결과 확인 뒤의 갈림길(설계 178 §3).</summary>
    public class RestConfirmationTests
    {
        private sealed class Events : ITownEventRunner
        {
            public bool HasEvent;
            public int Requests;
            public IUIHideCondition RunningCondition => null;
            public bool TryRunFacility(string facilityId, Action onDone) => false;
            public bool TryRunAfterRest(Action onCovered)
            {
                Requests++;
                if (HasEvent) onCovered();
                return HasEvent;
            }
        }

        private sealed class Root : IRootNavigator
        {
            public int Closed;
            public void CloseToRoot() => Closed++;
        }

        [TestCase(1, true, true, 1)]
        [TestCase(3, true, true, 1)]
        [TestCase(1, false, false, 1)]
        [TestCase(0, true, false, 0)]
        public void EventOnlyAfterSettledDay(int settledDays, bool hasEvent, bool taken, int requests)
        {
            var events = new Events { HasEvent = hasEvent };
            var root = new Root();
            Assert.AreEqual(taken, RestConfirmation.TryRunEvent(settledDays, events, root));
            Assert.AreEqual(requests, events.Requests);
            Assert.AreEqual(taken ? 1 : 0, root.Closed, "맡지 않으면 화면을 닫지 않는다 - 숙소로 돌아간다");
        }

        [Test]
        public void MissingDependency_ReturnsToInn()
        {
            var events = new Events { HasEvent = true };
            Assert.IsFalse(RestConfirmation.TryRunEvent(1, null, new Root()));
            Assert.IsFalse(RestConfirmation.TryRunEvent(1, events, null));
            Assert.AreEqual(0, events.Requests, "닫을 방법이 없으면 이벤트를 시작하지 않는다");
        }
    }
}
