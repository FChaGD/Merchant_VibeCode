namespace Game.Core
{
    /// <summary>
    /// 유닛 상태 읽기 전용 계약(설계 147 §4, ISP). 정비창·상행 종료처럼 사망 여부만 읽는 소비자가 회복·전투 반영 쓰기 조작을 보지 않게 나눴다.
    /// 저장소는 이 타입으로도 DI 등록한다 - 쓰기 타입만 등록하면 읽기 타입 조회가 조용히 null이 된다.
    /// </summary>
    public interface IUnitConditionReader
    {
        /// <summary>기록이 없으면 false - 소비자는 최대 HP로 간주한다(새로 고용·피해 이력 없음).</summary>
        bool TryGetCurrentHp(string unitId, out float currentHp);

        bool IsDead(string unitId);
    }
}
