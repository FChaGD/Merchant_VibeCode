namespace Game.Core
{
    /// <summary>
    /// 전투 성능 개선(Docs/설계/172번)의 항목별 스위치. 켜면 새 방식, 끄면 기존 방식 - 같은 조건에서 결과·화면·비용을 대조하려고 기존 방식을 남겨 두었다.
    /// 값은 전투(또는 화면)를 만들 때 한 번 읽는다 - 전투 도중 바꾸면 다음 전투부터 적용된다. 대조가 끝나 기존 방식을 지울 때 이 클래스도 함께 제거한다.
    /// </summary>
    public static class BattleOptimization
    {
        /// <summary>아직 모르는 적만 인식 판정한다. 끄면 매 틱 적 전원을 다시 확인한다.</summary>
        public static bool Recognition { get; set; } = true;
        /// <summary>사기 파동이 닿을 유닛을 위치 배열에서 먼저 추린다. 끄면 파동마다 전원의 거리를 잰다.</summary>
        public static bool MoraleWave { get; set; } = true;
        /// <summary>한 프레임에 몰아서 도는 틱을 줄인다. 끄면 배속과 무관하게 20틱까지 몰아서 돈다.</summary>
        public static bool TickLimit { get; set; } = true;
        /// <summary>유닛·풀의 앞뒤를 순서 값 대신 카메라 거리로 정한다. 끄면 움직일 때마다 순서 값을 바꾼다.</summary>
        public static bool DepthSorting { get; set; } = true;
        /// <summary>풀이 눌린 자국을 그래픽카드에서 갱신한다. 끄거나 장치가 지원하지 않으면 CPU에서 칸마다 계산한다.</summary>
        public static bool GpuTrail { get; set; } = true;

        /// <summary>유닛 그림을 로딩에서 미리 만들고, 풀에서 꺼낼 때 같은 그림을 가진 뷰를 먼저 고른다. 끄면 전투 시작 때 만들고 아무 뷰나 꺼낸다.</summary>
        public static bool ViewPrewarm { get; set; } = true;

        public static void SetAll(bool enabled) => Recognition = MoraleWave = TickLimit = DepthSorting = GpuTrail = ViewPrewarm = enabled;
    }
}
