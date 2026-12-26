namespace Game.Core
{
    /// <summary>
    /// 전투 유닛끼리의 밀어내기·옆 돌기 수치(설계 161 §3) - 전투 반복 실행기로 겹침이 가장 적은 값을 골랐다. 바꿀 때는 같은 조건으로 다시 비교한다.
    /// </summary>
    public static class UnitCrowdTuning
    {
        // 대열 칸·방진 자리 간격(1m)과 같아 제자리에 선 유닛끼리는 밀지 않는다. 근접 사거리(최소 1.2m)보다 짧아야 밀려도 공격이 끊기지 않는다.
        public const float PushRadius = 1f;
        // 1m 겹쳤을 때 밀려나는 속도(초속 m). 같은 편과 상대편에 같은 값을 쓴다 - 상대편에만 세게 하면 앞이 막힌 유닛이 뒤에 뭉친다.
        public const float PushStrength = 10f;
        // 적은 한 점에서 등장한다 - 상한이 없으면 20명이 서로를 초속 180m로 튕겨 낸다.
        public const float MaxPushSpeed = 6f;

        // 밀어내기 거리보다 조금 바깥으로 돌아야 도는 동안 밀리지 않는다.
        public const float AvoidRadius = PushRadius + 0.1f;
        public const float LookAheadDistance = 1.5f;
        // 이보다 빠르게 움직이는 같은 편은 함께 가는 동료로 보고 피하지 않는다.
        public const float MovingAllySpeed = 1f;
        // 목적지에서 이 안에 서 있는 유닛은 자리를 차지한 것으로 본다. 더 떨어져 있으면 옆자리 유닛이다.
        public const float OccupiedRadius = 0.5f;
        // 옆자리 유닛은 목적지까지의 거리에서 이만큼 뺀 반경으로만 피한다 - 대열 간격(1m)이 회피 반경보다 좁아, 그대로 피하면 양옆이 찬 자리에 들어가지 못하고 주변을 돈다.
        public const float NeighborClearanceMargin = 0.05f;
        // 목적지에서 이 안에 있는 유닛은 이웃 대열로 보고 회피 반경을 밀어내기 거리보다 작게 잡는다 - 한 칸이 빈 틈(2m)으로 들어갈 수 있게.
        public const float NeighborhoodRadius = 2f;
        // 자리에서 이 거리 안까지 왔는데 이 시간 동안 계속 막혀 있으면 들어갈 틈이 없는 것으로 보고 멈춘다 - 둘러싸인 자리 바깥을 끝없이 돌지 않게.
        public const float UnreachableDistance = 3f;
        public const float UnreachableSeconds = 3f;
        // 혼잡도 = 1 / (이 값 + 거리). 바로 붙은 유닛 하나가 혼잡도를 독차지하지 않게 하는 완충값.
        public const float CrowdDistanceBias = 0.3f;
        // 좌우 혼잡도(거리 역수 합) 차이가 이 이하면 비슷하게 붐비는 것으로 본다.
        public const float CrowdTieThreshold = 0.3f;
        // 막는 유닛이 사라지고 이 시간이 지나야 도는 쪽을 잊는다 - 줄지어 선 유닛 사이 틈마다 방향을 다시 고르지 않게.
        public const float SideMemorySeconds = 0.25f;
    }
}
