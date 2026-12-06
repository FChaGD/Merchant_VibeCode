using NUnit.Framework;

namespace Game.Core.Tests
{
    public class SceneTransitionActivityStateTests
    {
        [Test]
        public void InitialLoad_ActiveUntilFadeEnds()
        {
            var state = new SceneTransitionActivityState();
            Assert.IsFalse(state.IsActive);

            state.Cover();
            state.LoadStarted("Hub");
            Assert.IsTrue(state.IsActive);

            state.LoadCompleted("Hub");
            state.StartFade();
            Assert.IsTrue(state.IsActive);
            Assert.IsFalse(state.IsCovering);

            state.EndFade();
            Assert.IsFalse(state.IsActive);
        }

        [Test]
        public void InstantTransition_ActiveFromLoadStartToReveal()
        {
            var state = new SceneTransitionActivityState();

            state.LoadStarted("Hub");
            Assert.IsTrue(state.IsActive);

            state.LoadCompleted("Hub");
            Assert.IsFalse(state.IsActive);
        }

        [Test]
        public void LoadStartedDuringFade_StaysActiveAfterFadeEnds()
        {
            var state = new SceneTransitionActivityState();
            state.Cover();
            state.LoadStarted("Opening");
            state.LoadCompleted("Opening");
            state.StartFade();

            state.LoadStarted("Hub");
            state.EndFade();
            Assert.IsTrue(state.IsActive, "Hub 로드 중에 풀리면 안 된다");

            state.LoadCompleted("Hub");
            Assert.IsFalse(state.IsActive);
        }

        [Test]
        public void CancelledRevealOfPreviousLoad_DoesNotStickActive()
        {
            // Opening의 드러남이 Hub 로드 시작으로 취소돼 오지 않는다 - 개수로 세면 1이 남던 경우.
            var state = new SceneTransitionActivityState();
            state.Cover();
            state.LoadStarted("Opening");
            state.LoadStarted("Hub");

            state.LoadCompleted("Hub");
            state.StartFade();
            state.EndFade();
            Assert.IsFalse(state.IsActive);
        }

        [Test]
        public void LateRevealOfPreviousLoad_IsIgnored()
        {
            var state = new SceneTransitionActivityState();
            state.LoadStarted("Opening");
            state.LoadStarted("Hub");

            state.LoadCompleted("Opening");
            Assert.IsTrue(state.IsActive, "이전 로드의 드러남으로 새 로드를 끝내면 안 된다");

            state.LoadCompleted("Hub");
            Assert.IsFalse(state.IsActive);
        }
    }
}
