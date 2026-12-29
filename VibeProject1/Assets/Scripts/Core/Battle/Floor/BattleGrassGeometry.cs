namespace Game.Core
{
    /// <summary>
    /// 풀을 묶는 가로줄 계산(Docs/설계/165번 §4). 유닛이 풀 사이에 끼어 그려지려면 줄마다 앞뒤 순서가 따로 있어야 한다.
    /// 줄 위치는 바닥과 같은 원점 중심 정사각형 기준이고, 포기별 위치·그림은 셰이더가 정한다 - 전투마다 포기 데이터를 만들지 않기 위함.
    /// </summary>
    public static class BattleGrassGeometry
    {
        public static int RowCount(int tilesPerAxis, int rowsPerTile) => tilesPerAxis * rowsPerTile;

        public static int ClumpsPerRow(int tilesPerAxis, int clumpsPerTile) => tilesPerAxis * clumpsPerTile;

        /// <summary>줄 가운데 높이(바닥 중심 기준, m). 0번이 맨 아래 줄. 셰이더의 세로 흩뜨림은 이 높이를 중심으로 한다.</summary>
        public static float RowRootY(int row, int tilesPerAxis, int rowsPerTile)
            => (row + 0.5f) * BattleFloorGeometry.TileSize / rowsPerTile - tilesPerAxis * BattleFloorGeometry.TileSize * 0.5f;
    }
}
