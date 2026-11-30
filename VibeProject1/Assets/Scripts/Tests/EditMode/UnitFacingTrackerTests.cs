using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>설계 129 §5.1 - 바라보는 방향: 반대쪽 가로 누적 0.1m 이상일 때만 전환, 같은 쪽 이동은 누적 리셋, 공격은 즉시.</summary>
    public class UnitFacingTrackerTests
    {
        [Test]
        public void StartsRight()
        {
            Assert.AreEqual(UnitFacingSide.Right, new UnitFacingTracker().Side);
        }

        [Test]
        public void SmallOppositeMove_Keeps()
        {
            var tracker = new UnitFacingTracker();
            Assert.IsFalse(tracker.Move(-0.09f));
            Assert.AreEqual(UnitFacingSide.Right, tracker.Side);
        }

        [Test]
        public void AccumulatedOppositeMove_Switches()
        {
            var tracker = new UnitFacingTracker();
            Assert.IsFalse(tracker.Move(-0.05f));
            Assert.IsTrue(tracker.Move(-0.05f));
            Assert.AreEqual(UnitFacingSide.Left, tracker.Side);
        }

        [Test]
        public void SameSideMove_ResetsAccumulation()
        {
            var tracker = new UnitFacingTracker();
            tracker.Move(-0.06f);
            tracker.Move(0.01f);
            Assert.IsFalse(tracker.Move(-0.06f), "같은 쪽 이동으로 누적이 0이 돼 0.06만 쌓인다");
            Assert.AreEqual(UnitFacingSide.Right, tracker.Side);
        }

        [Test]
        public void ZeroMove_Keeps()
        {
            var tracker = new UnitFacingTracker();
            tracker.Move(-0.2f);
            Assert.IsFalse(tracker.Move(0f), "세로 이동(가로 0)은 직전 방향 유지");
            Assert.AreEqual(UnitFacingSide.Left, tracker.Side);
        }

        [Test]
        public void Face_SetsImmediately_AndResetsAccumulation()
        {
            var tracker = new UnitFacingTracker();
            tracker.Move(-0.08f);
            Assert.IsFalse(tracker.Face(UnitFacingSide.Right), "이미 오른쪽 - 바뀌지 않음");
            Assert.IsFalse(tracker.Move(-0.05f), "Face가 누적을 지웠다");
            Assert.IsTrue(tracker.Face(UnitFacingSide.Left));
            Assert.AreEqual(UnitFacingSide.Left, tracker.Side);
        }

        [Test]
        public void Reset_RestoresSide()
        {
            var tracker = new UnitFacingTracker();
            tracker.Move(-0.5f);
            tracker.Reset();
            Assert.AreEqual(UnitFacingSide.Right, tracker.Side);
        }
    }
}
