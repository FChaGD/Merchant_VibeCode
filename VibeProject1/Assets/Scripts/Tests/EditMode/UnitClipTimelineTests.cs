using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>설계 126 §5.2 - 카툰 타이밍(원본 프레임:시간 목록)을 AnimationClip 키 배열로 바꾸는 규칙.</summary>
    public class UnitClipTimelineTests
    {
        private static List<(int frame, float seconds)> Seq(params (int, float)[] items) => new(items);

        [Test]
        public void Build_PlacesKeysAtCumulativeTimes_AndRepeatsLastKeyAtEnd()
        {
            var t = UnitClipTimeline.Build(Seq((3, 0.083f), (5, 0.083f), (12, 0.25f)), 0, 60f);

            Assert.AreEqual(4, t.Keys.Count, "마지막 프레임이 자기 시간만큼 보이도록 끝 키를 한 번 더 둔다");
            Assert.AreEqual(3, t.Keys[0].SourceFrame); Assert.AreEqual(0f, t.Keys[0].Time, 1e-5f);
            Assert.AreEqual(5, t.Keys[1].SourceFrame); Assert.AreEqual(0.083f, t.Keys[1].Time, 1e-5f);
            Assert.AreEqual(12, t.Keys[2].SourceFrame); Assert.AreEqual(0.166f, t.Keys[2].Time, 1e-5f);
            Assert.AreEqual(12, t.Keys[3].SourceFrame); Assert.AreEqual(0.416f - 1f / 60f, t.Keys[3].Time, 1e-5f, "Unity가 마지막 스프라이트 키를 한 프레임 더 잡으므로 1프레임 앞에 둔다");
            Assert.AreEqual(0.416f, t.Length, 1e-5f);
            Assert.AreEqual(-1f, t.HitTime);
        }

        [Test]
        public void Build_HitTime_IsStartOfHitFrame()
        {
            var t = UnitClipTimeline.Build(Seq((3, 0.083f), (5, 0.083f), (12, 0.25f)), 5, 60f);
            Assert.AreEqual(0.083f, t.HitTime, 1e-5f);
        }

        [Test]
        public void Build_RepeatedFrame_HitUsesFirstOccurrence()
        {
            var t = UnitClipTimeline.Build(Seq((1, 0.2f), (6, 0.06f), (1, 0.3f)), 1, 60f);
            Assert.AreEqual(0f, t.HitTime, 1e-5f);
            Assert.AreEqual(0.56f, t.Length, 1e-5f);
        }

        [Test]
        public void Build_HitFrameNotInTiming_Throws()
        {
            Assert.Throws<ArgumentException>(() => UnitClipTimeline.Build(Seq((3, 0.083f), (5, 0.083f)), 7, 60f));
        }

        [Test]
        public void Build_LastFrameShorterThanOneFrame_NoEndKey()
        {
            var t = UnitClipTimeline.Build(Seq((1, 0.1f), (2, 0.01f)), 0, 60f);
            Assert.AreEqual(2, t.Keys.Count);
            Assert.AreEqual(0.11f, t.Length, 1e-5f);
        }

        [Test]
        public void Build_EmptyTiming_Throws()
        {
            Assert.Throws<ArgumentException>(() => UnitClipTimeline.Build(Seq(), 0, 60f));
        }
    }
}
