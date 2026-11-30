namespace Game.Core
{
    /// <summary>
    /// 유닛 시각 정의 조회(IUnitVisualReader)가 필요한 IBattleResultRule 구현체만 구현하는 마커 인터페이스(설계 130 검진 8번).
    /// IRequiresCaravanRoster와 같은 이유·패턴이다(OCP) - BattleManager는 구현 여부만 확인해 주입한다.
    /// </summary>
    public interface IRequiresUnitVisualReader
    {
        void SetUnitVisualReader(IUnitVisualReader reader);
    }
}
