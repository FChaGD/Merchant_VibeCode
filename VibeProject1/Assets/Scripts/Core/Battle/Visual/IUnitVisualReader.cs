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
        /// <summary>그림(Override)·상태별 그림 방향·화살 그림. 그림이 없으면 controller null.</summary>
        (AnimatorOverrideController controller, UnitArtFacings facings, UnitProjectileArt projectileArt) Find(string unitKind);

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
