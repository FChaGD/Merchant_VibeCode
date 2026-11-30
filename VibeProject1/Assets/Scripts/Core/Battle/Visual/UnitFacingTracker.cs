namespace Game.Core
{
    /// <summary>
    /// 유닛이 바라보는 좌우 방향(설계 129 §5.1). 대기·걷기 클립 선택에 쓴다. 위치 변화로만 판정하면 수직 이동·조향 잔떨림의 작은 가로 성분에도
    /// 그림이 뒤집혀 깜빡이므로, 현재 방향의 반대쪽으로 누적 0.1m 이상 움직였을 때만 바꾼다. 공격 시작은 대상 쪽으로 즉시 바꾼다(설계 127 판정 그대로).
    /// </summary>
    public sealed class UnitFacingTracker
    {
        public const float SwitchDistance = 0.1f;

        private float oppositeDistance;

        public UnitFacingSide Side { get; private set; } = UnitFacingSide.Right;

        public void Reset(UnitFacingSide side = UnitFacingSide.Right)
        {
            Side = side;
            oppositeDistance = 0f;
        }

        /// <returns>방향이 바뀌었는지</returns>
        public bool Face(UnitFacingSide side)
        {
            oppositeDistance = 0f;
            if (Side == side) return false;
            Side = side;
            return true;
        }

        /// <param name="dx">이번 프레임 가로 이동량(m)</param>
        /// <returns>방향이 바뀌었는지</returns>
        public bool Move(float dx)
        {
            if (dx == 0f) return false;
            var towardsLeft = dx < 0f;
            if (towardsLeft == (Side == UnitFacingSide.Left))
            {
                oppositeDistance = 0f;
                return false;
            }
            oppositeDistance += System.Math.Abs(dx);
            // 부동소수 누적 오차로 0.05 + 0.05가 0.1에 못 미치지 않게 작은 여유를 둔다.
            if (oppositeDistance + 1e-5f < SwitchDistance) return false;
            return Face(towardsLeft ? UnitFacingSide.Left : UnitFacingSide.Right);
        }
    }
}
