using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 상행 지도 출발·도착 표식의 깜빡임 투명도(설계 134 §5.4). 색 곱하기만으로는 카툰 그림 위에서 역할 구분이 약해 투명도로
    /// 한 번 더 드러낸다. 완전히 사라지면 지도에서 위치를 놓치므로 최소 0.45까지만 내려간다. 뷰와 분리해 시간 → 값만 계산한다.
    /// </summary>
    public static class TripMarkerBlink
    {
        public const float MinAlpha = 0.45f;
        public const float PeriodSeconds = 1.2f;

        public static float Alpha(float elapsedSeconds)
        {
            // 사인파를 0~1로 정규화한 뒤 MinAlpha~1로 옮긴다 - 끊기지 않고 부드럽게 오간다.
            var wave = (Mathf.Sin(elapsedSeconds * Mathf.PI * 2f / PeriodSeconds) + 1f) * 0.5f;
            return Mathf.Lerp(MinAlpha, 1f, wave);
        }
    }
}
