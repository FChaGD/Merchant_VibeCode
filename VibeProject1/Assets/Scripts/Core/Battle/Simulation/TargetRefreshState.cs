namespace Game.Core
{
    /// <summary>
    /// 유닛 하나의 공격 대상 갱신 시점(설계 163 §5). 언제 확인할지와 길이 막혔는지만 다루고, 누구로 바꿀지는 유닛이 정한다.
    /// </summary>
    public struct TargetRefreshState
    {
        private float untilCheck;
        private IDamageable trackedTarget;
        private float closestDistance;
        private float blockedSeconds;
        private float clearSeconds;

        /// <param name="order">전투 안에서의 유닛 순번 - 모두 같은 틱에 확인하지 않게 시작 시점을 나눈다.</param>
        public static TargetRefreshState Create(int order) => new()
        {
            untilCheck = TargetRefreshTuning.CheckIntervalSeconds * (order % TargetRefreshTuning.CheckPhases + 1) / TargetRefreshTuning.CheckPhases,
        };

        /// <summary>사거리 안의 적을 확인할 차례인지.</summary>
        public bool AdvanceCheck(float deltaTime)
        {
            untilCheck -= deltaTime;
            if (untilCheck > 0f) return false;
            untilCheck += TargetRefreshTuning.CheckIntervalSeconds;
            return true;
        }

        /// <summary>
        /// 막은 적이 있는 동안 대상과의 거리가 줄지 않은 시간을 재고, 한계를 넘었는지 돌려준다. 이동 여부나 도는 쪽은 보지 않는다 -
        /// 좌우로 비비는 것도 이동이고, 방향이 바뀔 때마다 비우면 시간이 차지 않는다.
        /// </summary>
        public bool AdvanceBlocked(float deltaTime, IDamageable target, float distance, bool isBlocked)
        {
            if (!ReferenceEquals(trackedTarget, target)) ResetBlocked();
            if (!isBlocked)
            {
                clearSeconds += deltaTime;
                if (clearSeconds > UnitCrowdTuning.SideMemorySeconds) ResetBlocked();
                return false;
            }

            clearSeconds = 0f;
            if (trackedTarget == null || distance <= closestDistance - TargetRefreshTuning.ProgressDistance)
            {
                trackedTarget = target;
                closestDistance = distance;
                blockedSeconds = 0f;
                return false;
            }
            blockedSeconds += deltaTime;
            return blockedSeconds >= TargetRefreshTuning.BlockedSeconds;
        }

        public void ResetBlocked()
        {
            trackedTarget = null;
            blockedSeconds = 0f;
            clearSeconds = 0f;
        }
    }
}
