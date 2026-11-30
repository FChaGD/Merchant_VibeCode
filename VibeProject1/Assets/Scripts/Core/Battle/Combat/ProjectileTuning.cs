namespace Game.Core
{
    /// <summary>
    /// 원거리 판별·화살 속도(설계 128 §5.1). 원거리 여부·속도는 사거리에서 파생되는 값이라 테이블 열을 두지 않는다(사용자 확정, 2026-11-29).
    /// 판정(투사체 발사)과 화면(근접 찌르기 대상)이 같은 기준을 쓰도록 여기 한 곳에 둔다.
    /// </summary>
    public static class ProjectileTuning
    {
        // 사거리가 이보다 길면 원거리 - 현재 데이터로 궁수(6m)만 해당, 근거리는 1.2~1.5m.
        public const float RangedRangeThreshold = 2.5f;
        // 최대 사거리에서 쏜 화살의 비행 시간 - 속도 = 사거리 ÷ 이 값(궁수 6m → 15m/s, 기획 122 §9.3).
        public const float MaxRangeFlightSeconds = 0.4f;

        public static bool IsRanged(float range) => range > RangedRangeThreshold;

        public static float SpeedFor(float range) => range / MaxRangeFlightSeconds;
    }
}
