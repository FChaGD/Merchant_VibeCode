namespace Game.Core
{
    /// <summary>
    /// 정비창 유닛 → 시각 정의(라이브러리 항목) 키(설계 130 §6.2). 용병은 직업 문자열, 마차·시설은 종류 이름("Wagon"·"Facility").
    /// 표시 지점마다 변환을 따로 두지 않게 한 곳에 둔다 - 마차·시설을 개체(테이블 행)별 그림으로 넓힐 때 여기만 바꾼다.
    /// </summary>
    public static class UnitVisualKey
    {
        public static string Of(IFormationUnit unit) => unit switch
        {
            IMercenaryUnit mercenary => mercenary.Class,
            { Kind: FormationUnitKind.Wagon or FormationUnitKind.Facility } => unit.Kind.ToString(),
            _ => null,
        };
    }
}
