using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>
    /// 다음 전투에 나올 유닛 뷰의 예상 목록(Docs/설계/172번 §8) - 로딩에서 그림을 미리 만들 때만 쓴다. 틀려도 결과는 같고, 빠진 만큼 전투 시작 때 만들어진다.
    /// </summary>
    public interface IExpectedBattleUnitReader
    {
        /// <summary>한 항목이 뷰 하나이고, 값은 그 뷰가 맡을 수 있는 그림 전부다. 적은 종류·외형이 전투 때 정해지므로 뷰 하나가 후보를 모두 갖는다.</summary>
        void CollectExpectedUnits(List<IReadOnlyList<UnitCombatArt>> into);
    }
}
