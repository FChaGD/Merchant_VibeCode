using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 상행 관리 데이터 시스템이 아직 없어, 배치 UI에서 쓰는 임시 마차·시설 유닛. 대열 영역 모양(AreaShape, Docs/기획/시스템/59번·65번)을
    /// 마차·시설 테이블 값으로 받는다. 실제 마차/시설 데이터 모델이 생기면 대체된다.
    /// </summary>
    public class PlaceholderFormationUnit : IAreaAnchorUnit
    {
        public string Id { get; }
        public string DisplayName { get; }
        public Sprite Icon { get; }
        public FormationUnitKind Kind { get; }
        public FormationAreaShape AreaShape { get; }

        public PlaceholderFormationUnit(string id, string displayName, Sprite icon, FormationUnitKind kind, FormationAreaShape areaShape = null)
        {
            Id = id;
            DisplayName = displayName;
            Icon = icon;
            Kind = kind;
            AreaShape = areaShape ?? FormationAreaShape.Single;
        }
    }
}
