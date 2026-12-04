using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>해금 상태(설계 137 §6.2·§6.3) - 일방향 해금, 조건 모드 진입 시 초기화, 디버그 강제 잠금 유지.</summary>
    public class UnlockStateTests
    {
        [Test]
        public void AllUnlocked_IsUnlocked_AnyKeyTrue()
        {
            var state = new UnlockState();
            Assert.That(state.Mode, Is.EqualTo(UnlockMode.AllUnlocked));
            Assert.That(state.IsUnlocked("Anything"), Is.True);
        }

        [Test]
        public void Conditional_StartsEmpty()
        {
            var state = new UnlockState();
            state.SetMode(UnlockMode.Conditional);
            Assert.That(state.IsUnlocked(UnlockKeys.Departure), Is.False);
            Assert.That(state.UnlockedKeys, Is.Empty);
        }

        [Test]
        public void TryUnlock_IsOneWay()
        {
            var state = new UnlockState();
            state.SetMode(UnlockMode.Conditional);
            Assert.That(state.TryUnlock(UnlockKeys.Departure), Is.True);
            Assert.That(state.TryUnlock(UnlockKeys.Departure), Is.False);
            Assert.That(state.IsUnlocked(UnlockKeys.Departure), Is.True);
        }

        [Test]
        public void SetConditional_ClearsPrevious()
        {
            var state = new UnlockState();
            state.SetMode(UnlockMode.Conditional);
            state.TryUnlock(UnlockKeys.Departure);
            state.SetMode(UnlockMode.AllUnlocked);
            state.SetMode(UnlockMode.Conditional);
            Assert.That(state.IsUnlocked(UnlockKeys.Departure), Is.False);
        }

        [Test]
        public void ForceLock_BlocksTryUnlockUntilClear()
        {
            var state = new UnlockState();
            state.SetMode(UnlockMode.Conditional);
            state.TryUnlock(UnlockKeys.Date);
            state.ForceLock(UnlockKeys.Date);
            Assert.That(state.IsUnlocked(UnlockKeys.Date), Is.False);
            Assert.That(state.TryUnlock(UnlockKeys.Date), Is.False);
            state.ClearForConditions();
            Assert.That(state.TryUnlock(UnlockKeys.Date), Is.True);
        }

        [Test]
        public void ForceUnlock_Unlocks()
        {
            var state = new UnlockState();
            state.SetMode(UnlockMode.Conditional);
            state.ForceLock(UnlockKeys.Date);
            state.ForceUnlock(UnlockKeys.Date);
            Assert.That(state.IsUnlocked(UnlockKeys.Date), Is.True);
        }
    }
}
