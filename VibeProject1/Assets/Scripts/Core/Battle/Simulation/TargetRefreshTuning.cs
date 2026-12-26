namespace Game.Core
{
    /// <summary>공격 대상 갱신 수치(기획 08 §5.1-2, 설계 163). 시작값이며 전투 반복 실행기로 비교해 조정한다.</summary>
    public static class TargetRefreshTuning
    {
        // 접근 중에 사거리 안의 다른 적을 확인하는 간격. 유닛마다 시작 시점을 CheckPhases로 나눈다.
        public const float CheckIntervalSeconds = 0.25f;
        public const int CheckPhases = 15;
        // 막힌 채 이 시간 동안 대상과의 거리가 줄지 않으면 막은 적을 공격한다. 너무 짧으면 적 하나를 정상적으로 돌아가는 중에도 막힌 것으로 본다.
        public const float BlockedSeconds = 1f;
        // 최단 거리 기록이 이만큼 줄어야 나아간 것으로 본다 - 밀려서 생기는 몇 cm 흔들림을 전진으로 세지 않는다.
        public const float ProgressDistance = 0.05f;
        // 최전방 침투 기준에서 대형 중심까지의 거리 차가 이 안이면 동급이다.
        public const float PenetrationEqualDistance = 1f;
    }
}
