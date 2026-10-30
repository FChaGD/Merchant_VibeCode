namespace Game.Core
{
    /// <summary>
    /// 대열 영역을 여는 유닛(마차·시설)의 계약(Docs/기획/시스템/59번 §3.1). 영역 모양은 개체 단위 테이블(Wagon/Facility.xlsx
    /// AreaShape 열, 기획 65번)에서 온다. 캐릭터는 영역을 열지 않으므로 구현하지 않는다(ISP).
    /// </summary>
    public interface IAreaAnchorUnit : IFormationUnit
    {
        FormationAreaShape AreaShape { get; }
    }
}
