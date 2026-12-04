using System;

namespace Game.Core
{
    /// <summary>
    /// 대기 중인 시나리오 이동(설계 138 §4.1). 대본 명령 `scenario_move &lt;Id&gt;`가 설정하고 '이동' 출발 때 지운다. Hub 출발 버튼('이동'/'상행')과
    /// 숨김 조건이 읽는다.
    /// </summary>
    public interface IScenarioMovePending
    {
        int? PendingId { get; }
        bool HasPending { get; }
        /// <summary>테이블에 없는 Id면 false(경고) - 대본 오타로 버튼만 '이동'이 되고 창이 비는 일을 막는다.</summary>
        bool Set(int id);
        void Clear();
        event Action Changed;
    }

    /// <summary>시나리오 이동 테이블 조회(설계 138 §3).</summary>
    public interface IScenarioMoveTableReader
    {
        bool TryGet(int id, out ScenarioMoveRow row);
    }

    /// <summary>대본 명령 이름(설계 138 §4.1).</summary>
    public static class ScenarioMoveCommands
    {
        public const string Name = "scenario_move";
    }
}
