using NUnit.Framework;
using UnityEngine;

namespace Game.Core.Tests
{
    /// <summary>설계 123 §5.4 - 프레임마다 길이가 다른 카툰 타이밍을 그대로 재현하고, 큰 delta에서도 인덱스가 범위를 벗어나지 않아야 한다.</summary>
    public class SpriteClipPlayerTests
    {
        private static UnitSpriteClip Clip(bool loop) =>
            new UnitSpriteClip("Test", new Sprite[3], new[] { 0.06f, 0.06f, 0.30f }, loop);

        [Test]
        public void Advance_FollowsPerFrameDurations()
        {
            var player = new SpriteClipPlayer();
            player.Play(Clip(loop: true));

            player.Advance(0.05f);
            Assert.AreEqual(0, player.FrameIndex);
            player.Advance(0.02f); // 0.07
            Assert.AreEqual(1, player.FrameIndex);
            player.Advance(0.06f); // 0.13
            Assert.AreEqual(2, player.FrameIndex);
        }

        [Test]
        public void Advance_Loop_WrapsToFirstFrame()
        {
            var player = new SpriteClipPlayer();
            player.Play(Clip(loop: true));

            player.Advance(0.42f + 0.01f);
            Assert.AreEqual(0, player.FrameIndex);
        }

        [Test]
        public void Advance_Once_HoldsLastFrame()
        {
            var player = new SpriteClipPlayer();
            player.Play(Clip(loop: false));

            player.Advance(5f);
            Assert.AreEqual(2, player.FrameIndex);
        }

        [Test]
        public void Advance_LargeDelta_Loop_StaysInRange()
        {
            var player = new SpriteClipPlayer();
            player.Play(Clip(loop: true));

            player.Advance(0.42f * 3.5f); // 0.21초 지점 → 3번째 프레임(0.12~0.42)
            Assert.AreEqual(2, player.FrameIndex);
        }

        [Test]
        public void Play_SameClipAgain_RestartsFromFirstFrame()
        {
            var player = new SpriteClipPlayer();
            var clip = Clip(loop: true);
            player.Play(clip);
            player.Advance(0.2f);

            player.Play(clip);
            Assert.AreEqual(0, player.FrameIndex);
        }

        [Test]
        public void Advance_WithoutClip_ReturnsNull()
        {
            Assert.IsNull(new SpriteClipPlayer().Advance(0.1f));
        }

        // 설계 124 §5.2 - 타격 프레임 전까지 시간 = 이벤트 프레임 앞 프레임들의 표시 시간 합.
        [Test]
        public void SecondsUntilFirstEvent_SumsFramesBeforeEvent()
        {
            var clip = new UnitSpriteClip("Attack", new Sprite[4], new[] { 0.083f, 0.25f, 0.083f, 0.167f }, false, new[] { 2 });
            Assert.AreEqual(0.333f, clip.SecondsUntilFirstEvent, 0.0001f);
        }

        [Test]
        public void SecondsUntilFirstEvent_NoEvent_IsZero()
        {
            Assert.AreEqual(0f, Clip(loop: false).SecondsUntilFirstEvent);
        }

        // 설계 124 §5.3 - 한 번 재생 클립이 끝나면 화면이 대기·걷기로 돌아간다.
        [Test]
        public void IsFinished_Once_AfterTotal()
        {
            var player = new SpriteClipPlayer();
            player.Play(Clip(loop: false));

            player.Advance(0.41f);
            Assert.IsFalse(player.IsFinished);
            player.Advance(0.02f);
            Assert.IsTrue(player.IsFinished);
        }

        [Test]
        public void IsFinished_Loop_Never()
        {
            var player = new SpriteClipPlayer();
            player.Play(Clip(loop: true));

            player.Advance(5f);
            Assert.IsFalse(player.IsFinished);
        }
    }
}
