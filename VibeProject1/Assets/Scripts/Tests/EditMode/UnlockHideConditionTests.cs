using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>해금 숨김 조건(설계 137 §6.5) - 잠김이면 숨김. 조건의 구독은 구독자가 있을 때만 해금 판정에 건다(씬 재로드 시 누적 방지).</summary>
    public class UnlockHideConditionTests
    {
        internal sealed class FakeUnlocks : IUnlockReader
        {
            public readonly HashSet<string> Open = new();
            public bool IsUnlocked(string key) => Open.Contains(key);
            public event Action Changed;
            public event Action<string> Unlocked { add { } remove { } }
            public int Subscribers => Changed?.GetInvocationList().Length ?? 0;
            public void Unlock(string key) { Open.Add(key); Changed?.Invoke(); }
        }

        [Test]
        public void Locked_TrueWhenLocked_FalseAfterUnlock()
        {
            var unlocks = new FakeUnlocks();
            var condition = UIHideConditions.Locked(unlocks, UnlockKeys.Date);
            Assert.That(condition.IsActive, Is.True);
            unlocks.Unlock(UnlockKeys.Date);
            Assert.That(condition.IsActive, Is.False);
        }

        [Test]
        public void Locked_ChangedRelaysReaderChanged()
        {
            var unlocks = new FakeUnlocks();
            var condition = UIHideConditions.Locked(unlocks, UnlockKeys.Date);
            var raised = 0;
            condition.Changed += () => raised++;
            unlocks.Unlock(UnlockKeys.Date);
            Assert.That(raised, Is.EqualTo(1));
        }

        [Test]
        public void Locked_UnsubscribeRemovesReaderHandler()
        {
            var unlocks = new FakeUnlocks();
            var condition = UIHideConditions.Locked(unlocks, UnlockKeys.Date);
            Action handler = () => { };
            condition.Changed += handler;
            Assert.That(unlocks.Subscribers, Is.EqualTo(1));
            condition.Changed -= handler;
            Assert.That(unlocks.Subscribers, Is.EqualTo(0));
        }

        [Test]
        public void AllLocked_FalseIfAnyUnlocked()
        {
            var unlocks = new FakeUnlocks();
            var condition = UIHideConditions.AllLocked(unlocks, UnlockKeys.KeysOfPanel(UnlockKeys.PanelCurrency));
            Assert.That(condition.IsActive, Is.True);
            unlocks.Unlock(UnlockKeys.CurrencyWagonCount);
            Assert.That(condition.IsActive, Is.False);
        }

        // 시나리오 이동(설계 138 §4.4) - 출발 버튼은 "대기 없음 AND Departure 잠김"일 때만 숨는다.
        private sealed class FakePending : IScenarioMovePending
        {
            public int? PendingId { get; private set; }
            public bool HasPending => PendingId != null;
            public event Action Changed;
            public bool Set(int id) { PendingId = id; Changed?.Invoke(); return true; }
            public void Clear() { PendingId = null; Changed?.Invoke(); }
        }

        [Test]
        public void All_TrueOnlyWhenEveryConditionTrue()
        {
            var a = new UIHideToggle();
            var b = new UIHideToggle();
            var all = UIHideConditions.All(a, b);
            Assert.That(all.IsActive, Is.False);
            a.Set(true);
            Assert.That(all.IsActive, Is.False);
            b.Set(true);
            Assert.That(all.IsActive, Is.True);
        }

        [Test]
        public void All_RelaysChanged()
        {
            var a = new UIHideToggle();
            var b = new UIHideToggle();
            var all = UIHideConditions.All(a, b);
            var raised = 0;
            Action handler = () => raised++;
            all.Changed += handler;
            a.Set(true);
            b.Set(true);
            Assert.That(raised, Is.EqualTo(2));
            all.Changed -= handler;
            a.Set(false);
            Assert.That(raised, Is.EqualTo(2));
        }

        [Test]
        public void DepartureHidden_OnlyWhenNoPendingAndLocked()
        {
            var unlocks = new FakeUnlocks();
            var pending = new FakePending();
            var condition = UIHideConditions.All(UIHideConditions.Locked(unlocks, UnlockKeys.Departure), UIHideConditions.NoScenarioMovePending(pending));
            Assert.That(condition.IsActive, Is.True, "대기 없음 + 잠김");
            pending.Set(1);
            Assert.That(condition.IsActive, Is.False, "대기 있음 + 잠김");
            unlocks.Unlock(UnlockKeys.Departure);
            Assert.That(condition.IsActive, Is.False, "대기 있음 + 해금");
            pending.Clear();
            Assert.That(condition.IsActive, Is.False, "대기 없음 + 해금");
        }
    }
}
