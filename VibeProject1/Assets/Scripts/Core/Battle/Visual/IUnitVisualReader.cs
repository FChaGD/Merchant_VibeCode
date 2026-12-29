using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 유닛 종류별 시각 정의(라이브러리 항목) 조회 - 전투 규칙·로스터·정비창·배틀 테스트가 같이 쓴다(설계 130 검진 8번).
    /// 예전에는 7개 컴포넌트가 각자 라이브러리 에셋을 인스펙터로 들고 인스톨러가 하나씩 연결했다. 이제 UnitVisualCatalogProvider가 한 번 등록하고
    /// 소비자는 기존 의존성 경로(DI 조회·BattleManager 주입·UI 배선)로 받는다. 키는 UnitVisualKey(용병 직업·적 타입·마차/시설 종류).
    /// </summary>
    public interface IUnitVisualReader
    {
        /// <summary>
        /// 전투 유닛의 그림 힌트 묶음. 그림이 없으면 전부 비어 있다. 라이브러리의 그림 방식(설계 153 §6.1)을 따른다 -
        /// 프레임이면 파츠 프리팹·공격 궤적이 없고, 파츠면 둘 다 채운다.
        /// </summary>
        UnitCombatArt Find(string unitKind);

        /// <summary>
        /// 유닛 하나가 쓸 외형 이름을 무작위로 고른다(설계 150 §6.2). 부를 때마다 다시 뽑으므로 유닛마다 한 번만 부르고 값을 들고 있는다.
        /// 결과는 Find·ReadTiming에만 쓴다 - 아이콘·대체 도형·능력치는 원래 종류 이름으로 조회한다. 후보가 없는 종류는 받은 이름 그대로.
        /// </summary>
        string PickArtKind(string unitKind);

        /// <summary>PickArtKind가 고를 수 있는 외형 이름 전부 - 로딩에서 그림을 미리 만들 때 쓴다.</summary>
        IReadOnlyList<string> ArtKindsOf(string unitKind);

        /// <summary>그림 자리용 - 그림(있으면)과 대체 도형을 함께.</summary>
        UnitArtVisual ArtOf(string unitKind);

        /// <summary>아이콘 에셋(목록·팔레트). 없으면 null.</summary>
        Sprite IconOf(string unitKind);

        /// <summary>그림이 없을 때 그림 자리에 쓰는 흰 도형. 없으면 null.</summary>
        Sprite ArtPlaceholderOf(string unitKind);

        /// <summary>그림의 타격 시점 값(설계 124·127).</summary>
        UnitAttackTiming ReadTiming(string unitKind, RuntimeAnimatorController controller);
    }
}
