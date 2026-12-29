namespace Game.Core
{
    /// <summary>
    /// 배틀 테스트 전용 바닥 배치 창구(Docs/설계/167번 §6). 이 씬은 배치 화면과 전투 시작 때 바닥을 각각 받는데, 맵 매니저는 요청마다
    /// 다른 맵을 준다 - 그대로 연결하면 시작 버튼을 누르는 순간 흙과 얼룩이 바뀐다. 받은 배치를 리셋할 때까지 계속 돌려준다.
    /// </summary>
    public sealed class BattleTestFloorLayoutSource : IBattleFloorLayoutSource
    {
        private readonly IBattleFloorLayoutSource inner;
        private BattleFloorLayout held;
        private int heldTiles;

        public BattleTestFloorLayoutSource(IBattleFloorLayoutSource inner) => this.inner = inner;

        public bool TryTakeLayout(int tilesPerAxis, out BattleFloorLayout layout)
        {
            // 요청한 칸 수로 비교한다 - 맵보다 큰 요청은 매니저가 줄여서 주므로 받은 크기와 다를 수 있다.
            if (held == null || heldTiles != tilesPerAxis)
            {
                held = inner.TryTakeLayout(tilesPerAxis, out var taken) ? taken : null;
                heldTiles = tilesPerAxis;
            }
            layout = held;
            return held != null;
        }

        /// <summary>다음 요청부터 새 배치를 받는다.</summary>
        public void Release() => held = null;
    }
}
