namespace Game.Core
{
    /// <summary>
    /// 걷기·달리기 중 한쪽 그림만 있는 종류의 대체(설계 154). 전투는 달리기, 정비창 이동 아이콘은 걷기를 요청하는데
    /// 새 유닛이 한쪽만 내보냈을 때 그림 없는 상태(빈 자리표시 클립)를 재생하지 않게 다른 이동 그림으로 바꾼다. 두 뷰가 같은 규칙을 쓴다.
    /// </summary>
    public static class UnitMovementClipRule
    {
        public static UnitAnimState Resolve(UnitAnimState requested, bool hasWalk, bool hasRun) => requested switch
        {
            UnitAnimState.Walk when !hasWalk && hasRun => UnitAnimState.Run,
            UnitAnimState.Run when !hasRun && hasWalk => UnitAnimState.Walk,
            _ => requested,
        };
    }
}
