using NUnit.Framework;
using UnityEngine;

namespace Game.Core.Tests
{
    /// <summary>설계 123 §5.4 - 0.05m/s를 넘으면 이동, 0.15초 연속 정지해야 대기로 돌아간다(매 프레임 깜빡임 방지).</summary>
    public class MovementStateTrackerTests
    {
        [Test]
        public void Reset_StartsIdle()
        {
            var tracker = new MovementStateTracker();
            tracker.Reset(Vector2.zero);

            Assert.IsFalse(tracker.IsMoving);
            Assert.IsFalse(tracker.Update(Vector2.zero, 0.016f));
            Assert.IsFalse(tracker.IsMoving);
        }

        [Test]
        public void Moving_AboveThreshold_SwitchesImmediately()
        {
            var tracker = new MovementStateTracker();
            tracker.Reset(Vector2.zero);

            Assert.IsTrue(tracker.Update(new Vector2(0.01f, 0f), 0.1f)); // 0.1m/s
            Assert.IsTrue(tracker.IsMoving);
        }

        [Test]
        public void Stopping_WaitsForDelayBeforeIdle()
        {
            var tracker = new MovementStateTracker();
            tracker.Reset(Vector2.zero);
            var p = new Vector2(0.01f, 0f);
            tracker.Update(p, 0.1f);

            Assert.IsFalse(tracker.Update(p, 0.1f));
            Assert.IsTrue(tracker.IsMoving);
            Assert.IsTrue(tracker.Update(p, 0.06f)); // 누적 0.16초
            Assert.IsFalse(tracker.IsMoving);
        }

        [Test]
        public void ShortStop_ThenMove_StaysMoving()
        {
            var tracker = new MovementStateTracker();
            tracker.Reset(Vector2.zero);
            tracker.Update(new Vector2(0.01f, 0f), 0.1f);
            tracker.Update(new Vector2(0.01f, 0f), 0.1f);
            tracker.Update(new Vector2(0.02f, 0f), 0.1f);
            tracker.Update(new Vector2(0.02f, 0f), 0.1f);

            Assert.IsTrue(tracker.IsMoving); // 정지 누적이 이동으로 초기화됨
        }

        [Test]
        public void ZeroDeltaTime_DoesNotChangeState()
        {
            var tracker = new MovementStateTracker();
            tracker.Reset(Vector2.zero);

            Assert.IsFalse(tracker.Update(new Vector2(5f, 0f), 0f));
            Assert.IsFalse(tracker.IsMoving);
        }
    }
}
