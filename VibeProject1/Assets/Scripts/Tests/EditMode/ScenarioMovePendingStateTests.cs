using System.Collections.Generic;
using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>시나리오 이동 대기(설계 138 §4.1) - 테이블에 있는 Id만 대기시킨다.</summary>
    public class ScenarioMovePendingStateTests
    {
        private readonly List<string> warnings = new();

        private ScenarioMovePendingState Create() => new(id => id == 1 || id == 2, warnings.Add);

        [Test]
        public void Set_KnownId_RaisesChanged()
        {
            var state = Create();
            var changed = 0;
            state.Changed += () => changed++;
            Assert.IsTrue(state.Set(1));
            Assert.AreEqual(1, state.PendingId);
            Assert.IsTrue(state.HasPending);
            Assert.AreEqual(1, changed);
        }

        [Test]
        public void Set_UnknownId_IsRejected()
        {
            var state = Create();
            var changed = 0;
            state.Changed += () => changed++;
            Assert.IsFalse(state.Set(9));
            Assert.IsFalse(state.HasPending);
            Assert.AreEqual(0, changed);
            Assert.AreEqual(1, warnings.Count);
        }

        [Test]
        public void Set_SameId_NoChanged()
        {
            var state = Create();
            state.Set(1);
            var changed = 0;
            state.Changed += () => changed++;
            Assert.IsTrue(state.Set(1));
            Assert.AreEqual(0, changed);
            state.Set(2);
            Assert.AreEqual(1, changed);
        }

        [Test]
        public void Clear_RaisesChangedOnlyWhenPending()
        {
            var state = Create();
            var changed = 0;
            state.Changed += () => changed++;
            state.Clear();
            Assert.AreEqual(0, changed);
            state.Set(1);
            state.Clear();
            Assert.AreEqual(2, changed);
            Assert.IsNull(state.PendingId);
        }
    }
}
