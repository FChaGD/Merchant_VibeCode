namespace Game.Core
{
    /// <summary>
    /// 공격 판정 타이밍(설계 124·125) - 공격 시작부터 피해까지(HitDelay), 공격 동작 전체 길이(Duration, 이 동안 AI 이동 정지).
    /// 시뮬레이션이 그림 데이터 형식(Animator·클립)에 묶이지 않도록 값만 따로 받는다(2026-11-27 검진 #1, 설계 126 §5.4 - 값은 UnitAttackTimingReader가 공격 클립에서 읽는다).
    /// 기본값(0, 0)은 그림 없는 유닛 - 공격 즉시 피해, 이동 정지 없음.
    /// </summary>
    public readonly struct UnitAttackTiming
    {
        public float HitDelay { get; }
        public float Duration { get; }

        public UnitAttackTiming(float hitDelay, float duration)
        {
            HitDelay = hitDelay;
            Duration = duration;
        }
    }
}
