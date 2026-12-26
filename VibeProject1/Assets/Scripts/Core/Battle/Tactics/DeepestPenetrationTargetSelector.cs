namespace Game.Core
{
    /// <summary>
    /// TargetPriority.DeepestPenetration(전열) - "아군 대형 깊이 침투한 적 우선"을 대형 중심(원점)
    /// 기준 근접도로 근사한다 - 원점에 가까울수록 대형 안쪽까지 들어온 것이다(Docs/설계/12번 §3.3).
    /// </summary>
    public class DeepestPenetrationTargetSelector : RankedTargetSelector
    {
        protected override float Score(IDamageable candidate) => -candidate.Position.magnitude;
        // 위치는 계속 변해 값이 같은 경우가 없다.
        protected override float EqualRankMargin => TargetRefreshTuning.PenetrationEqualDistance;
    }
}
