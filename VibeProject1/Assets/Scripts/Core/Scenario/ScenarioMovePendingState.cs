using System;

namespace Game.Core
{
    /// <summary>시나리오 이동 대기의 순수 상태(설계 138 §4.1). 존재 판정을 함수로 받아 테이블 자산 없이 시험한다. 값이 실제로 바뀔 때만 Changed.</summary>
    public sealed class ScenarioMovePendingState : IScenarioMovePending
    {
        private readonly Func<int, bool> exists;
        private readonly Action<string> warn;

        public ScenarioMovePendingState(Func<int, bool> exists, Action<string> warn)
        {
            this.exists = exists;
            this.warn = warn;
        }

        public int? PendingId { get; private set; }
        public bool HasPending => PendingId != null;
        public event Action Changed;

        public bool Set(int id)
        {
            if (!exists(id))
            {
                warn($"<<{ScenarioMoveCommands.Name} {id}>>: 시나리오 이동 테이블에 없는 Id - 대기시키지 않는다.");
                return false;
            }
            if (PendingId == id) return true;
            PendingId = id;
            Changed?.Invoke();
            return true;
        }

        public void Clear()
        {
            if (PendingId == null) return;
            PendingId = null;
            Changed?.Invoke();
        }
    }
}
