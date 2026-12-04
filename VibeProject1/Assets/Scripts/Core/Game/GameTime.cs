using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 실제 시간으로 흐르는 진행(오프닝·휴식·페이드)이 쓰는 시간. 메뉴의 게임 정지는 timeScale로 걸리므로 Time.unscaledDeltaTime을 그대로 쓰면
    /// 메뉴 뒤에서 계속 진행된다(설계 143 §5.1). 디버그 배속과는 여전히 무관하다.
    /// </summary>
    public static class GameTime
    {
        public static bool IsPaused => Time.timeScale == 0f;
        public static float UnscaledDelta => IsPaused ? 0f : Time.unscaledDeltaTime;
    }
}
