using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 전투 바닥 칸 크기·칸 수 공식의 단일 출처(Docs/설계/120번 §4.1·§5.2). 바닥 뷰(이번 전투 칸 수)와 맵 생성(최대 칸 수)이 같은 공식을
    /// 써야 잘라내기가 맵 안에 들어간다 - 맵 크기를 상수로 박지 않고 전장 반경 공식에서 파생시켜, 대열 최대 크기·스폰 여유가 바뀌면 함께 따라가게 한다.
    /// </summary>
    public static class BattleFloorGeometry
    {
        // 사용자 확정(Docs/설계/13번) - 2m 타일.
        public const float TileSize = 2f;

        /// <summary>스폰 링을 전부 감싸는 정사각형의 한 변 칸 수(기존 배경 그리드와 같은 공식).</summary>
        public static int TilesPerAxis(float spawnRadius) => Mathf.Max(1, Mathf.CeilToInt(spawnRadius * 2f / TileSize));

        /// <summary>대열 최대 크기(정비창 기본 격자 전체)일 때의 칸 수 - 배치 맵 크기(기획 119 §4.3).</summary>
        public static int MaxTilesPerAxis
        {
            get
            {
                var maxExtent = FormationExtent.FromGrid(FormationLayout.DefaultColumnCount, FormationLayout.DefaultRowCount);
                return TilesPerAxis(new BattleFieldLayout().ComputeSpawnRadius(maxExtent));
            }
        }

        /// <summary>Field 진입 시 만들 맵 장 수 = ⌊상행 총 초 / 30⌋ + 3(기획 119 §4.2). 상행 계획이 없으면 기본 3장(설계 120 §5.1).</summary>
        public static int MapCountFor(float? tripTotalSeconds)
        {
            const int BaseCount = 3;
            if (!tripTotalSeconds.HasValue || tripTotalSeconds.Value <= 0f) return BaseCount;
            return Mathf.FloorToInt(tripTotalSeconds.Value / 30f) + BaseCount;
        }
    }
}
