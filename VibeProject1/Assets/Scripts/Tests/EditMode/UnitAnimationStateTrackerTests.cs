using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>
    /// 설계 126 §5.3 - 뷰가 Animator에 지시할 상태 판단(설계 124 §5.3·125 §5.2 규칙을 뷰 테스트에서 옮겨 옴).
    /// 반환값 true = 상태가 바뀌어 처음부터 재생해야 함.
    /// </summary>
    public class UnitAnimationStateTrackerTests
    {
        [Test]
        public void StartsIdle()
        {
            Assert.AreEqual(UnitAnimState.Idle, new UnitAnimationStateTracker().Current);
        }

        [Test]
        public void Moving_SwitchesToRun_OnlyOnChange()
        {
            var t = new UnitAnimationStateTracker();
            Assert.IsTrue(t.SetMoving(true));
            Assert.AreEqual(UnitAnimState.Run, t.Current, "전투 이동 = 달리기(설계 154)");
            Assert.IsFalse(t.SetMoving(true), "같은 상태면 다시 재생하지 않는다");
            Assert.IsTrue(t.SetMoving(false));
            Assert.AreEqual(UnitAnimState.Idle, t.Current);
        }

        [Test]
        public void Attack_PlaysThenReturnsToIdle()
        {
            var t = new UnitAnimationStateTracker();
            Assert.IsTrue(t.StartAttack(0.8f));
            Assert.AreEqual(UnitAnimState.Attack, t.Current);
            Assert.IsFalse(t.Tick(0.5f));
            Assert.IsTrue(t.Tick(0.3f), "공격 길이가 지나면 이동 상태로");
            Assert.AreEqual(UnitAnimState.Idle, t.Current);
        }

        [Test]
        public void Attack_RestartsFromBeginning_WhenStartedAgain()
        {
            var t = new UnitAnimationStateTracker();
            t.StartAttack(0.8f);
            t.Tick(0.7f);
            Assert.IsTrue(t.StartAttack(0.8f), "공격 중 새 공격도 처음부터");
            Assert.IsFalse(t.Tick(0.7f));
        }

        [Test]
        public void MovingDuringAttack_KeepsAttack_ThenReturnsToRun()
        {
            var t = new UnitAnimationStateTracker();
            t.StartAttack(0.8f);
            Assert.IsFalse(t.SetMoving(true), "공격 동작이 우선");
            Assert.AreEqual(UnitAnimState.Attack, t.Current);
            Assert.IsTrue(t.Tick(0.8f));
            Assert.AreEqual(UnitAnimState.Run, t.Current);
        }

        [Test]
        public void Cancel_ReturnsToMovementState_AndLateTickStaysThere()
        {
            var t = new UnitAnimationStateTracker();
            t.StartAttack(0.8f);
            Assert.IsTrue(t.CancelAttack());
            Assert.AreEqual(UnitAnimState.Idle, t.Current);
            Assert.IsFalse(t.Tick(1f), "취소 후 공격 그림으로 되돌아가지 않는다");
            Assert.AreEqual(UnitAnimState.Idle, t.Current);
        }

        [Test]
        public void Cancel_WhenNotAttacking_DoesNothing()
        {
            var t = new UnitAnimationStateTracker();
            Assert.IsFalse(t.CancelAttack());
        }

        [Test]
        public void Reset_DuringAttack_StartsIdle()
        {
            var t = new UnitAnimationStateTracker();
            t.SetMoving(true);
            t.StartAttack(0.8f);
            t.Reset();
            Assert.AreEqual(UnitAnimState.Idle, t.Current, "풀 재사용 - 다음 바인딩은 대기부터");
            Assert.IsFalse(t.Tick(1f));
            Assert.IsTrue(t.SetMoving(true), "이동 기억도 초기화");
        }
    }
}
